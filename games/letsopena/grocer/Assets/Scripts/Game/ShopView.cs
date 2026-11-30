using System.Collections.Generic;
using Shop.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Shop.Game
{
    /// The shop in 3D (series task G7): the engine's PremisesView for the room and shopfront, plus shoppers
    /// working through the aisles with their lists, and the staff.
    public sealed class ShopView : PremisesView
    {
        ShopGame _g;
        readonly Dictionary<int, Person> _shoppers = new Dictionary<int, Person>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();

        public static ShopView Create(CameraRig rig, ShopGame g)
        {
            var v = Create<ShopView>(rig);
            v.Awning = 0x2e7d32; v.AwningStripe = 0xf2f0ea; v.Frame = 0x1f3b2a; v.SignGlow = 0xfff1c9;
            v.Bind(g);
            return v;
        }

        public void Bind(ShopGame g) { _g = g; BindState(g.S); }
        protected override string RoomKey => _g?.S.shopName ?? "";
        protected override GameObject BuildModel(ItemDef d) => ShopModels.Build(d);

        protected override void ClearPeople()
        {
            foreach (var kv in _shoppers) Destroy(kv.Value.Root);
            _shoppers.Clear();
            foreach (var kv in _staff) Destroy(kv.Value.Root);
            _staff.Clear();
        }

        protected override void SyncPeople()
        {
            var day = _g.Day;
            var alive = new HashSet<int>();
            if (day != null)
            {
                foreach (var s in day.Baskets)
                {
                    alive.Add(s.id);
                    if (!_shoppers.TryGetValue(s.id, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        uint hash = (uint)(s.id * 2654435761u);
                        p.Dress(PeopleKit.Tint(ShopContent.Crowds[s.crowd].Color, hash), PeopleKit.SkinOf(hash), PeopleKit.HairOf(hash >> 3), true);
                        _shoppers[s.id] = p;
                    }
                    p.Place(new Vector3(s.x, 0, s.y), Vector3.zero, false, s.holding);
                }
                foreach (var w in day.Staff)
                {
                    if (!_staff.TryGetValue(w.m.uid, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        p.Dress(w.m.role == Shop.Sim.Roles.Security ? 0x1a1a1au : 0x2e7d32u, w.m.skin, w.m.hair, true, apron: w.m.role != Shop.Sim.Roles.Security);
                        _staff[w.m.uid] = p;
                    }
                    p.Place(new Vector3(w.x, 0, w.y), Vector3.zero, false, false);
                }
            }
            var dead = new List<int>();
            foreach (var kv in _shoppers) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead) { Destroy(_shoppers[id].Root); _shoppers.Remove(id); }
            if (day == null && _staff.Count > 0) { foreach (var kv in _staff) Destroy(kv.Value.Root); _staff.Clear(); }
        }
    }
}
