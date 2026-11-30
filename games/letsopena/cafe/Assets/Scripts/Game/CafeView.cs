using System.Collections.Generic;
using Cafe.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Cafe.Game
{
    /// The café in 3D (series task C8): the engine's PremisesView draws the room, shopfront and furniture;
    /// this adds the café's own models and its customers and staff.
    public sealed class CafeView : PremisesView
    {
        CafeGame _g;
        readonly Dictionary<int, Person[]> _guests = new Dictionary<int, Person[]>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();
        readonly List<(float x, float y, float fx, float fy)> _partySeats = new List<(float, float, float, float)>();

        public static CafeView Create(CameraRig rig, CafeGame g)
        {
            var v = Create<CafeView>(rig);
            v.Bind(g);
            return v;
        }

        public void Bind(CafeGame g) { _g = g; BindState(g.S); }

        protected override string RoomKey => _g?.S.cafeName ?? "";
        protected override GameObject BuildModel(ItemDef d) => CafeModels.Build(d);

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
                foreach (var gst in day.Guests)
                {
                    alive.Add(gst.id);
                    if (!_guests.TryGetValue(gst.id, out var ps))
                    {
                        ps = new Person[gst.party];
                        var seg = CafeContent.Segments[gst.seg];
                        for (int i = 0; i < gst.party; i++)
                        {
                            ps[i] = Person.Create(PeopleRoot);
                            uint hash = (uint)(gst.id * 2654435761u + i * 97u);
                            ps[i].Dress(PeopleKit.Tint(seg.Color, hash), PeopleKit.SkinOf(hash), PeopleKit.HairOf(hash >> 3), false);
                            ps[i].Laptop(gst.laptop && i == 0);
                        }
                        _guests[gst.id] = ps;
                    }
                    bool seated = gst.state == GState.Seated;
                    if (seated) day.PartySeats(gst, _partySeats);
                    for (int i = 0; i < ps.Length; i++)
                    {
                        Vector3 pos; Vector3 face;
                        if (seated && i < _partySeats.Count) { var sp = _partySeats[i]; pos = new Vector3(sp.x, 0, sp.y); face = new Vector3(sp.fx, 0, sp.fy); }
                        else
                        {
                            float off = (i - (ps.Length - 1) / 2f) * 0.45f;
                            pos = new Vector3(gst.x + off, 0, gst.y - i * 0.15f);
                            face = Vector3.zero;
                        }
                        ps[i].Place(pos, face, seated, gst.servedAll || gst.state == GState.Seated || gst.state == GState.Leaving && gst.servedAll);
                    }
                }
                foreach (var w in day.Workers)
                {
                    if (!_staff.TryGetValue(w.m.uid, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        p.Dress(0x3D8A7A, w.m.skin, w.m.hair, true, apron: true);
                        _staff[w.m.uid] = p;
                    }
                    p.Place(new Vector3(w.x, 0, w.y), Vector3.zero, false, w.job != null);
                }
            }
            var dead = new List<int>();
            foreach (var kv in _guests) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead) { foreach (var p in _guests[id]) Destroy(p.Root); _guests.Remove(id); }
            if (day == null && _staff.Count > 0) { foreach (var kv in _staff) Destroy(kv.Value.Root); _staff.Clear(); }
        }

    }
}
