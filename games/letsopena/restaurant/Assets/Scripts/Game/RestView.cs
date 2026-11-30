using System.Collections.Generic;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using Rest.Sim;
using UnityEngine;

namespace Rest.Game
{
    /// The restaurant in 3D (series task R7): the engine's PremisesView draws the room, frontage and furniture;
    /// this seats each party round its table and moves the chefs and waiters.
    public sealed class RestView : PremisesView
    {
        RestGame _g;
        readonly Dictionary<int, Person[]> _parties = new Dictionary<int, Person[]>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();

        public static RestView Create(CameraRig rig, RestGame g)
        {
            var v = Create<RestView>(rig);
            v.Awning = 0x7a1f2b; v.AwningStripe = 0xe8dcc8; v.Frame = 0x2b1d14; v.SignGlow = 0xffd9a0;
            v.Bind(g);
            return v;
        }

        public void Bind(RestGame g) { _g = g; BindState(g.S); }
        protected override string RoomKey => _g?.S.restName ?? "";
        protected override GameObject BuildModel(ItemDef d) => RestModels.Build(d);

        protected override void ClearPeople()
        {
            foreach (var kv in _parties) foreach (var p in kv.Value) Destroy(p.Root);
            _parties.Clear();
            foreach (var kv in _staff) Destroy(kv.Value.Root);
            _staff.Clear();
        }

        protected override void SyncPeople()
        {
            var day = _g.Day;
            var alive = new HashSet<int>();
            if (day != null)
            {
                foreach (var p in day.Parties)
                {
                    alive.Add(p.id);
                    if (!_parties.TryGetValue(p.id, out var ps))
                    {
                        ps = new Person[p.size];
                        var crowd = RestContent.Crowds[p.crowd];
                        for (int i = 0; i < p.size; i++)
                        {
                            ps[i] = Person.Create(PeopleRoot);
                            uint hash = (uint)(p.id * 2654435761u + i * 97u);
                            bool child = crowd.Id == "families" && i >= 2;
                            ps[i].Dress(PeopleKit.Tint(crowd.Color, hash), PeopleKit.SkinOf(hash), PeopleKit.HairOf(hash >> 3), !child);
                            if (child) ps[i].Root.transform.localScale = Vector3.one * 0.7f;
                        }
                        _parties[p.id] = ps;
                    }
                    var tab = p.table >= 0 ? _g.S.Item(p.table) : null;
                    bool atTable = tab != null && (p.state == PState.Seated || p.state == PState.Ordered || p.state == PState.Eating || p.state == PState.WantBill);
                    var d = tab != null ? Catalog.Item(tab.id) : null;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (atTable && i < d.Capacity)
                        {
                            Layout.SeatPos(tab, d, i, out float sx, out float sy, out float fx, out float fy);
                            ps[i].Place(new Vector3(sx, 0, sy), new Vector3(fx, 0, fy), true, p.fed);
                        }
                        else
                        {
                            float off = (i - (ps.Length - 1) / 2f) * 0.45f;
                            ps[i].Place(new Vector3(p.x + off, 0, p.y - (i % 2) * 0.4f), Vector3.zero, false, false);
                        }
                    }
                }
                foreach (var h in day.Staff)
                {
                    if (!_staff.TryGetValue(h.m.uid, out var person))
                    {
                        person = Person.Create(PeopleRoot);
                        bool chef = h.m.role == Roles.Chef;
                        person.Dress(chef ? 0xf2f2f2u : 0x1a1a1au, h.m.skin, h.m.hair, true, apron: !chef);
                        _staff[h.m.uid] = person;
                    }
                    person.Place(new Vector3(h.x, 0, h.y), Vector3.zero, false, h.m.role == Roles.Waiter && h.task != null && h.task.kind == TaskKind.Run && h.step == 1);
                }
            }
            var dead = new List<int>();
            foreach (var kv in _parties) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead) { foreach (var p in _parties[id]) Destroy(p.Root); _parties.Remove(id); }
            if (day == null && _staff.Count > 0) { foreach (var kv in _staff) Destroy(kv.Value.Root); _staff.Clear(); }
        }
    }
}
