using System;
using System.Collections.Generic;
using System.Linq;
using Make.Sim;
using Orion.LetsOpenA.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Orion.LetsOpenA.UI.UiKit;

namespace Make.Game
{
    /// The hands-on mini-games (DESIGN.md 11): each one a short game that evokes one of the real activities of a
    /// stage, from customer interviews to booking freight. Built from UI Toolkit boxes in a play area, tap or click
    /// only (no drags), so they play the same with a mouse or a finger. Each ends with a score from 0 to 1, which the
    /// sim turns into evidence, product stats and, sometimes, a hidden problem found (MakeGame.HandsOn).
    public abstract class MiniGame
    {
        public VisualElement Area { get; private set; }
        public Action<float> Done;
        public bool Over { get; private set; }
        protected Label Status;
        protected float Diff;           // 0 (simple products) to 1 (the hardest families): speeds things up
        protected float T;

        public abstract string How { get; }
        public string Summary => Status?.text ?? "";

        public static MiniGame Create(string id) => id switch
        {
            "interviews" => new Interviews(),
            "affinity" => new Affinity(),
            "costbudget" => new CostBudget(),
            "spec" => new Spec(),
            "sketch" => new Sketch(),
            "select" => new Select(),
            "print" => new Print(),
            "fit" => new Fit(),
            "outlier" => new Outlier(),
            "chamber" => new Chamber(),
            "inspect" => new Inspect(),
            "line" => new Line(),
            "photo" => new Photo(),
            "freight" => new Freight(),
            _ => null,
        };

        public void Build(VisualElement into, float diff)
        {
            Diff = Mathf.Clamp01(diff);
            Status = Lbl("", "body");
            Status.style.unityFontStyleAndWeight = FontStyle.Bold;
            Status.style.marginBottom = 4;
            into.Add(Status);
            Area = new VisualElement();
            Area.style.position = Position.Relative;
            Area.style.height = 270;
            Area.style.backgroundColor = C(0x0F1828);
            Radius(Area, 8);
            Area.style.overflow = Overflow.Hidden;
            Area.style.marginBottom = 8;
            into.Add(Area);
            Begin();
        }

        protected abstract void Begin();
        protected virtual void Step(float dt) { }

        public void Tick(float dt)
        {
            if (Over) return;
            T += dt;
            Step(Mathf.Min(dt, 0.1f));
        }

        protected void Finish(float score)
        {
            if (Over) return;
            Over = true;
            Done?.Invoke(Mathf.Clamp01(score));
        }

        // ---- Building blocks (positions and sizes in % of the play area) ----

        protected const int Teal = 0x36B7A7, TealDark = 0x23877A, Magenta = 0xA22A6C, Indigo = 0x3E5E9A, Space = 0x24365D, Ink = 0x0B101B, Light = 0xF4F6F8, Amber = 0xC98A1B;

        protected static Color C(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
        protected static void Radius(VisualElement e, float r) { e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r; e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r; }
        protected static void Border(VisualElement e, float w, int col) { e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w; var c = C(col); e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c; }
        protected static void Place(VisualElement e, float x, float y, float w = -1, float h = -1)
        {
            e.style.position = Position.Absolute;
            e.style.left = Length.Percent(x); e.style.top = Length.Percent(y);
            if (w >= 0) e.style.width = Length.Percent(w);
            if (h >= 0) e.style.height = Length.Percent(h);
        }

        protected VisualElement Box(float x, float y, float w, float h, int col, VisualElement parent = null, float radius = 4)
        {
            var e = new VisualElement();
            Place(e, x, y, w, h);
            e.style.backgroundColor = C(col);
            Radius(e, radius);
            (parent ?? Area).Add(e);
            return e;
        }

        protected Label Text(string text, float x, float y, float w, float h, int size = 13, int col = Light, VisualElement parent = null, bool centre = true)
        {
            var l = new Label(text);
            Place(l, x, y, w, h);
            l.style.fontSize = size;
            l.style.color = C(col);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.unityTextAlign = centre ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            l.pickingMode = PickingMode.Ignore;
            (parent ?? Area).Add(l);
            return l;
        }

        protected Button Choice(string text, float x, float y, float w, float h, Action onClick, VisualElement parent = null)
        {
            var b = Btn(text, onClick, "btn-small");
            Place(b, x, y, w, h);
            b.style.marginLeft = 0; b.style.marginRight = 0; b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.whiteSpace = WhiteSpace.Normal;
            (parent ?? Area).Add(b);
            return b;
        }

        protected static void OnTap(VisualElement e, Action a) => e.RegisterCallback<PointerDownEvent>(ev => { a(); ev.StopPropagation(); });

        protected VisualElement _timeBar;
        protected void TimeBar(float y = 97) { Box(0, y, 100, 3, 0x1F2A44, null, 0); _timeBar = Box(0, y, 100, 3, Teal, null, 0); }
        protected void SetTime(float frac) { if (_timeBar != null) _timeBar.style.width = Length.Percent(Mathf.Clamp01(frac) * 100); }

        protected static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);
        protected static List<T> Shuffle<T>(IEnumerable<T> items) => items.OrderBy(_ => UnityEngine.Random.value).ToList();

        /// A quick colour flash on an element (right or wrong).
        protected static void Flash(VisualElement e, int col) => e.style.backgroundColor = C(col);
    }

    // =====================================================================================
    //  Discover
    // =====================================================================================

    /// Customer interviews: ask the open questions, skip the leading ones.
    sealed class Interviews : MiniGame
    {
        static readonly string[] Open = { "Tell me about the last time this happened.", "What did you do about it?", "What's the hardest part of it?", "Walk me through how you do it now.", "What have you tried already?", "Why was that a problem for you?", "What did that cost you?", "Who else has this problem?" };
        static readonly string[] Leading = { "Wouldn't it be great if it folded flat?", "Would you buy one?", "Do you like our idea?", "Don't you hate it when it falls over?", "Is this better than what you use now?", "You'd pay £20 for this, wouldn't you?", "Isn't this a clever design?", "Would you use it every day?" };
        List<(string q, bool open)> _cards;
        int _i, _right; float _left, _limit;
        Label _q; VisualElement _card;
        public override string How => "A question appears. Ask it if it gets people talking about what they actually did; skip it if it leads them to the answer you want to hear. Eight questions, a few seconds each.";
        protected override void Begin()
        {
            _cards = Shuffle(Shuffle(Open).Take(4).Select(q => (q, true)).Concat(Shuffle(Leading).Take(4).Select(q => (q, false))));
            _limit = 5.5f - 2f * Diff;
            _card = Box(6, 8, 88, 50, Space, null, 10);
            _q = Text("", 4, 0, 92, 100, 17, Light, _card);
            Choice("Ask it", 8, 70, 40, 20, () => Answer(true));
            Choice("Skip it", 52, 70, 40, 20, () => Answer(false));
            TimeBar();
            Next();
        }
        void Next() { _left = _limit; _q.text = "\"" + _cards[_i].q + "\""; _card.style.backgroundColor = C(Space); Status.text = $"Question {_i + 1} of {_cards.Count}  -  {_right} right"; }
        void Answer(bool? ask)
        {
            if (Over) return;
            if (ask.HasValue && ask.Value == _cards[_i].open) _right++;
            _i++;
            if (_i >= _cards.Count) { Status.text = $"{_right} of {_cards.Count} right"; Finish(_right / (float)_cards.Count); return; }
            Next();
        }
        protected override void Step(float dt) { _left -= dt; SetTime(_left / _limit); if (_left <= 0) Answer(null); }
    }

    /// Affinity mapping: tap each note until it's in the right group.
    sealed class Affinity : MiniGame
    {
        static readonly string[][] Notes =
        {
            new[] { "I need it to hold my phone while I cook.", "It has to fit in my bag.", "I need both hands free.", "It has to work with a case on." },
            new[] { "It falls over when I tap the screen.", "The last one scratched my table.", "I gave up on it after a week.", "It takes ages to set up." },
            new[] { "It'd be nice in green.", "A little light would be cool.", "Maybe it could charge too?", "I'd like my name on it." },
        };
        static readonly string[] Groups = { "Unsorted", "Need", "Pain", "Nice to have" };
        static readonly int[] Colours = { Space, TealDark, Magenta, Indigo };
        readonly List<(string text, int truth)> _notes = new List<(string, int)>();
        int[] _group; VisualElement[] _tiles; Label[] _tags;
        float _limit;
        public override string How => "Nine things users said. Tap a note to move it from group to group: need, pain or nice to have. Then press Done.";
        protected override void Begin()
        {
            for (int g = 0; g < 3; g++) foreach (var n in Shuffle(Notes[g]).Take(3)) _notes.Add((n, g + 1));
            var order = Shuffle(_notes); _notes.Clear(); _notes.AddRange(order);
            _group = new int[_notes.Count]; _tiles = new VisualElement[_notes.Count]; _tags = new Label[_notes.Count];
            for (int g = 1; g < 4; g++) { var k = Box(4 + (g - 1) * 25, 2, 23, 8, Colours[g], null, 6); Text(Groups[g], 0, 0, 100, 100, 11, Light, k); }
            for (int i = 0; i < _notes.Count; i++)
            {
                int ii = i;
                var t = Box(2 + (i % 3) * 32.6f, 13 + (i / 3) * 24, 31, 22, Space, null, 8);
                Text(_notes[i].text, 3, 0, 94, 78, 11, Light, t);
                _tags[i] = Text("", 0, 72, 100, 26, 10, 0xC7CED9, t);
                OnTap(t, () => Cycle(ii));
                _tiles[i] = t;
            }
            Choice("Done", 78, 86, 20, 10, () => Score());
            _limit = 35 - 10 * Diff;
            TimeBar();
        }
        void Cycle(int i) { if (Over) return; _group[i] = _group[i] % 3 + 1; _tiles[i].style.backgroundColor = C(Colours[_group[i]]); _tags[i].text = Groups[_group[i]]; }
        void Score() { int ok = 0; for (int i = 0; i < _notes.Count; i++) if (_group[i] == _notes[i].truth) ok++; Status.text = $"{ok} of {_notes.Count} in the right group"; Finish(ok / (float)_notes.Count); }
        protected override void Step(float dt)
        {
            Status.text = $"Sorted {_group.Count(g => g > 0)} of {_notes.Count}  -  {Mathf.CeilToInt(_limit - T)} s";
            SetTime(1 - T / _limit);
            if (T >= _limit) Score();
        }
    }

    // =====================================================================================
    //  Define
    // =====================================================================================

    /// Target cost: pick a part, a fixing, a finish and a pack that hit the cost with the best quality.
    sealed class CostBudget : MiniGame
    {
        static readonly string[] Parts = { "Body", "Fixings", "Finish", "Packaging" };
        static readonly (string name, float cost, int q)[][] Options =
        {
            new[] { ("Recycled PP", 1.6f, 6), ("Moulded ABS", 2.1f, 8), ("Machined aluminium", 4.8f, 10) },
            new[] { ("Glue", 0.2f, 3), ("Snap fits", 0.1f, 6), ("Screws and inserts", 0.6f, 9) },
            new[] { ("Textured in the tool", 0.05f, 6), ("Painted", 0.9f, 8), ("Soft-touch coating", 1.2f, 9) },
            new[] { ("Clamshell", 0.6f, 4), ("Card sleeve", 0.3f, 6), ("Window box", 0.9f, 8) },
        };
        float[,] _cost; int[] _pick; Button[,] _btns; float _target, _bestQ, _limit; Label _total;
        public override string How => "Choose one option for each part. Keep the total under the target cost and get the highest quality you can, then lock it in. More expensive isn't always better.";
        protected override void Begin()
        {
            _cost = new float[4, 3]; _pick = new[] { 0, 1, 2, 0 }.Select(_ => UnityEngine.Random.Range(0, 3)).ToArray(); _btns = new Button[4, 3];
            for (int r = 0; r < 4; r++) for (int o = 0; o < 3; o++) _cost[r, o] = (float)Math.Round(Options[r][o].cost * Rnd(0.85f, 1.15f), 2);
            // The target: tighter than the middle of what's possible, so it takes some thought.
            var all = new List<(float c, int q)>();
            for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) for (int c = 0; c < 3; c++) for (int d = 0; d < 3; d++)
                all.Add((_cost[0, a] + _cost[1, b] + _cost[2, c] + _cost[3, d], Options[0][a].q + Options[1][b].q + Options[2][c].q + Options[3][d].q));
            var costs = all.Select(x => x.c).OrderBy(x => x).ToList();
            _target = (float)Math.Round(costs[(int)(costs.Count * (0.4f - 0.15f * Diff))], 2);
            _bestQ = all.Where(x => x.c <= _target + 0.001f).Max(x => x.q);
            for (int r = 0; r < 4; r++)
            {
                Text(Parts[r], 1, 3 + r * 19, 15, 16, 12, 0xC7CED9, null, false);
                for (int o = 0; o < 3; o++)
                {
                    int rr = r, oo = o;
                    _btns[r, o] = Choice($"{Options[r][o].name}\n£{_cost[r, o]:0.00}  -  quality {Options[r][o].q}", 16 + o * 28, 2 + r * 19, 27, 17, () => { _pick[rr] = oo; Refresh(); });
                }
            }
            _total = Text("", 1, 79, 64, 16, 13, Light, null, false);
            Choice("Lock it in", 70, 80, 28, 14, Lock);
            _limit = 40 - 10 * Diff;
            TimeBar();
            Refresh();
        }
        float Cost() { float c = 0; for (int r = 0; r < 4; r++) c += _cost[r, _pick[r]]; return c; }
        int Quality() { int q = 0; for (int r = 0; r < 4; r++) q += Options[r][_pick[r]].q; return q; }
        void Refresh()
        {
            for (int r = 0; r < 4; r++) for (int o = 0; o < 3; o++) _btns[r, o].EnableInClassList("btn-on", _pick[r] == o);
            float c = Cost();
            _total.text = $"£{c:0.00} of £{_target:0.00} target  -  quality {Quality()}";
            _total.style.color = C(c <= _target + 0.001f ? 0x7FCAC1 : 0xE280B2);
        }
        void Lock()
        {
            if (Over) return;
            float c = Cost(); int q = Quality();
            float s = c <= _target + 0.001f ? q / _bestQ : 0.4f * q / _bestQ * _target / c;
            Status.text = c <= _target + 0.001f ? $"On target, quality {q} (the best possible was {_bestQ:0})" : $"£{c - _target:0.00} over the target cost";
            Finish(s);
        }
        protected override void Step(float dt) { if (!Over) Status.text = $"Hit £{_target:0.00} a unit  -  {Mathf.CeilToInt(_limit - T)} s"; SetTime(1 - T / _limit); if (T >= _limit) Lock(); }
    }

    /// Write the spec: pick out the requirements you can test.
    sealed class Spec : MiniGame
    {
        static readonly string[] Measurable = { "Holds a phone up to 85 mm wide.", "Survives a 1.2 m drop onto concrete.", "Costs under £4.50 to make at 5,000 a year.", "Weighs less than 200 g.", "Works from -10 to 40 °C.", "Sets up in under a minute.", "Lasts 10,000 open-close cycles." };
        static readonly string[] Vague = { "Feels premium.", "Looks modern.", "Is really strong.", "Easy to use.", "Better than the competition.", "Nice and light.", "Good quality." };
        List<(string text, bool yes)> _items; bool[] _on; VisualElement[] _tiles; float _limit; int _yes;
        public override string How => "Nine draft requirements. Tap the ones you could actually test and measure, leave the vague ones, then press Done.";
        protected override void Begin()
        {
            _yes = 5;
            _items = Shuffle(Shuffle(Measurable).Take(_yes).Select(t => (t, true)).Concat(Shuffle(Vague).Take(9 - _yes).Select(t => (t, false))));
            _on = new bool[_items.Count]; _tiles = new VisualElement[_items.Count];
            for (int i = 0; i < _items.Count; i++)
            {
                int ii = i;
                var t = Box(2 + (i % 3) * 32.6f, 3 + (i / 3) * 26, 31, 24, Space, null, 8);
                Text(_items[i].text, 4, 0, 92, 100, 12, Light, t);
                OnTap(t, () => { if (Over) return; _on[ii] = !_on[ii]; _tiles[ii].style.backgroundColor = C(_on[ii] ? TealDark : Space); Border(_tiles[ii], _on[ii] ? 2 : 0, 0x7FCAC1); });
                _tiles[i] = t;
            }
            Choice("Done", 78, 84, 20, 11, Score);
            _limit = 30 - 8 * Diff;
            TimeBar();
        }
        void Score()
        {
            if (Over) return;
            int right = 0, wrong = 0;
            for (int i = 0; i < _items.Count; i++) if (_on[i]) { if (_items[i].yes) right++; else wrong++; }
            Status.text = $"{right} of {_yes} testable requirements picked" + (wrong > 0 ? $", {wrong} vague one{(wrong == 1 ? "" : "s")} let in" : "");
            Finish((right - wrong) / (float)_yes);
        }
        protected override void Step(float dt) { if (!Over) Status.text = $"Picked {_on.Count(x => x)}  -  {Mathf.CeilToInt(_limit - T)} s"; SetTime(1 - T / _limit); if (T >= _limit) Score(); }
    }

    // =====================================================================================
    //  Concept
    // =====================================================================================

    /// Sketch sprint: catch the ideas as they come; the genuinely different ones are worth more.
    sealed class Sketch : MiniGame
    {
        readonly List<(VisualElement e, float age, bool gold)> _ideas = new List<(VisualElement, float, bool)>();
        int _points; float _next; const float Dur = 12f;
        public override string How => "Ideas pop up for a moment. Tap as many as you can before they fade. The amber ones are genuinely different ideas, worth three.";
        protected override void Begin() { TimeBar(); }
        protected override void Step(float dt)
        {
            float life = 1.5f - 0.5f * Diff;
            _next -= dt;
            if (_next <= 0 && T < Dur)
            {
                _next = 0.42f - 0.1f * Diff;
                bool gold = UnityEngine.Random.value < 0.16f;
                var e = Box(Rnd(2, 86), Rnd(4, 78), 12, 16, gold ? Amber : Indigo, null, 30);
                Text(gold ? "new!" : "idea", 0, 0, 100, 100, 11, Light, e);
                var item = (e, 0f, gold);
                _ideas.Add(item);
                OnTap(e, () => { if (Over || e.parent == null) return; _points += gold ? 3 : 1; e.RemoveFromHierarchy(); });
            }
            for (int i = _ideas.Count - 1; i >= 0; i--)
            {
                var (e, age, gold) = _ideas[i];
                age += dt;
                if (e.parent == null || age > life) { e.RemoveFromHierarchy(); _ideas.RemoveAt(i); continue; }
                e.style.opacity = 1f - Mathf.Max(0, age - life * 0.6f) / (life * 0.4f);
                _ideas[i] = (e, age, gold);
            }
            Status.text = $"{_points} points  -  {Mathf.Max(0, Mathf.CeilToInt(Dur - T))} s";
            SetTime(1 - T / Dur);
            if (T >= Dur + life) Finish(_points / 22f);
        }
    }

    /// Concept selection: three concepts, one market; pick the best fit.
    sealed class Select : MiniGame
    {
        static readonly int[] Shown = { Make.Sim.Stat.Desire, Make.Sim.Stat.Function, Make.Sim.Stat.Usability, Make.Sim.Stat.Make };
        static readonly string[] ShownNames = { "Looks", "Function", "Ease of use", "Cheap to make" };
        int _round; float _score, _left, _limit; float[][] _vals; SegmentDef _seg; readonly List<VisualElement> _cards = new List<VisualElement>(); Label _who;
        public override string How => "Each round, a market and three concepts. Pick the concept that best fits what that market cares about. Three rounds.";
        protected override void Begin() { _limit = 9f - 3f * Diff; _who = Text("", 2, 1, 96, 12, 13, 0x7FCAC1); TimeBar(); Round(); }
        void Round()
        {
            foreach (var c in _cards) c.RemoveFromHierarchy(); _cards.Clear();
            _seg = MakeContent.Segments[UnityEngine.Random.Range(0, MakeContent.Segments.Count)];
            _who.text = $"For {_seg.Name.ToLowerInvariant()}: they care about {_seg.Says}";
            _vals = new float[3][];
            for (int k = 0; k < 3; k++)
            {
                int kk = k;
                _vals[k] = Shown.Select(_ => Rnd(0.15f, 0.95f)).ToArray();
                var card = Box(2 + k * 33, 15, 31, 78, Space, null, 8);
                Text($"Concept {(char)('A' + k)}", 0, 2, 100, 12, 13, Light, card);
                for (int j = 0; j < Shown.Length; j++)
                {
                    Text(ShownNames[j], 6, 18 + j * 20, 88, 9, 10, 0xC7CED9, card, false);
                    Box(6, 28 + j * 20, 88, 5, 0x1F2A44, card, 3);
                    Box(6, 28 + j * 20, 88 * _vals[k][j], 5, Teal, card, 3);
                }
                OnTap(card, () => Pick(kk));
                _cards.Add(card);
            }
            _left = _limit;
            Status.text = $"Round {_round + 1} of 3";
        }
        float Fit(int k) { float s = 0; for (int j = 0; j < Shown.Length; j++) s += _seg.Wants[Shown[j]] * _vals[k][j]; return s; }
        void Pick(int k)
        {
            if (Over) return;
            var rank = Enumerable.Range(0, 3).OrderByDescending(Fit).ToList();
            _score += k < 0 ? 0 : rank[0] == k ? 1 : rank[1] == k ? 0.4f : 0;
            _round++;
            if (_round >= 3) { Status.text = $"Best fit chosen {_score:0.#} of 3"; Finish(_score / 3f); return; }
            Round();
        }
        protected override void Step(float dt) { _left -= dt; SetTime(_left / _limit); if (_left <= 0) Pick(-1); }
    }

    // =====================================================================================
    //  Prototype
    // =====================================================================================

    /// 3D print: each layer slides across; tap to lay it down on the one below. Overhang is lost.
    sealed class Print : MiniGame
    {
        const int Layers = 8; const float Start = 44, H = 9;
        float _x, _w, _px, _pw, _dir = 1; int _n; VisualElement _head;
        public override string How => "The print head lays down one layer at a time. Tap anywhere in the print area when the new layer sits right on top of the last one. Anything that overhangs is trimmed off.";
        protected override void Begin()
        {
            _px = (100 - Start) / 2; _pw = Start;
            Box(_px - 6, 92, Start + 12, 6, 0x5A6470, null, 2);         // the print bed
            _x = 0; _w = Start;
            _head = Box(_x, 92 - H * (_n + 1), _w, H - 1, Teal, null, 2);
            Area.RegisterCallback<PointerDownEvent>(_ => Drop());
            Status.text = $"Layer 1 of {Layers}";
        }
        void Drop()
        {
            if (Over) return;
            if (Mathf.Abs(_x - _px) < 1.5f) _x = _px;                    // a clean layer snaps
            float lo = Mathf.Max(_x, _px), hi = Mathf.Min(_x + _w, _px + _pw);
            if (hi - lo <= 0.5f) { _head.style.backgroundColor = C(Magenta); Status.text = "Spaghetti: the layer missed. The print failed."; Finish(0.3f * _n / Layers); return; }
            _head.RemoveFromHierarchy();
            Box(lo, 92 - H * (_n + 1), hi - lo, H - 1, 0x7FCAC1, null, 2);
            _px = lo; _pw = hi - lo; _w = _pw; _n++;
            if (_n >= Layers) { Status.text = $"Printed: {_pw / Start * 100:0}% of the part came out to size"; Finish(_pw / Start); return; }
            _x = _dir > 0 ? 0 : 100 - _w;
            _head = Box(_x, 92 - H * (_n + 1), _w, H - 1, Teal, null, 2);
            Status.text = $"Layer {_n + 1} of {Layers}";
        }
        protected override void Step(float dt)
        {
            float speed = 45 + 40 * Diff + _n * 3;
            _x += _dir * speed * dt;
            if (_x + _w > 100) { _x = 100 - _w; _dir = -1; }
            if (_x < 0) { _x = 0; _dir = 1; }
            _head.style.left = Length.Percent(_x);
        }
    }

    /// Fit check: the part breathes in and out; press it in when the clearance is right.
    sealed class Fit : MiniGame
    {
        const int Parts = 5; const float HoleW = 34;
        float _phase, _ratio, _score; int _n; VisualElement _peg; Label _said;
        public override string How => "The part's size swings as you adjust it. Press it in when it sits inside the green marks: a little smaller than the hole. Too big and it cracks; too small and it rattles. Five parts.";
        protected override void Begin()
        {
            Box(50 - HoleW / 2 - 3, 26, HoleW + 6, 46, 0x5A6470, null, 6);   // the housing
            Box(50 - HoleW / 2, 30, HoleW, 38, Ink, null, 4);                 // the hole
            // The good band: 90-98% of the hole.
            Box(50 - HoleW * 0.98f / 2, 18, 0.6f, 8, Teal, null, 0); Box(50 + HoleW * 0.98f / 2, 18, 0.6f, 8, Teal, null, 0);
            Box(50 - HoleW * 0.90f / 2, 18, 0.6f, 8, Teal, null, 0); Box(50 + HoleW * 0.90f / 2, 18, 0.6f, 8, Teal, null, 0);
            _peg = Box(40, 33, 20, 32, Indigo, null, 4);
            _said = Text("", 0, 4, 100, 12, 13, 0xC7CED9);
            Choice("Press it in", 34, 80, 32, 14, Press);
            Status.text = $"Part 1 of {Parts}";
        }
        void Press()
        {
            if (Over) return;
            float s; string said;
            if (_ratio > 1.0f) { s = 0; said = "Crack. Far too tight."; }
            else if (_ratio > 0.98f) { s = 0.4f; said = "Tight: it went in, just."; }
            else if (_ratio >= 0.9f) { s = 1; said = "A good fit."; }
            else if (_ratio >= 0.84f) { s = 0.5f; said = "A bit loose: it rattles."; }
            else { s = 0; said = "Far too loose."; }
            _score += s; _n++;
            _said.text = said; _said.style.color = C(s >= 1 ? 0x7FCAC1 : s > 0 ? 0xF0C062 : 0xE280B2);
            if (_n >= Parts) { Status.text = $"{_score:0.#} of {Parts} good fits"; Finish(_score / Parts); return; }
            Status.text = $"Part {_n + 1} of {Parts}";
            _phase += Rnd(0, 3);
        }
        protected override void Step(float dt)
        {
            _phase += dt * (2.0f + 1.8f * Diff + _n * 0.15f);
            _ratio = 0.8f + 0.25f * (0.5f + 0.5f * Mathf.Sin(_phase));
            float w = HoleW * _ratio;
            _peg.style.left = Length.Percent(50 - w / 2); _peg.style.width = Length.Percent(w);
            _peg.style.backgroundColor = C(_ratio > 1 ? Magenta : _ratio >= 0.9f && _ratio <= 0.98f ? TealDark : Indigo);
        }
    }

    // =====================================================================================
    //  Verify
    // =====================================================================================

    /// Read the test data: tap the results that go over the limit.
    sealed class Outlier : MiniGame
    {
        const int Bars = 10; const float Limit = 0.75f, Base = 90, Tall = 70;
        int _round, _fails, _found, _wrong, _roundFails, _roundFound; float _left, _limit;
        readonly List<VisualElement> _els = new List<VisualElement>();
        public override string How => "Each bar is one test result. Tap every bar that goes over the red limit line, and only those. Some are close: look carefully. Three sets of results.";
        protected override void Begin() { _limit = 8f - 2.5f * Diff; TimeBar(); Round(); }
        void Round()
        {
            foreach (var e in _els) e.RemoveFromHierarchy(); _els.Clear();
            _roundFails = UnityEngine.Random.Range(1, 4); _roundFound = 0; _fails += _roundFails;
            var fail = Shuffle(Enumerable.Range(0, Bars)).Take(_roundFails).ToHashSet();
            _els.Add(Box(2, Base - Limit * Tall, 96, 0.8f, Magenta, null, 0));
            _els.Add(Text("limit", 88, Base - Limit * Tall - 7, 10, 6, 10, 0xE280B2));
            for (int i = 0; i < Bars; i++)
            {
                bool bad = fail.Contains(i);
                float h = bad ? Rnd(0.77f, 0.93f) : UnityEngine.Random.value < 0.35f ? Rnd(0.66f, 0.73f) : Rnd(0.3f, 0.65f);
                var bar = Box(6 + i * 9, Base - h * Tall, 6, h * Tall, Indigo, null, 2);
                bool done = false;
                OnTap(bar, () =>
                {
                    if (Over || done) return; done = true;
                    if (bad) { _found++; _roundFound++; bar.style.backgroundColor = C(Teal); if (_roundFound >= _roundFails) Next(); }
                    else { _wrong++; bar.style.backgroundColor = C(Magenta); }
                });
                _els.Add(bar);
            }
            _left = _limit;
            Status.text = $"Results {_round + 1} of 3";
        }
        void Next()
        {
            _round++;
            if (_round >= 3) { Status.text = $"{_found} of {_fails} failures spotted" + (_wrong > 0 ? $", {_wrong} false alarm{(_wrong == 1 ? "" : "s")}" : ""); Finish((_found - 0.5f * _wrong) / _fails); return; }
            Round();
        }
        protected override void Step(float dt) { _left -= dt; SetTime(_left / _limit); if (_left <= 0) Next(); }
    }

    /// Climate chamber: hold the temperature in its band while the test runs.
    sealed class Chamber : MiniGame
    {
        const float Dur = 15f, Band = 0.2f;
        float _v, _vel, _in; VisualElement _mark; Label _read;
        public override string How => "The chamber drifts. Tap Heat and Cool to keep the marker inside the green band until the test finishes.";
        protected override void Begin()
        {
            Box(30, 6, 10, 84, 0x1F2A44, null, 6);                              // the gauge
            Box(30, 48 - Band * 42, 10, Band * 84, TealDark, null, 0);          // the band
            _mark = Box(27, 47, 16, 3, Amber, null, 2);
            _read = Text("", 46, 6, 50, 14, 15, Light, null, false);
            Text("Holding at 40 °C for the cold-and-heat cycle", 46, 20, 50, 14, 11, 0xC7CED9, null, false);
            Choice("Heat", 50, 40, 22, 16, () => { _vel += 0.6f; });
            Choice("Cool", 50, 62, 22, 16, () => { _vel -= 0.6f; });
            TimeBar();
        }
        protected override void Step(float dt)
        {
            _vel = Mathf.Clamp(_vel + Rnd(-1f, 1f) * dt * (2.5f + 2.5f * Diff), -0.9f, 0.9f);
            _vel *= Mathf.Pow(0.5f, dt);
            _v = Mathf.Clamp(_v + _vel * dt, -1f, 1f);
            if (Mathf.Abs(_v) >= 1f) _vel *= -0.3f;
            if (Mathf.Abs(_v) <= Band) _in += dt;
            _mark.style.top = Length.Percent(48 - 1.5f - _v * 42);
            _read.text = $"{40 + _v * 25:0.0} °C";
            _read.style.color = C(Mathf.Abs(_v) <= Band ? 0x7FCAC1 : 0xE280B2);
            Status.text = $"In band {_in / Mathf.Max(0.01f, T) * 100:0}% of the time  -  {Mathf.Max(0, Mathf.CeilToInt(Dur - T))} s";
            SetTime(1 - T / Dur);
            if (T >= Dur) Finish(_in / Dur);
        }
    }

    // =====================================================================================
    //  Industrialise
    // =====================================================================================

    /// First-off inspection: reject the faulty parts on the conveyor; let the good ones pass.
    sealed class Inspect : MiniGame
    {
        const int Total = 14;
        readonly List<(VisualElement e, float x, bool bad)> _parts = new List<(VisualElement, float, bool)>();
        int _spawned, _defects, _caught, _wrong, _missed; float _next;
        public override string How => "Parts come off the line. Tap the faulty ones (a crack, a short shot or the wrong colour) to reject them. Let the good ones go.";
        protected override void Begin()
        {
            Box(0, 40, 100, 34, 0x1F2A44, null, 0);
            for (int i = 0; i < 12; i++) Box(i * 9, 72, 4, 2, 0x5A6470, null, 0);
            Text("good parts go to stock", 60, 78, 40, 10, 11, 0xC7CED9);
        }
        protected override void Step(float dt)
        {
            _next -= dt;
            if (_next <= 0 && _spawned < Total)
            {
                _next = 0.95f - 0.3f * Diff;
                bool bad = UnityEngine.Random.value < 0.32f || (_spawned == Total - 1 && _defects == 0);
                var e = Box(-12, 46, 11, 22, Indigo, null, 4);
                if (bad)
                {
                    int kind = UnityEngine.Random.Range(0, 3);
                    if (kind == 0) { var crack = Box(30, 10, 8, 80, Magenta, e, 0); crack.style.rotate = new Rotate(25); }
                    else if (kind == 1) { e.style.height = Length.Percent(15); e.style.top = Length.Percent(53); }      // a short shot
                    else e.style.backgroundColor = C(0x6A4E8A);                                                       // wrong colour
                }
                _spawned++; if (bad) _defects++;
                var item = (e, -12f, bad);
                _parts.Add(item);
                OnTap(e, () =>
                {
                    if (Over || e.parent == null) return;
                    if (bad) _caught++; else _wrong++;
                    e.RemoveFromHierarchy();
                });
            }
            float speed = 112f / (3.6f - 1.2f * Diff);
            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                var (e, x, bad) = _parts[i];
                if (e.parent == null) { _parts.RemoveAt(i); continue; }
                x += speed * dt;
                if (x > 100) { if (bad) _missed++; e.RemoveFromHierarchy(); _parts.RemoveAt(i); continue; }
                e.style.left = Length.Percent(x);
                _parts[i] = (e, x, bad);
            }
            Status.text = $"Rejected {_caught}  -  wrongly rejected {_wrong}  -  faulty ones missed {_missed}";
            if (_spawned >= Total && _parts.Count == 0) Finish(_defects == 0 ? 1 : (_caught - 0.5f * _wrong) / _defects);
        }
    }

    /// Line balancing: move tasks between stations until none of them holds up the line.
    sealed class Line : MiniGame
    {
        readonly List<(string name, int secs)> _tasks = new List<(string, int)>();
        int[] _at; float _limit; readonly List<VisualElement> _els = new List<VisualElement>();
        static readonly string[] Names = { "Fit the insert", "Clip the lid", "Screw the base", "Fit the cable", "Test it", "Label it", "Fold the box", "Pack it", "Fit the feet" };
        public override string How => "Three stations on the assembly line. Tap a task to move it to the next station. The slowest station sets the pace: spread the work as evenly as you can, then press Done.";
        protected override void Begin()
        {
            foreach (var n in Shuffle(Names).Take(7)) _tasks.Add((n, UnityEngine.Random.Range(4, 15)));
            _at = new int[_tasks.Count];
            for (int i = 0; i < _at.Length; i++) _at[i] = i < 4 ? 0 : i < 6 ? 1 : 2;
            Choice("Done", 78, 88, 20, 10, Score);
            _limit = 35 - 10 * Diff;
            TimeBar();
            Layout();
        }
        int[] Totals() { var t = new int[3]; for (int i = 0; i < _at.Length; i++) t[_at[i]] += _tasks[i].secs; return t; }
        void Layout()
        {
            foreach (var e in _els) e.RemoveFromHierarchy(); _els.Clear();
            var tot = Totals(); int max = tot.Max(); float ideal = _tasks.Sum(t => t.secs) / 3f;
            for (int s = 0; s < 3; s++)
            {
                var col = Box(2 + s * 33, 2, 31, 84, 0x1F2A44, null, 6); _els.Add(col);
                _els.Add(Text($"Station {s + 1}: {tot[s]} s", 2 + s * 33, 3, 31, 8, 12, tot[s] == max ? 0xE280B2 : 0x7FCAC1));
                int row = 0;
                for (int i = 0; i < _at.Length; i++)
                {
                    if (_at[i] != s) continue;
                    int ii = i;
                    var chip = Box(4 + s * 33, 13 + row * 10, 27, 9, Indigo, null, 4);
                    Text($"{_tasks[i].name}  {_tasks[i].secs} s", 0, 0, 100, 100, 11, Light, chip);
                    OnTap(chip, () => { if (Over) return; _at[ii] = (_at[ii] + 1) % 3; Layout(); });
                    _els.Add(chip); row++;
                }
            }
            _els.Add(Text($"Best possible: about {Mathf.CeilToInt(ideal)} s a station", 2, 88, 70, 8, 11, 0xC7CED9, null, false));
        }
        void Score()
        {
            if (Over) return;
            int max = Totals().Max(); float ideal = _tasks.Sum(t => t.secs) / 3f;
            Status.text = $"The line runs at {max} s a unit (about {Mathf.CeilToInt(ideal)} s at best)";
            Finish((ideal / max - 0.55f) / 0.45f);
        }
        protected override void Step(float dt) { if (!Over) Status.text = $"Slowest station {Totals().Max()} s  -  {Mathf.CeilToInt(_limit - T)} s"; SetTime(1 - T / _limit); if (T >= _limit) Score(); }
    }

    // =====================================================================================
    //  Launch
    // =====================================================================================

    /// Photo shoot: take the shot when the product's centred in the frame.
    sealed class Photo : MiniGame
    {
        const int Shots = 5;
        float _px, _py, _total; int _n; VisualElement _prod, _flash; Label _said;
        public override string How => "The product won't sit still on the turntable. Press Shoot when it's centred in the frame. Five shots; the closer to the centre, the better the picture.";
        protected override void Begin()
        {
            Box(0, 0, 100, 100, 0xE9EEF7, null, 0);                         // the backdrop
            var frame = new VisualElement(); Place(frame, 38, 26, 24, 40); Border(frame, 2, Ink); Radius(frame, 2); frame.pickingMode = PickingMode.Ignore; Area.Add(frame);
            Box(49.6f, 44, 0.8f, 4, Ink, null, 0); Box(48, 45.6f, 4, 0.8f, Ink, null, 0);
            _prod = Box(0, 0, 10, 18, Teal, null, 6);
            Box(20, 20, 60, 25, 0xF4F6F8, _prod, 2);                         // the label on it
            _flash = Box(0, 0, 100, 100, 0xFFFFFF, null, 0); _flash.style.opacity = 0; _flash.pickingMode = PickingMode.Ignore;
            _said = Text("", 0, 80, 100, 10, 13, Ink);
            Choice("Shoot", 38, 88, 24, 10, Shoot);
            Status.text = $"Shot 1 of {Shots}";
        }
        void Shoot()
        {
            if (Over) return;
            float d = Mathf.Sqrt((_px - 50) * (_px - 50) + (_py - 46) * (_py - 46));
            float q = Mathf.Clamp01(1 - d / 16f);
            _total += q; _n++;
            _flash.style.opacity = 0.9f;
            _said.text = q > 0.8f ? "That's the one." : q > 0.4f ? "Usable." : "Blurred and off-centre.";
            if (_n >= Shots) { Status.text = $"Best shots average {_total / Shots * 100:0}%"; Finish(_total / Shots); return; }
            Status.text = $"Shot {_n + 1} of {Shots}";
        }
        protected override void Step(float dt)
        {
            float a = 1.2f + 0.9f * Diff, b = 1.7f + 0.9f * Diff;
            _px = 50 + 30 * Mathf.Sin(T * a); _py = 46 + 22 * Mathf.Sin(T * b + 1.3f);
            _prod.style.left = Length.Percent(_px - 5); _prod.style.top = Length.Percent(_py - 9);
            if (_flash.resolvedStyle.opacity > 0) _flash.style.opacity = Mathf.Max(0, _flash.resolvedStyle.opacity - dt * 4);
        }
    }

    /// Plan the shipment: sea, rail or air for each order: on time, and on budget.
    sealed class Freight : MiniGame
    {
        static readonly (string name, int days, float cost)[] Modes = { ("Sea", 30, 1f), ("Rail", 16, 2.2f), ("Air", 4, 5.5f) };
        static readonly string[] Shops = { "Web shop", "Northlight Retail", "Distributor (Germany)", "Crowdfunding backers", "Department store", "Trade show" };
        int[] _need, _size, _pick; string[] _who; Button[,] _btns; float _budget, _limit; Label _total;
        public override string How => "Four orders, each needed in so many days. Choose sea (slow and cheap), rail or air (fast and dear) for each so they all arrive on time without going over the freight budget. Then book it.";
        protected override void Begin()
        {
            var needs = Shuffle(new[] { 6, 10, 14, 20, 26, 34, 40 }).Take(4).ToArray();
            _need = needs; _size = needs.Select(_ => UnityEngine.Random.Range(1, 4)).ToArray(); _pick = new[] { 0, 0, 0, 0 };
            _who = Shuffle(Shops).Take(4).ToArray();
            _btns = new Button[4, 3];
            float best = 0;
            for (int i = 0; i < 4; i++) best += Cost(i, Enumerable.Range(0, 3).First(m => Modes[m].days <= _need[i]));
            _budget = (float)Math.Ceiling(best * (1.12f - 0.08f * Diff) * 10) / 10f;
            for (int i = 0; i < 4; i++)
            {
                Text($"{_who[i]}: {_size[i]} pallet{(_size[i] == 1 ? "" : "s")}, needed in {_need[i]} days", 1, 2 + i * 19, 40, 17, 11, Light, null, false);
                for (int m = 0; m < 3; m++)
                {
                    int ii = i, mm = m;
                    _btns[i, m] = Choice($"{Modes[m].name}: {Modes[m].days} days, £{Cost(i, m):0.0}k", 42 + m * 19.3f, 3 + i * 19, 18.5f, 15, () => { _pick[ii] = mm; Refresh(); });
                }
            }
            _total = Text("", 1, 79, 64, 14, 13, Light, null, false);
            Choice("Book it", 72, 80, 26, 13, Book);
            _limit = 35 - 8 * Diff;
            TimeBar();
            Refresh();
        }
        float Cost(int i, int m) => Modes[m].cost * _size[i];
        float Total() { float c = 0; for (int i = 0; i < 4; i++) c += Cost(i, _pick[i]); return c; }
        int OnTime() { int n = 0; for (int i = 0; i < 4; i++) if (Modes[_pick[i]].days <= _need[i]) n++; return n; }
        void Refresh()
        {
            for (int i = 0; i < 4; i++) for (int m = 0; m < 3; m++) _btns[i, m].EnableInClassList("btn-on", _pick[i] == m);
            float c = Total();
            _total.text = $"£{c:0.0}k of £{_budget:0.0}k budget  -  {OnTime()} of 4 on time";
            _total.style.color = C(c <= _budget + 0.001f && OnTime() == 4 ? 0x7FCAC1 : 0xE280B2);
        }
        void Book()
        {
            if (Over) return;
            float c = Total(); int on = OnTime();
            Status.text = $"{on} of 4 orders arrive on time, £{c:0.0}k of freight" + (c > _budget + 0.001f ? $" (£{c - _budget:0.0}k over budget)" : "");
            Finish(on / 4f * (c <= _budget + 0.001f ? 1f : _budget / c));
        }
        protected override void Step(float dt) { if (!Over) Status.text = $"Book the freight  -  {Mathf.CeilToInt(_limit - T)} s"; SetTime(1 - T / _limit); if (T >= _limit) Book(); }
    }
}
