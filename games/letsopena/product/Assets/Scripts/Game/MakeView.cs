using System.Collections.Generic;
using Make.Sim;
using Orion.LetsOpenA;
using Orion.LetsOpenA.View;
using UnityEngine;

namespace Make.Game
{
    /// The studio in 3D: the engine's PremisesView draws the room and the furniture (shared library); this adds the
    /// team, each at a desk while the day's on and gathered by the door before it starts.
    public sealed class MakeView : PremisesView
    {
        MakeGame _g;
        readonly Dictionary<int, Person> _people = new Dictionary<int, Person>();

        public static MakeView Create(CameraRig rig, MakeGame g)
        {
            var v = Create<MakeView>(rig);
            v.Awning = 0x2F5D8A; v.AwningStripe = 0xf2f0ea; v.Frame = 0x22303c; v.SignGlow = 0xf2cd96;
            v.Bind(g);
            return v;
        }

        public void Bind(MakeGame g) { _g = g; BindState(g.S); }

        protected override string RoomKey => _g?.S.studioName ?? "";

        protected override void ClearPeople()
        {
            foreach (var kv in _people) Destroy(kv.Value.Root);
            _people.Clear();
        }

        protected override void SyncPeople()
        {
            if (_g == null) return;
            var desks = _g.S.items.FindAll(i => i.id == "desk");
            var alive = new HashSet<int>();
            int k = 0;
            foreach (var m in _g.S.staff)
            {
                alive.Add(m.uid);
                if (!_people.TryGetValue(m.uid, out var p))
                {
                    p = Person.Create(PeopleRoot);
                    p.Dress(m.uid == MakeGame.Founder ? 0x2F5D8A : m.shirt, m.skin, m.hair, true);
                    _people[m.uid] = p;
                }
                bool busy = _g.S.projects.Exists(pr => !pr.done && pr.team.Contains(m.uid));
                Vector3 pos, face;
                if (k < desks.Count)
                {
                    // In front of their desk, facing it.
                    var c = ItemCentre(desks[k]);
                    var f = Layout.Facing(desks[k].rot);
                    pos = c + new Vector3(f.x, 0, f.y) * 0.75f;
                    face = new Vector3(-f.x, 0, -f.y);
                }
                else { pos = new Vector3(_g.S.doorX + 0.6f * k, 0, 1.2f); face = Vector3.zero; }
                p.Laptop(busy);
                p.Place(pos, face, false, busy && _g.IsOpen);
                k++;
            }
            var gone = new List<int>();
            foreach (var kv in _people) if (!alive.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { Destroy(_people[id].Root); _people.Remove(id); }
        }
    }
}
