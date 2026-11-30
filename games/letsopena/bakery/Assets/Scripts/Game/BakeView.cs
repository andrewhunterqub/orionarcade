using System.Collections.Generic;
using Bake.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Bake.Game
{
    /// The bakery in 3D (series task B7): the engine's PremisesView for the room and shopfront, plus shoppers
    /// queueing at the counter and the bakers at the ovens.
    public sealed class BakeView : PremisesView
    {
        BakeGame _g;
        readonly Dictionary<int, Person> _shoppers = new Dictionary<int, Person>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();

        public static BakeView Create(CameraRig rig, BakeGame g)
        {
            var v = Create<BakeView>(rig);
            v.Awning = 0xC9A26B; v.AwningStripe = 0xf2ead8; v.Frame = 0x4a2e18; v.SignGlow = 0xffe2a8;
            v.Bind(g);
            return v;
        }

        public void Bind(BakeGame g) { _g = g; BindState(g.S); }
        protected override string RoomKey => _g?.S.bakeryName ?? "";
        protected override GameObject BuildModel(ItemDef d) => BakeModels.Build(d);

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
                foreach (var s in day.Shoppers)
                {
                    alive.Add(s.id);
                    if (!_shoppers.TryGetValue(s.id, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        uint hash = (uint)(s.id * 2654435761u);
                        p.Dress(PeopleKit.Tint(BakeContent.Crowds[s.crowd].Color, hash), PeopleKit.SkinOf(hash), PeopleKit.HairOf(hash >> 3), true);
                        _shoppers[s.id] = p;
                    }
                    p.Place(new Vector3(s.x, 0, s.y), Vector3.zero, false, s.holding);
                }
                foreach (var w in day.Staff)
                {
                    if (!_staff.TryGetValue(w.m.uid, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        p.Dress(w.m.role == Bake.Sim.Roles.Baker ? 0xf2f2f2u : 0xC9A26Bu, w.m.skin, w.m.hair, true, apron: true);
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
