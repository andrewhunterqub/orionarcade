using System.Collections.Generic;
using Gym.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Gym.Game
{
    /// The gym in 3D (series task Y7): the engine's PremisesView for the room and shopfront, plus members on the kit
    /// (seated on bikes and rowers, standing on treadmills and at racks, in rows for classes) and the staff.
    public sealed class GymView : PremisesView
    {
        GymGame _g;
        readonly Dictionary<int, Person> _people = new Dictionary<int, Person>();
        readonly Dictionary<int, Person> _staff = new Dictionary<int, Person>();

        public static GymView Create(CameraRig rig, GymGame g)
        {
            var v = Create<GymView>(rig);
            v.Awning = 0x2b2b2b; v.AwningStripe = 0xaadc46; v.Frame = 0x1a1a1a; v.SignGlow = 0x8fd3ff;
            v.Bind(g);
            return v;
        }

        public void Bind(GymGame g) { _g = g; BindState(g.S); }
        protected override string RoomKey => _g?.S.gymName ?? "";
        protected override GameObject BuildModel(ItemDef d) => GymModels.Build(d);

        protected override void ClearPeople()
        {
            foreach (var kv in _people) Destroy(kv.Value.Root);
            _people.Clear();
            foreach (var kv in _staff) Destroy(kv.Value.Root);
            _staff.Clear();
        }

        protected override void SyncPeople()
        {
            var day = _g.Day;
            var alive = new HashSet<int>();
            if (day != null)
            {
                foreach (var v in day.Visits)
                {
                    alive.Add(v.id);
                    if (!_people.TryGetValue(v.id, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        uint hash = (uint)(v.id * 2654435761u);
                        p.Dress(PeopleKit.Tint(GymContent.Crowds[v.crowd].Color, hash), PeopleKit.SkinOf(hash), PeopleKit.HairOf(hash >> 3), true);
                        _people[v.id] = p;
                    }
                    var it = v.kit >= 0 ? _g.S.Item(v.kit) : null;
                    bool working = v.state == VState.Working && it != null;
                    bool seated = working && (it.id == "bike" || it.id == "rower");
                    float bob = working && !seated ? Mathf.Abs(Mathf.Sin(Time.time * 6f + v.id)) * 0.08f : 0f;
                    p.Place(new Vector3(v.x, bob, v.y), working ? new Vector3(v.faceX, 0, v.faceY) : Vector3.zero, seated, false);
                }
                foreach (var c in day.Staff)
                {
                    if (!_staff.TryGetValue(c.m.uid, out var p))
                    {
                        p = Person.Create(PeopleRoot);
                        p.Dress(c.m.role == Gym.Sim.Roles.Desk ? 0x46a0e6u : 0xaadc46u, c.m.skin, c.m.hair, true);
                        _staff[c.m.uid] = p;
                    }
                    p.Place(new Vector3(c.x, 0, c.y), Vector3.zero, false, false);
                }
            }
            var dead = new List<int>();
            foreach (var kv in _people) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead) { Destroy(_people[id].Root); _people.Remove(id); }
            if (day == null && _staff.Count > 0) { foreach (var kv in _staff) Destroy(kv.Value.Root); _staff.Clear(); }
        }
    }
}
