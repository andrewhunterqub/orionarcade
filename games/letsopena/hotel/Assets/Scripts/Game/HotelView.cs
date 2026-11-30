using System.Collections.Generic;
using Hotel.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Hotel.Game
{
    /// The hotel in 3D (series task H9): the engine's PremisesView for the building and street, plus guests coming
    /// and going (hidden while they're in their rooms) and the staff about their work.
    public sealed class HotelView : PremisesView
    {
        HotelGame _g;
        readonly Dictionary<int, Person[]> _guests = new Dictionary<int, Person[]>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();

        public static HotelView Create(CameraRig rig, HotelGame g)
        {
            var v = Create<HotelView>(rig);
            v.Awning = 0x1f3b5c; v.AwningStripe = 0xC9A26B; v.Frame = 0x14283f; v.SignGlow = 0xffe2a8;
            v.Bind(g);
            return v;
        }

        public void Bind(HotelGame g) { _g = g; BindState(g.S); }
        protected override string RoomKey => _g?.S.hotelName ?? "";
        protected override GameObject BuildModel(ItemDef d) => HotelModels.Build(d);

        protected override void ClearPeople()
        {
            foreach (var kv in _guests) foreach (var p in kv.Value) Destroy(p.Root);
            _guests.Clear();
            foreach (var kv in _staff) Destroy(kv.Value.Root);
            _staff.Clear();
        }

        protected override void SyncPeople()
        {
            var day = _g.Day;
            var alive = new HashSet<int>();
            if (day != null)
            {
                foreach (var m in day.Movers)
                {
                    int id = m.stay.id;
                    alive.Add(id);
                    if (!_guests.TryGetValue(id, out var ps))
                    {
                        ps = new Person[Mathf.Min(m.stay.party, 4)];
                        var crowd = HotelContent.Crowds[m.stay.crowd];
                        for (int i = 0; i < ps.Length; i++)
                        {
                            ps[i] = Person.Create(PeopleRoot);
                            uint hash = (uint)(id * 2654435761u + i * 97u);
                            bool child = crowd.Id == "families" && i >= 2;
                            ps[i].Dress(PeopleKit.Tint(crowd.Color, hash), PeopleKit.SkinOf(hash), PeopleKit.HairOf(hash >> 3), !child);
                            if (child) ps[i].Root.transform.localScale = Vector3.one * 0.7f;
                        }
                        _guests[id] = ps;
                    }
                    bool hidden = m.state == HState.InRoom;
                    var table = m.state == HState.Breakfast && m.table >= 0 ? _g.S.Item(m.table) : null;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (ps[i].Root.activeSelf == hidden) ps[i].Root.SetActive(!hidden);
                        if (hidden) continue;
                        if (table != null && i < 4)
                        {
                            Layout.SeatPos(table, Catalog.Item(table.id), (i + m.stay.id) % 4, out float sx, out float sy, out float fx, out float fy);
                            ps[i].Place(new Vector3(sx, 0, sy), new Vector3(fx, 0, fy), true, true);
                        }
                        else
                        {
                            float off = (i - (ps.Length - 1) / 2f) * 0.45f;
                            ps[i].Place(new Vector3(m.x + off, 0, m.y - (i % 2) * 0.4f), Vector3.zero, false, m.state == HState.CheckingIn || m.arriving);
                        }
                    }
                }
                foreach (var h in day.Staff)
                {
                    if (!_staff.TryGetValue(h.m.uid, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        uint shirt = h.m.role == Hotel.Sim.Roles.Reception ? 0x1f3b5cu : h.m.role == Hotel.Sim.Roles.Cook ? 0xf2f2f2u : h.m.role == Hotel.Sim.Roles.Porter ? 0x7a1f2bu : 0x8a8a8au;
                        p.Dress(shirt, h.m.skin, h.m.hair, true, apron: h.m.role == Hotel.Sim.Roles.Housekeeper);
                        _staff[h.m.uid] = p;
                    }
                    p.Place(new Vector3(h.x, 0, h.y), Vector3.zero, false, false);
                }
            }
            var dead = new List<int>();
            foreach (var kv in _guests) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead) { foreach (var p in _guests[id]) Destroy(p.Root); _guests.Remove(id); }
            if (day == null && _staff.Count > 0) { foreach (var kv in _staff) Destroy(kv.Value.Root); _staff.Clear(); }
        }
    }
}
