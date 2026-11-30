using System;
using System.Collections.Generic;

namespace Loab.Sim
{
    /// A live crisis during service (Phase 7, E7): something goes wrong mid-night and the player
    /// picks how to deal with it. If they don't choose in time, the default plays out.
    public sealed class Crisis
    {
        public string kind;             // inspector, flood, power, keg
        public string title, text, art;
        public string[] options, details;
        public int defaultOption;
        public float at, decideBy;
        public int choice = -1;         // -1 undecided
        public float fixedAt = -1;      // when the problem goes away (-1: not yet known)
        public bool over;
        public string outcome;
        public bool Deciding => choice < 0 && !over;
    }

    public sealed partial class Service
    {
        public const float CrisisDecideMinutes = 15f;
        public const float InspectorMinutes = 20f;

        public Crisis Crisis;
        /// Tonight's crisis is planned up front so the night stays deterministic from its seed.
        string _plannedCrisis; float _plannedAt = -1;
        float _swapUntil = -1;
        string _kegId;
        public float CrisisSpend, CrisisRep;
        public bool PowerOut => Crisis != null && Crisis.kind == "power" && !Crisis.over;
        public bool Candlelit => PowerOut && Crisis.choice == 0;
        public bool TapsOff => Crisis != null && Crisis.kind == "flood" && !Crisis.over;
        public int RowdyNow { get { int n = 0; foreach (var c in Customers) if (c.Inside && c.rowdy) n++; return n; } }
        public bool InspectorHere => Crisis != null && Crisis.kind == "inspector" && !Crisis.over;
        /// While a crisis needs a decision the UI offers it; the headless sim just lets the default happen.
        public bool CrisisWaiting => Crisis != null && Crisis.Deciding;

        public static bool IsKeg(DrinkDef d) => d != null && d.CaseSize == 88;
        public bool InStock(MenuEntry m) => m.stock > 0 && !(TapsOff && IsKeg(Content.Drink(m.id)));

        float CrisisSlowdown
        {
            get
            {
                if (Crisis == null || Crisis.over) return 1f;
                if (Crisis.kind == "power") return 1.35f;                       // tills down: cash only, by torchlight
                if (Crisis.kind == "flood" && Crisis.choice == 1) return 1.25f;   // someone's always off mopping
                return 1f;
            }
        }

        /// Forces a crisis an hour into every night (?qa=crisis links and tests).
        public static string ForceCrisis;

        void PlanCrisis()
        {
            if (ForceCrisis != null) { _plannedCrisis = ForceCrisis; _plannedAt = 60; return; }
            if (S.GetFlag("inspector") == S.day + 1) { _plannedCrisis = "inspector"; _plannedAt = 100 + R.Range(0, 100); return; }
            if (S.GetFlag("late_open") == S.day + 1) return; // already had the power cut card
            if (S.day < 6) return;
            // Burst keg mid-match is checked live (it needs the second half); the rest are rolled now.
            double roll = R.Next();
            float when = 70 + R.Range(0, 150);
            if (roll < 0.025 && S.day >= 10) { _plannedCrisis = "inspector"; _plannedAt = when; }
            else if (roll < 0.05 && S.day >= 8 && S.menu.Exists(m => m.onMenu && IsKeg(Content.Drink(m.id)))) { _plannedCrisis = "flood"; _plannedAt = when; }
            else if (roll < 0.075) { _plannedCrisis = "power"; _plannedAt = when; }
        }

        void UpdateCrisis()
        {
            if (Crisis == null)
            {
                if (_plannedCrisis != null && T >= _plannedAt && T < LastOrdersAt - 20) StartCrisis(_plannedCrisis);
                else if (_kegId == null && Event != null && Event.kind == EventKinds.Match && EventPhase == 3 && T < LastOrdersAt - 30)
                {
                    _kegId = "";
                    bool final = Calendar.Today(S)?.NeedsScreens == true;
                    if (S.day >= 6 && R.Chance(final ? 0.5 : 0.12)) StartCrisis("keg");
                }
                return;
            }
            if (Crisis.over) return;
            if (Crisis.Deciding && T >= Crisis.decideBy) Choose(Crisis.defaultOption, true);
            if (Crisis.fixedAt >= 0 && T >= Crisis.fixedAt) EndCrisis();
        }

        void StartCrisis(string kind)
        {
            _plannedCrisis = null;
            var c = new Crisis { kind = kind, at = T, decideBy = T + CrisisDecideMinutes };
            switch (kind)
            {
                case "inspector":
                    c.title = "The inspector's here"; c.art = "clipboard";
                    c.text = $"A council licensing inspector has walked in with a clipboard. They'll look round for the next {InspectorMinutes:0} minutes: the floor, the toilets, the crowd. Clear up what you can.";
                    c.options = new[] { "Show them round yourself", "Carry on as normal" };
                    c.details = new[] { "Charm helps, but you're not behind the bar while you do it.", "Let the place speak for itself." };
                    c.defaultOption = 1;
                    c.fixedAt = T + InspectorMinutes;
                    break;
                case "flood":
                    c.title = "The cellar's flooding"; c.art = "pipe";
                    c.text = "Water is coming up through the cellar drain. Every keg is off until it's sorted: nothing on draught.";
                    c.options = new[] { $"Emergency plumber (£{FloodPlumber})", "Mop it out ourselves" };
                    c.details = new[] { "Taps back on in about 15 minutes.", "Free, but service slows for half an hour while someone's down there." };
                    c.defaultOption = 1;
                    break;
                case "power":
                    c.title = "Power cut"; c.art = "pipe";
                    c.text = "Bang. The lights are out, the music's dead and the tills won't start. The whole street's dark.";
                    c.options = new[] { "Candles and an acoustic set", $"Emergency electrician (£{PowerElectrician})" };
                    c.details = new[] { "Light the candles and get a guitar out. Couples will love it. About 40 minutes in the dark.", "Lights back on in about 10 minutes." };
                    c.defaultOption = 0;
                    break;
                case "keg":
                {
                    var best = KegToBurst();
                    if (best == null) return;
                    _kegId = best.id;
                    var d = Content.Drink(best.id);
                    c.title = "Burst keg, mid-match"; c.art = "keg";
                    c.text = $"Second half, and the {d.Name} keg has split all over the cellar. That's what half the room is drinking.";
                    float cost = RushKegCost(d);
                    c.options = new[] { $"Rush a replacement (£{cost:0})", "Bottles at a quarter off" };
                    c.details = new[] { "Back on tap in about 20 minutes.", "Everything 25% off until the final whistle. Nobody minds what they're drinking." };
                    c.defaultOption = -1;
                    best.stock = 0;
                    break;
                }
            }
            Crisis = c;
            Say($"{c.title}! {c.text}", 2);
            Cue(kind == "power" ? "powercut" : kind == "inspector" ? "chime" : "splash");
            if (kind == "power") foreach (var cu in Customers) if (cu.Inside) Think(cu, "Who turned the lights off?");
            if (kind == "inspector") Moments.Add("A licensing inspector turned up unannounced.");
        }

        public const int FloodPlumber = 220, PowerElectrician = 180;

        MenuEntry KegToBurst()
        {
            MenuEntry best = null;
            foreach (var m in S.menu)
                if (m.onMenu && m.stock > 0 && IsKeg(Content.Drink(m.id)) && (best == null || m.soldTonight > best.soldTonight)) best = m;
            return best;
        }

        float RushKegCost(DrinkDef d) => (float)Math.Round(d.CaseSize * d.UnitCost * Economy.CostMult(S) * 1.6f);

        /// The player (or the clock) picks an option. Returns an error, or null.
        public string ChooseCrisis(int option) => Choose(option, false);

        string Choose(int option, bool timedOut)
        {
            var c = Crisis;
            if (c == null || !c.Deciding) return "Nothing to decide";
            switch (c.kind)
            {
                case "inspector":
                    c.choice = option;
                    if (option == 0) { SetOwnerBehindBar(false); Say("You walk the inspector round, all smiles.", 1); }
                    else if (!timedOut) Say("Business as usual. Fingers crossed.", 0);
                    break;
                case "flood":
                    if (option == 0)
                    {
                        if (S.cash < FloodPlumber && S.difficulty > 0) return "Not enough cash";
                        Pay(FloodPlumber); c.fixedAt = T + 15; Say($"Plumber's on the way (£{FloodPlumber}).", 0);
                    }
                    else { c.fixedAt = T + 30; Say(timedOut ? "Nobody called anyone, so the staff grab mops. Service slows down." : "Mops out. Service will be slow for a bit.", 0); }
                    c.choice = option;
                    break;
                case "power":
                    if (option == 1)
                    {
                        if (S.cash < PowerElectrician && S.difficulty > 0) return "Not enough cash";
                        Pay(PowerElectrician); c.fixedAt = T + 10; Say($"Electrician's on the way (£{PowerElectrician}).", 0);
                    }
                    else { c.fixedAt = T + 40; Say("Candles lit, a guitar out from behind the bar. It's actually quite lovely.", 1); Cue("riff"); }
                    c.choice = option;
                    break;
                case "keg":
                    if (option == 0)
                    {
                        var d = Content.Drink(_kegId);
                        float cost = RushKegCost(d);
                        if (S.cash < cost && S.difficulty > 0) return "Not enough cash";
                        Pay(cost); _deliveries.Add((T + 20, _kegId, d.CaseSize));
                        Say($"Replacement {d.Name} keg on its way (£{cost:0}). About 20 minutes.", 0);
                        c.fixedAt = T + 20;
                    }
                    else if (option == 1)
                    {
                        _swapUntil = Math.Max(T + 15, EventEndTime);
                        Say("Bottles at a quarter off until the final whistle!", 1);
                        c.fixedAt = _swapUntil;
                    }
                    else { Say("No replacement coming. They'll have to drink something else.", 0); c.fixedAt = T; }
                    c.choice = option < 0 ? 2 : option;
                    break;
            }
            return null;
        }

        void Pay(float amount) { S.cash -= amount; CrisisSpend += amount; }

        void EndCrisis()
        {
            var c = Crisis;
            c.over = true;
            switch (c.kind)
            {
                case "inspector":
                {
                    int rowdy = 0, mess = 0;
                    foreach (var cu in Customers) if (cu.Inside && cu.rowdy) rowdy++;
                    foreach (var i in Incidents) if (!i.resolved && i.kind != IncidentKind.Rowdy) mess++;
                    float score = CleanlinessNow + (c.choice == 0 ? 10 : 0) - rowdy * 12 - mess * 4 - _blockedToilets.Count * 10;
                    if (score >= 75) { CrisisRep += 3; c.outcome = "Top marks from the inspector. A gleaming report."; Say("The inspector signs off with a smile: top marks.", 1); }
                    else if (score >= 52) { CrisisRep += 1; c.outcome = "The inspector left happy. Clean bill of health."; Say("The inspector nods and leaves. Clean bill of health.", 1); }
                    else { Pay(300); CrisisRep -= 3; c.outcome = "The inspector was NOT impressed. £300 fine."; Say("The inspector writes for a long time. £300 fine.", 2); }
                    if (c.choice == 0 && S.staff.Find(m => m.role == Roles.Bartender) == null) SetOwnerBehindBar(true);
                    break;
                }
                case "flood":
                    c.outcome = c.choice == 0 ? "The cellar flooded. The plumber had the taps back on in a quarter of an hour." : "The cellar flooded. The staff mopped it out and the taps came back.";
                    Say("Cellar's dry. The taps are back on.", 1);
                    break;
                case "power":
                    c.outcome = c.choice == 0 ? "A power cut turned into a candlelit acoustic set. People will talk about it." : "The power went off, but the electrician had the lights back on quickly.";
                    if (c.choice == 0) S.awareness[(int)Seg.Couples] = Math.Min(1f, S.awareness[(int)Seg.Couples] + 0.02f);
                    Say("The lights flicker back on. A cheer goes up.", 1);
                    Cue("applause");
                    break;
                case "keg":
                    c.outcome = c.choice == 0 ? "A keg burst mid-match. The replacement made it before the end." : c.choice == 1 ? "A keg burst mid-match; bottles at a quarter off kept the room happy." : "A keg burst mid-match and you ran dry. The fans noticed.";
                    break;
            }
            if (c.outcome != null) Moments.Add(c.outcome);
        }

        float CrisisMood(Customer c, float musicLike)
        {
            if (Crisis == null || Crisis.over) return 0;
            if (Crisis.kind == "power")
            {
                float t = -musicLike * 12f; // the speakers are dead
                if (Crisis.choice == 0) t += c.seg == Seg.Couples ? 9 : c.seg == Seg.Locals ? 5 : 3;
                else t -= 6;
                return t;
            }
            if (Crisis.kind == "flood" && Crisis.choice < 0) return -2;
            return 0;
        }
    }
}
