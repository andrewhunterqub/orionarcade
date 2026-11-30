using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Loab.Sim;
using Orion.LetsOpenA;

// Headless regression tests for the simulation. Run: dotnet run -c Release -- test
// Exits non-zero if any test fails. See DEVELOPMENT_PLAN.md task E2.
public static class Tests
{
    static int _failed, _passed;
    static readonly List<string> Warnings = new List<string>();

    public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
    {
        IncludeFields = true, // like Unity's JsonUtility: public fields, not properties
        WriteIndented = false,
    };

    public static int Run()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Test("determinism: same seed gives the same 14 nights", Determinism);
        Test("save round trip: reloaded game continues identically", SaveRoundTrip);
        Test("migration: an old, incomplete save loads and plays", OldSaveLoads);
        Test("weekly statement: the lines add up to the profit", WeeklyStatementAddsUp);
        Test("cash crisis: loan, then final demand, then bankrupt only after the deadline", CashCrisisArc);
        Test("last orders early: the night ends sooner and can't be called before 9pm", LastOrdersEarly);
        Test("switch duty: a bartender can move to the floor and back mid-service", SwitchDuty);
        Test("verdict: nights get a highlight or a problem, and every problem has a fix", Verdicts);
        Test("seasons: hot drinks sell more in winter than in summer", SeasonalDrinks);
        Test("calendar: no overlapping nights, and St Patrick's Day draws a crowd", CalendarNights);
        Test("door security: fewer rowdy customers, and Hardcore weekends without it get fined", DoorSecurity);
        Test("cleaner: works after close and raises tomorrow's cleanliness", Cleaner);
        Test("rota: staff off tonight aren't there or paid; long streaks wear them down", Rota);
        Test("themes: a Craft Beer Hall and a Wine & Cocktail Lounge can be recognised", NewThemes);
        Test("cocktail lab: signatures go on the menu, sell, and are capped at three", CocktailLab);
        Test("events: live music, karaoke and the big match run end to end", NewEvents);
        Test("director: every option of every card applies cleanly on a mid-game bar", AllCards);
        Test("content: ids unique, themes and suppliers exist, footprints and prices sane", ContentIntegrity);
        Test("awards: once a year at the end of summer; a strong season wins the trophy", Awards);
        Test("unlocks: the reputation track lists the next thresholds in order", Unlocks);
        Test("staffing guidance: more bartenders for busier nights, capped by serving points, rota-aware", StaffingGuidance);
        Test("beer garden: reputation-gated, weather and season rules, more room and more summer trade", BeerGarden);
        Test("full house: turning people away suggests a price rise, unless prices are already up", FullHouse);
        Test("second bar survives save and load; old saves without its fields load as the first bar", SecondVenueSave);
        Test("career stats count every night, outlive the 42-night history and follow you to a second bar", CareerStatsCount);
        Test("owner decisions: prestige builds, expansion in instalments, value pricing builds a name, fame slows at the top", OwnerDecisions);
        Test("outdoor seating: garden and rooftop customers walk out, sit, and come back in for drinks", OutdoorSeating);
        Test("more prestige builds: late licence, function room and rooms upstairs pay their way", MorePrestige);
        Test("live music you can hear: the act plays its genre and songs end in cheers or applause", LiveMusicSound);
        Test("regulars with stories: arcs start, advance with visits, pay off once, and appear over a career", RegularStories);
        Test("rival bar: opens in week 4, moves weekly, takes footfall, can be pushed back, raises the awards bar", RivalBarTest);
        Test("hands-on rush hour: offered when the queue builds; the right pour serves now, a wrong one doesn't", RushHour);
        Test("customisation: paint items, more finishes, zones that share the vibe, frontage, all saved and undoable", Customisation);
        Test("second venue: gated, carries cash and recipes, district changes the crowd and rent, manager pays weekly", SecondVenue);
        foreach (int diff in new[] { 0, 1, 2 })
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
                Test($"invariants: career diff {diff} seed {seed}, 28 nights", () => Invariants(Game.NewCareer(seed, diff), 28, true));
        Test("invariants: idle player, 28 nights", () => Invariants(Game.NewCareer(11, 1), 28, false));
        foreach (var sc in Scenarios.All)
            Test($"scenario smoke: {sc.Id}", () => Invariants(Game.NewScenario(sc.Id, 5), Math.Min(sc.Days, 28), true));
        Test("sandbox smoke: 14 nights", () => Invariants(Game.NewSandbox(9), 14, true));
        Test("fuzz: random service actions don't break invariants", Fuzz);
        Test("crises: each kind starts, resolves and reports (E7)", Crises);
        Test("mini-games: pint, shake and ID check scoring (E12)", MiniGames);
        Test("design your own drinks: quality, names, house beers, the drinks writer (E3)", DesignDrinks);
        Test("daily challenge: same night for everyone, one night, a score (E8)", Daily);
        Test("living neighbourhood: shops change, the street drifts, crowds and rent follow (E4)", Street);
        Test("shared bars: a bar survives sharing, rebuilds exactly, and junk is refused (E9)", SharedBars);
        Test("late-game cards: developer, rent tribunal, listed building", LateCards);
        Test("retire and legacy: a career score, the buy-out offer, perks for the next career", RetireLegacy);
        Test("City Bar Awards: once a year after the career, five categories, prizes and the report", CityAwards);
        Test("trophy cabinet: earned during a career, once each, kept through saves and a second bar", TrophyCabinet);
        Test("weekly challenges after the career acts: a new one each Monday, progress, payout and streak", Weekly);
        Test("street front: paint, signs, extras and posters cost, draw, survive saves and sharing", StreetFront);
        Test("dining: specials sell, the Sunday roast draws, the supper club fills a table (F6)", FoodOccasions);
        Test("dining: prep runs out or goes to waste, produce matters, the restaurant critic (F4, F5)", FoodPrep);
        Test("dining: snacks from night one, a kitchen and chef cook, plates reach tables, the money adds up (Phase 8)", Dining);

        Console.WriteLine();
        foreach (var w in Warnings) Console.WriteLine("WARN  " + w);
        Console.WriteLine($"{_passed} passed, {_failed} failed in {sw.ElapsedMilliseconds} ms");
        return _failed == 0 ? 0 : 1;
    }

    static void Test(string name, Action body)
    {
        try { body(); _passed++; Console.WriteLine("PASS  " + name); }
        catch (Exception e) { _failed++; Console.WriteLine("FAIL  " + name + "\n      " + e.Message.Replace("\n", "\n      ")); }
    }

    static void Assert(bool cond, string message) { if (!cond) throw new Exception(message); }

    // ---------------------------------------------------------------------------------------

    /// Plays one full day (Prep + Service + Close) with an optional scripted player. Returns false once the game is over.
    public static bool PlayDay(Game g, bool sensible, Action<Game, int> duringService = null, Action<Game> afterService = null)
        => PlayDay(g, sensible ? Program.Play : (Action<Game>)null, duringService, afterService);

    public static bool PlayDay(Game g, Action<Game> prep, Action<Game, int> duringService = null, Action<Game> afterService = null)
    {
        if (g.S.pendingCard != null)
        {
            if (g.S.pendingCard == "loan") g.TakeEmergencyLoan();
            else if (g.ChooseCard(0) != null) g.ChooseCard(1);
        }
        prep?.Invoke(g);
        g.OpenDoors();
        int ticks = 0;
        while (g.Phase == Phase.Service)
        {
            g.Svc.Step();
            duringService?.Invoke(g, ++ticks);
            g.EndServiceIfDone();
            if (ticks > 20000) throw new Exception($"service never ended on day {g.S.day}");
        }
        afterService?.Invoke(g);
        if (g.Phase == Phase.GameOver || g.S.bankrupt) return false;
        g.NextDay();
        return true;
    }

    static string Snapshot(Game g) => JsonSerializer.Serialize(g.S, Json);

    static void Determinism()
    {
        var a = Game.NewCareer(42, 1);
        var b = Game.NewCareer(42, 1);
        for (int d = 0; d < 14; d++)
        {
            PlayDay(a, true); PlayDay(b, true);
            Assert(Snapshot(a) == Snapshot(b), $"states diverged after night {d}");
        }
    }

    static void SaveRoundTrip()
    {
        var a = Game.NewCareer(7, 1);
        for (int d = 0; d < 7; d++) PlayDay(a, true);
        var json = Snapshot(a);
        var b = new Game(JsonSerializer.Deserialize<GameState>(json, Json));
        Assert(Snapshot(b) == json, "state changed just by loading it");
        for (int d = 0; d < 7; d++)
        {
            PlayDay(a, true); PlayDay(b, true);
            var sa = Snapshot(a); var sb = Snapshot(b);
            if (sa != sb)
            {
                int i = 0; while (i < sa.Length && i < sb.Length && sa[i] == sb[i]) i++;
                int from = Math.Max(0, i - 80);
                throw new Exception($"reloaded game diverged on night {7 + d}, near: ...{sa.Substring(from, Math.Min(160, sa.Length - from))}");
            }
        }
    }

    static void WeeklyStatementAddsUp()
    {
        var g = Game.NewCareer(33, 1);
        for (int d = 0; d < 14; d++)
        {
            PlayDay(g, true);
            var w = Economy.LastWeek(g.S);
            float lines = w.Takings - w.Drinks - w.Wages - w.Rent - w.Utilities - w.Loan - w.Other;
            Assert(Math.Abs(lines - w.Profit) < 1f, $"day {g.S.day}: lines {lines:0.00} vs profit {w.Profit:0.00}");
            if (g.S.DayOfWeek == 0) Assert(w.Rent > 0, $"day {g.S.day}: no rent in the week just ended");
        }
    }

    static void LastOrdersEarly()
    {
        var g = Game.NewCareer(91, 1);
        g.OpenDoors();
        Assert(g.Svc.CallLastOrdersEarly() != null, "allowed before 9pm");
        while (g.Svc.T < 200) g.Svc.Step();
        Assert(g.Svc.CallLastOrdersEarly() == null, "refused at 9:20pm");
        Assert(g.Svc.CloseAt < Service.Close, "closing time didn't move");
        int ticks = 0;
        while (g.Phase == Phase.Service && ticks++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
        Assert(g.Phase == Phase.Report, "night didn't finish");
        Assert(g.Svc.T < Service.Close, $"night ran until {Service.Clock(g.Svc.T)}");
        Assert(g.LastNight.moments.Exists(m => m.Contains("last orders early")), "no moment recorded");
    }

    static void SwitchDuty()
    {
        var g = Game.NewCareer(92, 1);
        g.OpenDoors();
        while (g.Svc.T < 60) g.Svc.Step();
        var a = g.Svc.Staff.Find(x => !x.IsOwner && x.present);
        Assert(a != null, "no staff on shift");
        Assert(a.Duty == 0, "starting bartender isn't on the bar");
        for (int i = 0; i < 200 && a.serving != null; i++) g.Svc.Step();
        Assert(g.Svc.SwitchDuty(a) == null, "couldn't move to the floor");
        Assert(a.Duty == 1 && a.barPoint == -1, "didn't leave the bar");
        for (int i = 0; i < 300; i++) g.Svc.Step();
        Assert(g.Svc.SwitchDuty(a) == null, "couldn't move back behind the bar");
        Assert(a.Duty == 0 && a.task == null, "didn't return to the bar");
        int ticks = 0;
        while (g.Phase == Phase.Service && ticks++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
        Assert(g.Phase == Phase.Report, "night didn't finish");
        Assert(g.Svc.SwitchDuty(g.Svc.Staff.Find(x => x.IsOwner)) != null, "owner shouldn't be switchable");
    }

    static void Verdicts()
    {
        foreach (bool sensible in new[] { true, false })
        {
            var g = Game.NewCareer(55, 1);
            int highlights = 0, problems = 0;
            for (int d = 0; d < 21; d++)
            {
                if (!PlayDay(g, sensible)) break;
                var n = g.S.history[g.S.history.Count - 1];
                if (!string.IsNullOrEmpty(n.highlight)) highlights++;
                if (!string.IsNullOrEmpty(n.problem)) { problems++; Assert(!string.IsNullOrEmpty(n.fix), $"day {n.day}: problem '{n.problem}' has no fix"); }
            }
            Assert(problems > 0, $"{(sensible ? "sensible" : "idle")} player never had a problem in 3 weeks");
            if (sensible) Assert(highlights > 0, "sensible player never had a highlight in 3 weeks");
        }
        foreach (var d in Content.Drinks)
            if (d.Id == "mulled_wine" || d.Id == "hot_toddy") Assert(d.Alcoholic, $"{d.Name} must count as alcoholic for responsible service");
        foreach (Note n in Enum.GetValues(typeof(Note)))
            if (n == Note.WaitedLong || n == Note.Dirty || n == Note.OutOfStock || n == Note.Pricey || n == Note.Crowded)
                Assert(Economy.FixFor(n) != null, $"no fix text for {n}");
    }

    static void SeasonalDrinks()
    {
        int HotSold(int season)
        {
            var g = Game.NewCareer(61, 1);
            g.S.day = season * 28 + 3;            // a mid-season Thursday
            g.S.weather = "Rain";
            g.ToggleMenu("tea");                   // make sure a hot drink is on (no-op if it doesn't exist)
            var hot = g.S.menu.FindAll(m => Content.Drink(m.id).Cat == DrinkCat.Hot);
            Assert(hot.Count > 0, "no hot drinks in the content");
            foreach (var m in hot) { m.onMenu = true; m.stock = 500; }
            int sold = 0;
            for (int n = 0; n < 4; n++)
            {
                g.S.weather = "Rain";
                g.S.cash = 50000; g.RestockAll(); // otherwise stock-outs push people onto whatever's left
                g.OpenDoors(); int t = 0;
                while (g.Phase == Phase.Service && t++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
                sold += hot.Sum(m => m.soldTonight);
                g.NextDay(); g.S.pendingCard = null;
            }
            return sold;
        }
        int winter = HotSold(1), summer = HotSold(3);
        // Customers at the responsible-service limit can only pick soft or hot drinks, which dampens the gap.
        Assert(winter > summer * 1.5, $"hot drinks: winter {winter}, summer {summer}");
    }

    static void CalendarNights()
    {
        for (int d = 0; d < Calendar.YearDays; d++)
        {
            int hits = Calendar.All.Count(c => c.Contains(d));
            Assert(hits <= 1, $"day {d} is in {hits} calendar entries");
        }
        foreach (var c in Calendar.All) Assert(c.From <= c.To && c.To < 28 && !string.IsNullOrEmpty(c.Blurb), $"bad entry {c.Id}");
        var g = Game.NewCareer(14, 1);
        g.S.day = 2 * 28 + 8; // the day before St Patrick's
        var up = Calendar.Upcoming(g.S, 3);
        Assert(up.Count >= 1 && up[0].def.Id == "st_patricks", "Upcoming didn't find St Patrick's Day");
        float normal = Economy.ExpectedTotal(g.S, g.V);
        g.S.day++;
        Assert(Calendar.Today(g.S)?.Id == "st_patricks", "St Patrick's isn't today");
        float paddys = Economy.ExpectedTotal(g.S, g.V);
        Assert(paddys > normal * 1.25f, $"St Patrick's footfall {paddys:0} vs normal {normal:0}");
        Assert(Economy.SeasonalDrinkMult(g.S, DrinkCat.Stout) >= 2f, "no stout boost on St Patrick's");
    }

    static void DoorSecurity()
    {
        (int rowdy, int fines) Weekends(bool door)
        {
            int rowdy = 0, fines = 0;
            for (ulong seed = 1; seed <= 40; seed++)
            for (int dow = 4; dow <= 5; dow++)
            {
                var g = Game.NewCareer(seed, 2);
                g.S.cash = 50000; g.S.responsibleService = false; g.S.reputation = 60;
                foreach (var m in g.S.awareness.Select((_, i) => i).ToList()) g.S.awareness[m] = 0.8f;
                if (door)
                {
                    var d = Economy.MakeApplicant(g.S, new Rng(seed), Roles.Door, 12);
                    g.S.staff.Add(d);
                }
                g.S.day = dow; // Friday or Saturday
                g.Recompute();
                g.OpenDoors(); int t = 0;
                while (g.Phase == Phase.Service && t++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
                rowdy += g.Svc.RowdyCount;
                if (g.LastNight.moments.Exists(x => x.Contains("licensing officer"))) fines++;
            }
            return (rowdy, fines);
        }
        var without = Weekends(false); var with = Weekends(true);
        Assert(with.rowdy < without.rowdy, $"rowdy with door staff {with.rowdy} vs without {without.rowdy}");
        Assert(with.fines == 0, "fined despite door staff");
        Assert(without.fines > 0, $"no licensing fines on rowdy Hardcore Saturdays without door staff (rowdy {without.rowdy})");
    }

    static void Cleaner()
    {
        float Morning(bool cleaner)
        {
            var g = Game.NewCareer(44, 1);
            if (cleaner) g.S.staff.Add(Economy.MakeApplicant(g.S, new Rng(44), Roles.Cleaner, 12));
            g.OpenDoors();
            Assert(!g.Svc.Staff.Exists(a => a.m != null && a.m.role == Roles.Cleaner), "cleaner turned up during service");
            int t = 0; while (g.Phase == Phase.Service && t++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
            return g.S.cleanliness;
        }
        float without = Morning(false), with = Morning(true);
        Assert(with > without + 5, $"tomorrow's cleanliness: with cleaner {with:0}, without {without:0}");
    }

    static void Rota()
    {
        var g = Game.NewCareer(81, 1);
        var sam = g.S.staff[0];
        Assert(g.ToggleDayOff(sam.uid, 0) == null, "couldn't give Monday off");
        Assert(sam.OffOn(0) && !sam.OffOn(1), "rota bits wrong");
        // Monday (day 0): Sam is off, so not in service and not paid.
        g.OpenDoors();
        Assert(!g.Svc.Staff.Exists(a => a.m == sam), "staff member off tonight turned up");
        int t = 0; while (g.Phase == Phase.Service && t++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
        Assert(g.LastNight.wages == 0, $"paid £{g.LastNight.wages} for a night off");
        Assert(sam.streak == 0, "streak not reset on a night off");
        // Can't take every night off.
        for (int d = 1; d < 6; d++) g.ToggleDayOff(sam.uid, d);
        Assert(g.ToggleDayOff(sam.uid, 6) != null, "allowed a rota with no nights at all");
        // Seven straight nights: morale falls and the report says so.
        var h = Game.NewCareer(82, 1);
        float before = h.S.staff[0].morale; bool warned = false;
        for (int d = 0; d < 8; d++) { PlayDay(h, false); warned |= h.S.history[h.S.history.Count - 1].moments.Exists(m => m.Contains("seven nights straight")); }
        Assert(warned, "no warning after seven straight nights");
        Assert(h.S.staff[0].streak >= 7, "streak not counted");
    }

    static void NewThemes()
    {
        void Build(string theme, string floor, string wall, string music, string bar, string[] items, string[] drinks)
        {
            var g = Game.NewSandbox(3);
            g.S.items.RemoveAll(i => Content.Item(i.id).Fn != ItemFn.Toilet);
            g.S.unlockedItems.AddRange(items); g.S.reputation = 60;
            g.Recompute();
            Program.TryPlace(g, bar);
            foreach (var id in items) { Program.TryPlace(g, id); Program.TryPlace(g, id); }
            g.Execute(new StyleCmd { Kind = 0, Id = floor });
            g.Execute(new StyleCmd { Kind = 1, Id = wall });
            g.SetMusic(music);
            foreach (var m in g.S.menu) m.onMenu = Array.IndexOf(drinks, m.id) >= 0;
            g.Recompute();
            var ts = g.V.Themes.Find(t => t.Def.Id == theme);
            Assert(g.V.ActiveTheme?.Def.Id == theme, $"{theme}: active theme is {g.V.ActiveTheme?.Def.Id ?? "none"} (count {ts?.Count}, share {ts?.Share:0.00}, items {g.S.items.Count})");
        }
        Build("craft", "concrete", "brick", "indie", "bar_craft",
            new[] { "beer_bench", "tap_wall", "keg_stack", "hop_garland", "growler_shelf", "edison", "pipes" },
            new[] { "ipa", "sour", "pils", "soft", "zero_lager" });
        Build("lounge", "parquet", "plum", "jazz", "bar_marble",
            new[] { "banquette", "cocktail_table", "wine_wall", "brass_lamps", "gallery_prints", "candles", "armchair" },
            new[] { "house_red", "house_white", "fizz", "gin_tonic", "espresso_martini", "mocktail" });
    }

    static void CocktailLab()
    {
        var g = Game.NewCareer(71, 1);
        g.S.cash = 5000;
        Assert(g.CreateSignature(2, 0, 1) == null, "couldn't create a Smoked Whisky Sour");
        string id = Content.SignatureId(2, 0, 1);
        Assert(Content.Drink(id).Name == "Smoked Whisky Sour", $"name was {Content.Drink(id).Name}");
        Assert(g.S.Menu(id).onMenu && g.S.Menu(id).stock > 0, "signature not on the menu with stock");
        Assert(g.CreateSignature(2, 0, 1) != null, "allowed a duplicate");
        Assert(g.CreateSignature(0, 1, 0) == null && g.CreateSignature(1, 3, 2) == null, "couldn't create a second and third");
        Assert(g.CreateSignature(3, 2, 0) != null, "allowed a fourth signature");
        int sold = 0;
        for (int d = 0; d < 3; d++) { g.S.cash = 5000; PlayDay(g, false, null, game => sold += game.S.signatures.Sum(x => game.S.Menu(x).soldTonight)); }
        Assert(sold > 0, "no signature cocktails sold in three nights");
        Assert(g.RetireSignature(id) == null && !g.S.Menu(id).onMenu && g.S.signatures.Count == 2, "retire failed");
        // Uninvented recipes never appear on a fresh menu.
        var h = Game.NewCareer(72, 1);
        Assert(!h.S.menu.Exists(m => m.onMenu && Content.Drink(m.id).Signature), "a signature is on a new career's menu");
    }

    static void NewEvents()
    {
        foreach (int kind in new[] { EventKinds.LiveMusic, EventKinds.Karaoke, EventKinds.Match })
        {
            var g = Game.NewSandbox(31);
            g.S.unlockedItems.AddRange(new[] { "stage", "tv", "speakers" });
            Program.TryPlace(g, "stage"); Program.TryPlace(g, "tv"); Program.TryPlace(g, "speakers");
            g.Recompute();
            var act = g.S.agency.Find(a => a.kind == kind);
            Assert(act != null, $"no acts for {EventKinds.Names[kind]}");
            Assert(g.BookEvent(act.uid, 0, 150, EventKinds.DefaultTicket(kind)) == null, $"couldn't book {EventKinds.Names[kind]}");
            g.OpenDoors(); int t = 0;
            while (g.Phase == Phase.Service && t++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
            var n = g.LastNight;
            Assert(n.eventName != null && n.eventName.StartsWith(EventKinds.Names[kind]), $"event name '{n.eventName}'");
            Assert(n.eventOutcome != null && n.eventOutcome != "Didn't happen", $"{EventKinds.Names[kind]} outcome '{n.eventOutcome}'");
            Assert(g.S.GetFlag(EventKinds.FlagKey[kind] + "_hosted") == 1, "hosted flag not set");
        }
        // Without a screen, karaoke can't be booked.
        var h = Game.NewCareer(32, 1);
        h.S.items.RemoveAll(i => Content.Item(i.id).Fn == ItemFn.Screen); h.Recompute();
        var k = h.S.agency.Find(a => a.kind == EventKinds.Karaoke);
        Assert(h.BookEvent(k.uid, 1, 0, 0) != null, "booked karaoke with no screen");
        // Old saves without the new acts get them on load.
        h.S.agency.RemoveAll(a => a.kind >= EventKinds.LiveMusic);
        var reloaded = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(h.S, Json), Json));
        Assert(reloaded.S.agency.Exists(a => a.kind == EventKinds.Match), "old save didn't get the new acts");
    }

    static void AllCards()
    {
        var baseGame = Game.NewCareer(19, 1);
        for (int d = 0; d < 28; d++) PlayDay(baseGame, true);
        baseGame.S.volume = 80; // so the noise card qualifies
        baseGame.S.SetFlag("quiz_hosted", 3);
        var json = JsonSerializer.Serialize(baseGame.S, Json);
        int applied = 0;
        foreach (var card in Director.Cards)
        {
            if (card.Id == "residency" || card.Id == "bailiff") continue; // special flows, tested elsewhere
            for (int o = 0; o < card.Options.Count; o++)
            {
                var g = new Game(JsonSerializer.Deserialize<GameState>(json, Json));
                g.S.cash = 20000;
                if (card.When != null && !card.When(g.S)) { g.S.day = 28 + 3; g.S.weather = "Rain"; } // try the winter cards anyway
                g.S.pendingCard = card.Id;
                string text = card.Format != null ? card.Format(g) : card.Text;
                Assert(!string.IsNullOrWhiteSpace(text), $"{card.Id}: no text");
                var err = g.ChooseCard(o);
                Assert(err == null, $"{card.Id} option {o}: {err}");
                applied++;
                if (!PlayDay(g, true)) continue;
                Check(g);
            }
        }
        Assert(Director.Cards.Count >= 30, $"only {Director.Cards.Count} cards");
        Assert(applied >= 60, $"only {applied} card options applied");
    }

    static void ContentIntegrity()
    {
        var themeIds = Content.Themes.Select(t => t.Id).ToHashSet();
        Assert(Content.Items.Select(i => i.Id).Distinct().Count() == Content.Items.Count, "duplicate item ids");
        Assert(Content.Drinks.Select(d => d.Id).Distinct().Count() == Content.Drinks.Count, "duplicate drink ids");
        foreach (var it in Content.Items)
        {
            Assert(!string.IsNullOrWhiteSpace(it.Name) && !string.IsNullOrWhiteSpace(it.Model), $"{it.Id}: missing name or model");
            Assert(it.W >= 1 && it.H >= 1 && it.W <= 3 && it.H <= 3, $"{it.Id}: footprint {it.W}x{it.H}");
            Assert(it.Cost >= 0 && it.Cost <= 5000, $"{it.Id}: cost {it.Cost}");
            Assert(it.Vibe.Length == Axis.Count, $"{it.Id}: vibe has {it.Vibe.Length} axes");
            foreach (var t in it.Themes) Assert(themeIds.Contains(t), $"{it.Id}: unknown theme {t}");
            if (it.Fn == ItemFn.Seat) Assert(it.Capacity >= 1, $"{it.Id}: a seat with no seats");
        }
        foreach (var d in Content.Drinks)
        {
            Assert(Content.Supplier(d.Supplier) != null, $"{d.Id}: unknown supplier {d.Supplier}");
            Assert(d.DefaultPrice > d.UnitCost, $"{d.Id}: sells at a loss by default");
            foreach (var t in d.Themes) Assert(themeIds.Contains(t), $"{d.Id}: unknown theme {t}");
        }
        foreach (var st in Content.Floors.Concat(Content.Walls)) foreach (var t in st.Themes) Assert(themeIds.Contains(t), $"{st.Id}: unknown theme {t}");
        foreach (var m in Content.Music) Assert(m.SegLikes.Length == Content.Segments.Count, $"music {m.Id}: {m.SegLikes.Length} segment likes");
        foreach (var th in Content.Themes) Assert(Content.Items.Count(i => i.Themes.Contains(th.Id)) >= 6, $"theme {th.Id} has under 6 items");
        // Responsible design (brief 18.2): every theme has an alcohol-free drink that fits it, and no shots.
        foreach (var th in Content.Themes)
            Assert(Content.Drinks.Exists(d => !d.Alcoholic && !d.Signature && d.Themes.Contains(th.Id)), $"theme {th.Id} has no alcohol-free drink");
        Assert(!Content.Drinks.Exists(d => d.Name.ToLowerInvariant().Contains("shot")), "a shot crept into the drinks list");
    }

    static void Awards()
    {
        var g = Game.NewCareer(65, 1);
        g.S.goalIndex = Goals.Career.FindIndex(x => x.Text.Contains("Bar of the Year"));
        Assert(g.S.goalIndex > 0, "no Bar of the Year goal");
        var card = Director.Get("awards");
        g.S.day = 3 * 28 + 10; Assert(!card.When(g.S), "awards offered mid-summer");
        g.S.day = 3 * 28 + 22; Assert(card.When(g.S), "awards not offered in the last week of summer");
        // A strong season wins.
        g.S.rating = 4.8f; g.S.reputation = 90; g.S.tags.AddRange(new[] { "Great Service", "Best Comedy Night", "Hidden Gem" });
        for (int i = 0; i < 28; i++) g.S.history.Add(new NightRecord { day = i, satisfaction = 80 });
        Assert(Director.AwardsScore(g.S) >= Director.AwardsWinScore, $"strong season scored {Director.AwardsScore(g.S)}");
        g.S.pendingCard = "awards";
        Assert(g.ChooseCard(0) == null, "couldn't attend");
        Assert(g.S.GetFlag("bar_of_year") == 1 && g.S.items.Exists(i => i.id == "award_trophy"), "won but no trophy");
        g.CheckGoals();
        Assert(Goals.Career[g.S.goalIndex].Text.StartsWith("Act 4: open a second bar"), "Bar of the Year goal not completed: now on " + Goals.Career[g.S.goalIndex].Text);
        g.OpenDoors(); int t = 0; while (g.Phase == Phase.Service && t++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
        Assert(g.LastNight.moments.Exists(m => m.StartsWith("BAR OF THE YEAR")), "no announcement in the report");
        // A weak season doesn't.
        var h = Game.NewCareer(66, 1);
        h.S.rating = 3.2f; h.S.reputation = 60; h.S.tags.Add("Slow Service");
        Assert(Director.AwardsScore(h.S) < Director.AwardsWinScore, $"weak season scored {Director.AwardsScore(h.S)}");
    }

    static void Unlocks()
    {
        var g = Game.NewCareer(12, 1);
        var up = g.UpcomingUnlocks(3);
        Assert(up.Count == 3, $"expected 3 thresholds, got {up.Count}");
        Assert(up[0].rep > g.S.reputation && up[0].rep < up[1].rep && up[1].rep < up[2].rep, "thresholds not ascending above current reputation");
        Assert(up.All(u => u.items.All(i => !i.Hidden && i.UnlockRep == u.rep)), "wrong items in a group");
        g.S.reputation = 100;
        Assert(g.UpcomingUnlocks().Count == 0, "unlocks listed at max reputation");
        Assert(Game.NewSandbox(1).UpcomingUnlocks().Count == 0, "sandbox shouldn't list unlocks");
    }

    static void StaffingGuidance()
    {
        var g = Game.NewCareer(17, 1);
        int quiet = Economy.RecommendedBartenders(g.S, g.V);
        g.S.day = 5; g.S.reputation = 80; for (int i = 0; i < g.S.awareness.Length; i++) g.S.awareness[i] = 0.9f;
        int busy = Economy.RecommendedBartenders(g.S, g.V);
        Assert(busy > quiet, $"busy Saturday {busy} vs quiet {quiet}");
        Assert(busy <= g.V.BarPoints, $"recommended {busy} with only {g.V.BarPoints} serving points");
        Assert(Economy.BartendersTonight(g.S) == 1, "starting bar should have one bartender on");
        g.ToggleDayOff(g.S.staff[0].uid, g.S.DayOfWeek);
        Assert(Economy.BartendersTonight(g.S) == 0, "rota not respected");
    }

    static void SecondVenue()
    {
        var g = Game.NewCareer(29, 1);
        for (int i = 0; i < 14; i++) PlayDay(g, true);
        g.S.cash = 50000;
        g.S.reputation = 40;
        Assert(g.OpenSecondVenue("financial", "Number Two").error != null, "opened below the reputation gate");
        g.S.reputation = 90;
        g.S.signatures.Add(Content.Drinks.Find(d => d.Signature).Id);
        float income = g.ManagedIncomeEstimate();
        var (err, h) = g.OpenSecondVenue("financial", "Number Two");
        Assert(err == null && h != null, "couldn't open: " + err);
        var t = h.S;
        Assert(t.cash == 50000 - Game.SecondVenueCost, $"cash carried {t.cash}");
        Assert(t.day == g.S.day && t.district == "financial" && t.venues == 2 && t.firstBarName == g.S.barName && t.barName == "Number Two", "state not carried");
        Assert(t.reputation < g.S.reputation && t.reputation >= 12, "reputation should drop for a new room");
        Assert(t.Menu(t.signatures[0]).onMenu, "signature not on the new menu");
        Assert(t.managedIncome == income && income >= 0, "managed income");
        Assert(h.OpenSecondVenue("harbour", "Three").error != null, "a third venue shouldn't be possible");
        // The district shapes the crowd and the rent.
        var plain = Game.NewCareer(29, 1); plain.S.day = t.day; plain.S.reputation = t.reputation;
        Assert(Economy.WeeklyRent(t) > Economy.WeeklyRent(plain.S) * 1.15f, "financial district rent should be higher");
        var a = new float[Content.Segments.Count]; var b = new float[Content.Segments.Count];
        Economy.ExpectedArrivals(t, h.V, a, null, out _); Economy.ExpectedArrivals(plain.S, plain.V, b, null, out _);
        int afterWork = 5, students = 0;
        Assert(a[afterWork] / Math.Max(0.01f, a[students]) > 2f * b[afterWork] / Math.Max(0.01f, b[students]), "financial district should tilt to the after-work crowd");
        // The manager pays in on rent night.
        t.managedIncome = 1234;
        while (h.S.DayOfWeek != 6) PlayDay(h, true);
        PlayDay(h, true);
        Assert(h.S.history[h.S.history.Count - 1].moments.Exists(m => m.Contains("£1,234")), "no manager payment message");
        // Act 4: the goal chain follows the move, and Bar of the Year at the new bar finishes the career.
        int open = Goals.Career.FindIndex(x => x.Text.StartsWith("Act 4: open a second bar"));
        h.S.goalIndex = open; h.CheckGoals();
        Assert(h.S.goalIndex > open, "opening the second bar didn't complete its goal");
        h.S.goalIndex = Goals.Career.Count - 1;
        h.S.rating = 4.8f; h.S.reputation = 90; h.S.tags.AddRange(new[] { "Great Service", "Best Comedy Night", "Hidden Gem" });
        for (int i = 0; i < 28; i++) h.S.history.Add(new NightRecord { day = i, satisfaction = 80 });
        h.S.pendingCard = "awards";
        Assert(h.ChooseCard(0) == null, "couldn't attend the awards at the new bar");
        h.CheckGoals();
        Assert(h.S.GetFlag("bar_of_year_2") == 1 && h.S.goalIndex == Goals.Career.Count, "second Bar of the Year didn't finish Act 4");
        // District cards only turn up in their own district, in season.
        var fair = Director.Cards.Find(c => c.Id == "freshers_fair");
        var st = Game.NewCareer(31, 1).S; st.day = 3;
        Assert(!fair.When(st), "freshers' fair outside the University Quarter");
        st.district = "campus"; Assert(fair.When(st), "no freshers' fair on campus in autumn");
        st.day = 28 + 3; Assert(!fair.When(st), "freshers' fair in winter");
    }

    static void Customisation()
    {
        var g = Game.NewCareer(73, 1);
        g.S.cash = 10000;
        var it = g.S.items[0];
        float vibeBefore = g.V.Axes[0];
        Assert(g.PaintItem(it.uid, Content.Paints[3]) == null && it.tint == Content.Paints[3] && g.S.cash == 10000 - Content.PaintCost, "paint failed");
        Assert(Math.Abs(g.V.Axes[0] - vibeBefore) < 0.001f, "paint changed the vibe");
        Assert(g.PaintItem(it.uid, 0) == null && it.tint == 0, "couldn't strip the paint");
        Assert(Content.Floors.Count >= 13 && Content.Walls.Count >= 13, $"{Content.Floors.Count} floors, {Content.Walls.Count} walls");
        // Zones: a bar-area floor shares the floor's influence and counts towards themes.
        var lounge = g.V.Themes.Find(t => t.Def.Id == "lounge").Count;
        Assert(g.Execute(new StyleCmd { Kind = 2, Id = "parquet" }) == null && g.S.barFloor == "parquet", "bar-area floor");
        Assert(g.V.Themes.Find(t => t.Def.Id == "lounge").Count == lounge + 1, "zone didn't count towards the lounge theme");
        Assert(g.Execute(new StyleCmd { Kind = 3, Id = "damask" }) == null && g.S.featureWall == "damask", "feature wall");
        g.Undo();
        Assert(g.S.featureWall == "" && g.S.barFloor == "parquet", "undo didn't take the feature wall off");
        Assert(g.Execute(new StyleCmd { Kind = 2, Id = "" }) == null && g.S.barFloor == "", "couldn't match the room again");
        // Frontage.
        Assert(g.SetFrontage(false, Content.FrontColours[2]) == null && g.S.signColor == Content.FrontColours[2], "sign colour");
        Assert(g.SetFrontage(true, Content.FrontColours[5]) == null && g.S.awningColor == Content.FrontColours[5], "awning");
        Assert(g.SetFrontage(true, 0) == null && g.S.awningColor == 0, "couldn't take the awning down");
        // All of it survives save and load.
        g.PaintItem(it.uid, Content.Paints[9]); g.Execute(new StyleCmd { Kind = 3, Id = "teal" }); g.SetFrontage(true, Content.FrontColours[1]);
        var back = new Game(JsonSerializer.Deserialize<GameState>(Snapshot(g), Json));
        Assert(back.S.items[0].tint == Content.Paints[9] && back.S.featureWall == "teal" && back.S.awningColor == Content.FrontColours[1] && back.S.signColor == Content.FrontColours[2], "customisation lost on load");
    }

    static void RushHour()
    {
        // A busy Friday with one bartender: the queue builds.
        var g = Game.NewCareer(71, 1);
        g.S.day = 4; for (int i = 0; i < g.S.awareness.Length; i++) g.S.awareness[i] = 0.9f;
        g.Recompute();
        g.OpenDoors();
        var svc = g.Svc;
        int t = 0;
        while (!svc.RushAvailable && g.Phase == Phase.Service && t++ < 20000) { svc.Step(); g.EndServiceIfDone(); }
        Assert(svc.RushAvailable, "rush hour never offered on a busy night");
        int poured = 0, wrong = 0;
        for (int k = 0; k < 10; k++)
        {
            var (who, drink) = svc.NextRushOrder();
            if (who == null) { svc.Step(); continue; }
            var choices = svc.RushChoices(drink, k);
            Assert(choices.Exists(d => d.Id == drink.Id) && choices.Count >= 2 && choices.Count <= 4, "choices don't include the right drink");
            var wrongDrink = choices.Find(d => d.Id != drink.Id);
            int servedBefore = svc.Served;
            if (wrongDrink != null) { Assert(!svc.RushPour(wrongDrink.Id) && svc.Served == servedBefore, "a wrong pour served someone"); wrong++; }
            float takings = svc.Takings;
            Assert(svc.RushPour(drink.Id), "the right pour failed");
            Assert(svc.Served == servedBefore + 1 && svc.Takings > takings && who.drink?.Id == drink.Id, "right pour didn't serve");
            Assert(!svc.BarPoints.Exists(bp => bp.queue.Contains(who)), "served customer still queuing");
            poured++;
        }
        Assert(poured >= 5 && svc.RushServed == poured && svc.RushMisses == wrong, $"poured {poured}");
        while (g.Phase == Phase.Service && t++ < 40000) { svc.Step(); g.EndServiceIfDone(); }
        Assert(g.Phase != Phase.Service, "night didn't finish after a rush");
    }

    static void RivalBarTest()
    {
        var g = Game.NewCareer(67, 1);
        for (int d = 0; d < 20; d++) PlayDay(g, false);
        Assert(!Rivals.Active(g.S), "rival opened before week 4");
        for (int d = 0; d < 2; d++) PlayDay(g, false);
        Assert(Rivals.Active(g.S) && g.S.rival.opened >= Rivals.OpensOnDay, "rival didn't open");
        // It takes a share of the street.
        float with = Economy.ExpectedTotal(g.S, g.V);
        float strength = g.S.rival.strength; g.S.rival.strength = 0;
        float without = Economy.ExpectedTotal(g.S, g.V); g.S.rival.strength = strength;
        Assert(with < without, $"rival took no footfall ({with:0} vs {without:0})");
        // Weekly moves happen on rent nights.
        int movesBefore = 0;
        for (int d = 0; d < 28; d++) { PlayDay(g, false); movesBefore += g.LastNight.moments.Count(m => m.Contains(g.S.rival.name)); }
        Assert(movesBefore >= 3, $"only {movesBefore} rival moves in 4 weeks");
        // A counter-campaign knocks them back, once a week.
        g.S.cash = 5000; g.S.rival.strength = 70;
        Assert(Rivals.Counter(g) == null && g.S.rival.strength == 58, "counter-campaign failed");
        Assert(Rivals.Counter(g) != null, "two campaigns in a week");
        // A strong rival raises the awards bar; a weak one doesn't.
        g.S.rival.strength = 100; Assert(Rivals.AwardsNeeded(g.S) == 135, $"awards needed {Rivals.AwardsNeeded(g.S)}");
        g.S.rival.strength = 20; Assert(Rivals.AwardsNeeded(g.S) == Director.AwardsWinScore, "weak rival changed the awards bar");
        // Scenarios have no rival.
        var sc = Game.NewScenario("rescue", 3);
        for (int d = 0; d < 21 && PlayDay(sc, false); d++) { }
        Assert(!Rivals.Active(sc.S), "a rival opened in a scenario");
    }

    static void RegularStories()
    {
        // Driven directly: one regular, many visits.
        var g = Game.NewCareer(61, 1);
        g.OpenDoors();
        var svc = g.Svc;
        var r = new Regular { uid = 999, name = "Ada Okoro", seg = 0, favDrink = "lager", visits = 10, loyalty = 0.5f };
        g.S.regulars.Add(r);
        var rng = new Rng(5);
        var lines = new List<string>();
        for (int i = 0; i < 200 && !r.storyDone; i++) { r.visits++; var t = Stories.OnVisit(g.S, svc, r, rng); if (t != null) lines.Add(t); }
        Assert(r.storyDone && r.story == null, "the story never finished");
        var def = Stories.All.Find(d => lines[0] == string.Format(d.Stages[0], r.name));
        Assert(def != null && lines.Count == def.Stages.Length, $"{lines.Count} story lines for a {def?.Stages.Length}-stage arc");
        Assert(lines[lines.Count - 1].Contains(def.PayoffText), "no payoff line");
        Assert(r.loyalty == 1f && g.S.GetFlag("stories_done") == 1, "finale didn't stick");
        // A finished regular doesn't start another.
        for (int i = 0; i < 50; i++) Assert(Stories.OnVisit(g.S, svc, r, rng) == null, "a second story for the same regular");
        // Over a real career, stories happen on their own.
        var h = Game.NewCareer(62, 1);
        for (int d = 0; d < 140 && PlayDay(h, true); d++) { }
        Assert(h.S.regulars.Exists(x => x.story != null || x.storyDone), "no regular had a story in 20 weeks");
    }

    static void LiveMusicSound()
    {
        var g = Game.NewSandbox(33);
        g.S.unlockedItems.AddRange(new[] { "stage", "speakers" });
        Program.TryPlace(g, "stage"); Program.TryPlace(g, "speakers");
        g.Recompute();
        var act = g.S.agency.Find(a => a.kind == EventKinds.LiveMusic);
        act.style = "blues";
        Assert(g.BookEvent(act.uid, 0, 150, EventKinds.DefaultTicket(EventKinds.LiveMusic)) == null, "couldn't book the band");
        g.OpenDoors();
        var svc = g.Svc;
        bool heardBlues = false; int songEnds = 0, t = 0;
        while (g.Phase == Phase.Service && t++ < 20000)
        {
            svc.Step();
            if (svc.LiveGenre == "blues") heardBlues = true;
            songEnds += svc.SoundCues.Count(c => c == "cheer" || c == "applause");
            svc.SoundCues.Clear();
            g.EndServiceIfDone();
        }
        Assert(heardBlues, "the blues band never played blues");
        Assert(songEnds >= 4, $"only {songEnds} song endings");
        Assert(svc.LiveGenre == null, "still playing after the night");
    }

    static void MorePrestige()
    {
        var g = Game.NewCareer(59, 1);
        g.S.cash = 300000; g.S.reputation = 50;
        Assert(g.BuyPrestige("latelicence") != null, "late licence below its gate");
        g.S.reputation = 90;
        foreach (var id in new[] { "latelicence", "function", "rooms" }) Assert(g.BuyPrestige(id) == null, "couldn't build " + id);
        Assert(g.S.lateLicence && g.S.functionRoom && g.S.rooms, "flags not set");
        Assert(Economy.PrestigeUpkeep(g.S) == Economy.LateLicenceUpkeep + Economy.FunctionRoomUpkeep + Economy.RoomsUpkeep, "upkeep");
        // Late licence: Friday footfall up, Wednesday unchanged.
        g.S.day = 4; Assert(Economy.LateLicenceFootfall(g.S) > 1.1f, "no Friday boost");
        g.S.day = 2; Assert(Economy.LateLicenceFootfall(g.S) == 1f, "midweek boost");
        // Monday: private hire and room income in the takings.
        g.S.day = 7; float tour = g.S.awareness[(int)Seg.Tourists];
        PlayDay(g, true);
        var n = g.LastNight;
        Assert(n.moments.Exists(m => m.Contains("function room")), "no private hire on a Monday");
        Assert(n.takings >= Economy.PrivateHire + Economy.RoomsIncome * 0.7f, "hire and rooms income missing");
    }

    static void OutdoorSeating()
    {
        var g = Game.NewCareer(53, 1);
        g.S.garden = g.S.rooftop = true; g.S.day = 3 * 28 + 5; g.S.weather = "Sunny"; g.S.reputation = 60; g.S.cash = 50000;
        for (int i = 0; i < g.S.awareness.Length; i++) g.S.awareness[i] = 0.8f;
        g.Recompute();
        Assert(g.OpenDoors() == null, "couldn't open");
        var svc = g.Svc;
        Assert(svc.OutdoorSeats.Count == 18 + 12, $"outdoor seats {svc.OutdoorSeats.Count}");
        int maxGarden = 0, maxRoof = 0, ticks = 0; bool cameBack = false;
        var wasOut = new HashSet<Customer>();
        while (g.Phase == Phase.Service && ticks++ < 20000)
        {
            svc.Step(); g.EndServiceIfDone();
            int gs = 0, rs = 0;
            foreach (var c in svc.Customers)
            {
                if (c.state == CState.Seated && c.outdoorSeat >= 0)
                {
                    var seat = svc.OutdoorSeats[c.outdoorSeat];
                    Assert(Math.Abs(c.x - seat.x) < 0.01f && Math.Abs(c.y - seat.y) < 0.01f, "seated outdoors but not at the seat");
                    if (seat.roof) { rs++; Assert(c.elev > 1.6f, "on the roof but not up there"); } else gs++;
                    wasOut.Add(c);
                }
                if (wasOut.Contains(c) && c.state == CState.Queue) cameBack = true;
                Assert(float.IsFinite(c.x) && float.IsFinite(c.y), "customer position broke");
            }
            maxGarden = Math.Max(maxGarden, gs); maxRoof = Math.Max(maxRoof, rs);
        }
        Assert(maxGarden >= 3 && maxRoof >= 3, $"outdoor seats barely used: garden {maxGarden}, roof {maxRoof}");
        Assert(cameBack, "nobody came back in from outside for another drink");
    }

    static void OwnerDecisions()
    {
        // D7a prestige builds: gated, paid for, and they change the night's money.
        var g = Game.NewCareer(47, 1);
        g.S.cash = 200000; g.S.reputation = 45;
        Assert(g.BuyPrestige("kitchen") != null, "kitchen below its gate");
        g.S.reputation = 85;
        foreach (var id in new[] { "kitchen", "rooftop", "brewery" }) Assert(g.BuyPrestige(id) == null, "couldn't build " + id);
        Assert(g.BuyPrestige("kitchen") != null, "built a second kitchen");
        Assert(Economy.PrestigeUpkeep(g.S) == Economy.KitchenUpkeep + Economy.RooftopUpkeep + Economy.BreweryUpkeep, "upkeep");
        g.S.day = 3 * 28 + 5; g.S.weather = "Sunny";
        Assert(Economy.RooftopOpen(g.S), "rooftop shut on a sunny summer day");
        g.S.weather = "Rain"; Assert(!Economy.RooftopOpen(g.S), "rooftop open in the rain");
        g.S.weather = "Sunny"; g.S.day = 28 + 5; Assert(!Economy.RooftopOpen(g.S), "rooftop open in winter");
        PlayDay(g, true);
        var n = g.LastNight;
        Assert(n.moments.Exists(m => m.Contains("brewery sold")), "no brewery trade");
        Assert(n.takings >= n.customers * Economy.FoodSpend + Economy.BreweryTrade, "food and trade not in takings");
        // D9c expansion in instalments.
        var h = Game.NewCareer(48, 2);
        h.S.reputation = 40; h.S.cash = 5000;
        Assert(h.Expand() != null, "full-price expansion with £5k");
        Assert(h.ExpandInInstalments() == null && h.S.gridW > 16, "couldn't expand on instalments");
        Assert(Math.Abs(h.S.cash - 1000) < 0.01f && h.S.loanBalance > 11000 && h.S.loanDaily > 0, $"deposit/loan wrong: cash {h.S.cash}, loan {h.S.loanBalance}");
        Assert(h.ExpandInInstalments() != null, "expanded twice on one loan");
        // D1c cheap prices build a name; D7d fame slows at the top.
        var v = Game.NewCareer(49, 1);
        Assert(Economy.ValueBoost(v.S) == 0, "value boost at normal prices");
        foreach (var m in v.S.menu) m.price = Content.Drink(m.id).DefaultPrice * 0.8f;
        Assert(Economy.ValueBoost(v.S) > 0.95f, "no value boost at 20% off");
        Assert(Economy.FameDamping(50) == 1f && Economy.FameDamping(90) < 0.6f && Economy.FameDamping(100) >= 0.25f, "fame damping curve");
    }

    static void CareerStatsCount()
    {
        var g = Game.NewCareer(43, 1);
        float takings = 0; int customers = 0;
        for (int i = 0; i < 50; i++) { if (!PlayDay(g, true)) break; takings += g.LastNight.takings; customers += g.LastNight.customers; }
        var st = g.S.stats;
        Assert(st.nights == 50 && g.S.history.Count == 42, $"nights {st.nights}, history {g.S.history.Count}");
        Assert(st.customers == customers && Math.Abs(st.takings - takings) < 1f, "totals don't match the nights played");
        Assert(st.bestTakings > 0 && st.bestTakingsDay >= 0 && st.firstDay == 0, "best night not recorded");
        g.S.cash = 60000; g.S.reputation = 90;
        var (err, h) = g.OpenSecondVenue("campus", "Two");
        Assert(err == null && h.S.stats.nights == 50, "stats didn't follow you to the second bar");
        // A save from before career stats backfills from history.
        var node = System.Text.Json.Nodes.JsonNode.Parse(Snapshot(g)).AsObject();
        node.Remove("stats");
        var old = new Game(JsonSerializer.Deserialize<GameState>(node.ToJsonString(), Json));
        Assert(old.S.stats != null && old.S.stats.nights == 42, $"backfill gave {old.S.stats?.nights} nights");
    }

    static void SecondVenueSave()
    {
        var g = Game.NewCareer(41, 1);
        for (int i = 0; i < 7; i++) PlayDay(g, true);
        g.S.cash = 60000; g.S.reputation = 90;
        var (err, h) = g.OpenSecondVenue("harbour", "Quayside");
        Assert(err == null, err);
        h.S.managedIncome = 1500;
        PlayDay(h, true);
        var json = Snapshot(h);
        var back = new Game(JsonSerializer.Deserialize<GameState>(json, Json));
        Assert(back.S.district == "harbour" && back.S.venues == 2 && back.S.firstBarName == g.S.barName && back.S.managedIncome == 1500 && back.S.barName == "Quayside", "second-bar fields lost on load");
        Assert(Snapshot(back) == json, "state changed just by loading it");
        Assert(!back.SecondVenueUnlocked, "a loaded second bar offers a third");
        // An old save, from before the second bar existed.
        var node = System.Text.Json.Nodes.JsonNode.Parse(Snapshot(g)).AsObject();
        foreach (var k in new[] { "district", "venues", "firstBarName", "managedIncome" }) node.Remove(k);
        var old = new Game(JsonSerializer.Deserialize<GameState>(node.ToJsonString(), Json));
        Assert(string.IsNullOrEmpty(old.S.district) && old.S.venues <= 1 && old.S.managedIncome == 0, "old save didn't load as the first bar");
        Assert(old.SecondVenueUnlocked, "old save at reputation 90 should be able to open a second bar");
        Assert(Economy.DistrictShare(old.S, 0) == 1f, "old save picked up a district mix");
        PlayDay(old, true);
    }

    static void FullHouse()
    {
        var g = Game.NewCareer(37, 1);
        var rec = new NightRecord { turnedAway = 25 };
        Economy.Verdict(g.S, rec, new int[(int)Note.Count], 200);
        Assert(rec.problem != null && rec.problem.StartsWith("Full house") && rec.fix.Contains("prices up"), "no full-house pricing hint");
        foreach (var m in g.S.menu) m.price = Content.Drink(m.id).DefaultPrice * 1.2f;
        var rec2 = new NightRecord { turnedAway = 25 };
        Economy.Verdict(g.S, rec2, new int[(int)Note.Count], 200);
        Assert(rec2.problem == null, "suggested a rise when prices are already 20% up");
    }

    static void BeerGarden()
    {
        var g = Game.NewCareer(23, 1);
        g.S.cash = 20000;
        Assert(g.BuyGarden() != null, "garden bought below the reputation gate");
        g.S.reputation = 30;
        Assert(g.BuyGarden() == null && g.S.garden, "couldn't build the garden");
        // Summer sunshine: open, a big footfall boost and more room.
        g.S.day = 3 * 28 + 10; g.S.weather = "Sunny";
        Assert(Economy.GardenOpen(g.S) && Economy.GardenMult(g.S) > 1.3f, "summer sun should open the garden with a big boost");
        float withGarden = Economy.ExpectedTotal(g.S, g.V);
        g.S.garden = false; float without = Economy.ExpectedTotal(g.S, g.V); g.S.garden = true;
        Assert(withGarden > without * 1.25f, $"summer footfall with garden {withGarden:0} vs without {without:0}");
        g.OpenDoors();
        int cap = g.Svc.Capacity;
        while (g.Phase == Phase.Service) { g.Svc.Step(); g.EndServiceIfDone(); }
        // Rain closes it; winter needs heaters.
        g.S.weather = "Rain"; Assert(!Economy.GardenOpen(g.S), "open in the rain");
        g.S.day = 28 + 5; g.S.weather = "Cloudy"; Assert(!Economy.GardenOpen(g.S), "open in winter without heaters");
        Assert(g.BuyGardenHeaters() == null && Economy.GardenOpen(g.S), "heaters didn't open it in winter");
        var h = Game.NewCareer(23, 1); h.OpenDoors();
        Assert(cap >= h.Svc.Capacity + Economy.GardenCapacity, $"capacity {cap} vs {h.Svc.Capacity} without garden");
    }

    static void CashCrisisArc()
    {
        var g = Game.NewCareer(77, 1);
        // First time in the red: the bank's emergency loan.
        Night(g, -4000);
        Assert(g.S.pendingCard == "loan", $"expected the loan offer, got '{g.S.pendingCard}'");
        g.NextDay(); g.TakeEmergencyLoan();
        // Back in the red after the loan: a final demand and the bailiff card, not instant bankruptcy.
        Night(g, -4000);
        Assert(!g.S.bankrupt, "went bankrupt without a final demand");
        Assert(g.S.pendingCard == "bailiff", $"expected the bailiff card, got '{g.S.pendingCard}'");
        int deadline = g.FinalDemandDeadline;
        Assert(deadline > g.S.day, $"deadline {deadline} isn't after day {g.S.day}");
        g.NextDay();
        Assert(g.ChooseCard(0) == null, "couldn't sell something");
        // Stay in the red: bankrupt only once the deadline passes.
        for (int guard = 0; !g.S.bankrupt && guard < 20; guard++)
        {
            Night(g, -3500);
            if (!g.S.bankrupt) { Assert(g.S.day < deadline, $"still trading on day {g.S.day}, past the deadline {deadline}"); g.NextDay(); }
        }
        Assert(g.S.bankrupt && g.S.day >= deadline, $"bankrupt={g.S.bankrupt} on day {g.S.day}, deadline {deadline}");
        // Recovering clears the demand.
        var h = Game.NewCareer(78, 1);
        h.S.loansTaken = 1;
        Night(h, -4000);
        Assert(h.S.GetFlag("final_demand") > 0, "no final demand issued");
        h.NextDay(); h.ChooseCard(2);
        Night(h, 5000);
        Assert(h.S.GetFlag("final_demand") == 0 && !h.S.bankrupt, "final demand not cleared after recovering");
    }

    /// Plays one night starting from the given cash, skipping any unrelated morning card.
    static void Night(Game g, float cash)
    {
        if (g.S.pendingCard != null && g.S.pendingCard != "bailiff" && g.S.pendingCard != "loan") g.S.pendingCard = null;
        g.S.cash = cash;
        var err = g.OpenDoors();
        if (err != null) throw new Exception($"couldn't open on day {g.S.day}: {err}");
        int ticks = 0;
        while (g.Phase == Phase.Service && ticks++ < 20000) { g.Svc.Step(); g.EndServiceIfDone(); }
    }

    static void OldSaveLoads()
    {
        var a = Game.NewCareer(21, 1);
        for (int d = 0; d < 3; d++) PlayDay(a, true);
        // Fake a version-1 save: missing lists, a short awareness array, a drink and an item that don't exist.
        var node = System.Text.Json.Nodes.JsonNode.Parse(Snapshot(a)).AsObject();
        node["version"] = 1;
        foreach (var k in new[] { "flags", "seenTips", "cardHistory", "unlockedItems", "residencyOffer" }) node.Remove(k);
        node["awareness"] = new System.Text.Json.Nodes.JsonArray(0.3f, 0.2f, 0.4f);
        node["menu"].AsArray().RemoveAt(0);
        node["items"].AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse("{\"uid\":999,\"id\":\"retired_item\",\"x\":0,\"y\":0,\"rot\":0,\"wear\":0}"));
        var s = JsonSerializer.Deserialize<GameState>(node.ToJsonString(), Json);
        var g = new Game(s);
        Assert(g.S.version == SaveMigration.Current, $"version is {g.S.version}, expected {SaveMigration.Current}");
        Assert(g.S.awareness.Length == Content.Segments.Count, "awareness not resized to the segment count");
        Assert(g.S.menu.Count == Content.Drinks.Count, "missing drink not restored to the menu");
        Assert(!g.S.items.Exists(i => i.id == "retired_item"), "unknown item not removed");
        Invariants(g, 5, true);
    }

    static void Invariants(Game g, int nights, bool sensible)
    {
        for (int d = 0; d < nights; d++)
        {
            bool going = PlayDay(g, sensible);
            Check(g);
            if (!going) return; // game over is allowed; it just has to be reached cleanly
        }
    }

    public static void Check(Game g)
    {
        var s = g.S; var n = g.LastNight;
        string at = $"day {s.day}";
        Assert(float.IsFinite(s.cash), $"{at}: cash is {s.cash}");
        Assert(s.reputation >= 0 && s.reputation <= 100, $"{at}: reputation {s.reputation} outside 0..100");
        Assert(s.rating >= 0 && s.rating <= 5.0001f, $"{at}: rating {s.rating} outside 0..5");
        Assert(s.cleanliness >= 0 && s.cleanliness <= 100.0001f, $"{at}: cleanliness {s.cleanliness}");
        Assert(s.lineQuality >= 0 && s.lineQuality <= 100.0001f, $"{at}: line quality {s.lineQuality}");
        foreach (var m in s.menu) Assert(m.stock >= 0, $"{at}: negative stock for {m.id} ({m.stock})");
        foreach (var m in s.menu) Assert(m.price >= 0 && float.IsFinite(m.price), $"{at}: bad price for {m.id}");
        foreach (var st in s.staff) Assert(st.morale >= 0 && st.morale <= 100.0001f, $"{at}: {st.name} morale {st.morale}");
        foreach (var a in s.awareness) Assert(a >= 0 && a <= 1.0001f, $"{at}: awareness {a} outside 0..1");
        foreach (var it in s.items) Assert(Content.Item(it.id) != null, $"{at}: unknown item id {it.id}");
        Assert(s.items.Select(i => i.uid).Distinct().Count() == s.items.Count, $"{at}: duplicate item uids");
        if (n != null)
        {
            Assert(n.customers >= 0 && n.servedDrinks >= 0 && n.walkouts >= 0, $"{at}: negative night counts");
            Assert(float.IsFinite(n.takings) && n.takings >= 0, $"{at}: takings {n.takings}");
            Assert(float.IsFinite(n.profit), $"{at}: profit {n.profit}");
            Assert(n.satisfaction >= 0 && n.satisfaction <= 100.0001f, $"{at}: satisfaction {n.satisfaction}");
            foreach (var r in n.reviews) Assert(r.stars >= 1 && r.stars <= 5 && !string.IsNullOrWhiteSpace(r.text), $"{at}: bad review");
        }
    }

    static void Fuzz()
    {
        var g = Game.NewCareer(123, 1);
        var r = new Random(123);
        for (int d = 0; d < 21; d++)
        {
            bool going = PlayDay(g, true, (game, tick) =>
            {
                if (tick % 37 != 0) return;
                var svc = game.Svc;
                switch (r.Next(6))
                {
                    case 0: svc.StartHappyHour(); break;
                    case 1: svc.CollectGlasses(); break;
                    case 2: svc.SetOwnerBehindBar(r.Next(2) == 0); break;
                    case 3: if (svc.Incidents.Count > 0) svc.ResolveIncident(svc.Incidents[r.Next(svc.Incidents.Count)].id); break;
                    case 4: svc.EmergencyDelivery(game.S.menu[r.Next(game.S.menu.Count)].id); break;
                    case 5: svc.ChooseCrisis(r.Next(2)); break;
                }
            });
            Check(g);
            if (!going) return;
        }
    }

    static void Crises()
    {
        foreach (var kind in new[] { "inspector", "flood", "power", "keg" })
            for (int opt = -1; opt < 2; opt++)
            {
                var g = Game.NewCareer(77, 1);
                for (int d = 0; d < 8; d++) PlayDay(g, true);
                Service.ForceCrisis = kind;
                Crisis seen = null; float cash0 = 0;
                try
                {
                    PlayDay(g, true, (game, tick) =>
                    {
                        var svc = game.Svc;
                        if (svc.Crisis != null && seen == null) { seen = svc.Crisis; cash0 = game.S.cash; if (opt >= 0) Assert(svc.ChooseCrisis(opt) == null, $"{kind}: option {opt} refused"); }
                        if (svc.TapsOff) foreach (var m in game.S.menu) if (Service.IsKeg(Content.Drink(m.id))) Assert(!svc.InStock(m), "taps should be off");
                    }, game => { Assert(seen != null, $"{kind}: crisis never started"); Assert(seen.over, $"{kind}/{opt}: crisis never ended"); Assert(seen.outcome != null, $"{kind}: no outcome"); });
                }
                finally { Service.ForceCrisis = null; }
                Assert(g.S.history[g.S.history.Count - 1].moments.Exists(m => m == seen.outcome), $"{kind}: outcome missing from the report");
                Check(g);
            }
    }

    static void MiniGames()
    {
        Assert(Service.PintQuality(0.92f) == 1f && Service.PintQuality(1.02f) == -1f && Service.PintQuality(0.5f) < 0 && Service.PintQuality(0.99f) > 0, "pint scoring");
        Assert(Service.ShakeQuality(new[] { 0.01f, -0.02f, 0.0f, 0.03f }) > 0.75f, "a tight shake should be great");
        Assert(Service.ShakeQuality(new[] { 0.2f, -0.22f, 0.25f, 0.2f }) < 0.2f, "a sloppy shake should be poor");
        Assert(Service.ShakeQuality(new[] { 0f, 0f }) < Service.ShakeQuality(new[] { 0f, 0f, 0f, 0f }), "missing shakes cost");
        var g = Game.NewCareer(5, 1);
        PlayDay(g, true); PlayDay(g, true);
        int refuse = 0, n = 200; float cash0 = 0;
        PlayDay(g, true, (game, tick) =>
        {
            if (tick != 50) return;
            var svc = game.Svc;
            Assert(svc.StartDoorShift() == null, "door shift refused");
            for (int i = 0; i < n; i++)
            {
                var c = svc.NextIdCase(i);
                Assert(c.name == svc.NextIdCase(i).name && c.born == svc.NextIdCase(i).born, "ID cases should be deterministic");
                bool should = c.ShouldRefuse(svc.Today);
                if (should) refuse++;
                svc.JudgeId(c, !should);
            }
            Assert(svc.DoorCorrect == n && svc.DoorMistakes == 0 && svc.DoorCalm > 0.29f, "right calls should all count");
            var bad = svc.NextIdCase(999); int k = 999;
            while (!bad.ShouldRefuse(svc.Today)) bad = svc.NextIdCase(++k);
            Assert(svc.JudgeId(bad, true) != null && svc.DoorMistakes == 1, "letting a refusal in is a mistake");
            cash0 = game.S.cash;
        });
        Assert(refuse > n * 0.2 && refuse < n * 0.55, $"refusal share {refuse}/{n} should be a real choice");
        Check(g);
    }

    static void DesignDrinks()
    {
        Assert(Content.LabQuality(2, 0, 0) > Content.LabQuality(0, 2, 0) + 30, "a Whisky Sour should beat a gin espresso");
        Assert(Content.BrewQuality(1, 2, 2) > Content.BrewQuality(4, 2, 2) + 20, "a strong hoppy IPA should beat a strong hoppy lager");
        var g = Game.NewCareer(11, 1); g.S.cash = 50000;
        Assert(g.CreateHouseBeer(1, 1, 2) != null, "house beer needs the brewery");
        g.S.brewery = true; g.S.reputation = 80;
        string beer = Content.BrewId(1, 1, 2);
        Assert(g.CreateHouseBeer(1, 1, 2) == null && g.S.Menu(beer).onMenu, "brewing should put it on tap");
        Assert(g.RenameDrink(beer, "Dockside | Gold\nX") == null && !Content.Drink(beer).Name.Contains("|") && !Content.Drink(beer).Name.Contains("\n"), "rename strips separators");
        g.RenameDrink(beer, "Dockside Gold");
        string sig = Content.SignatureId(2, 0, 0);
        Assert(g.CreateSignature(2, 0, 0) == null, "signature");
        g.RenameDrink(sig, "The Harbourmaster");
        Assert(g.RenameDrink(Content.Drinks[0].Id, "Nope") != null, "can't rename stock drinks");
        Assert(Content.Drink(sig).Name == "The Harbourmaster" && Content.Drink(beer).Name == "Dockside Gold", "names applied");
        var json = System.Text.Json.JsonSerializer.Serialize(g.S, Json);
        var fresh = Game.NewCareer(12, 1);
        Assert(Content.Drink(sig).Name == Content.Drink(sig).DefaultName, "a new career should reset the names");
        var loaded = new Game(System.Text.Json.JsonSerializer.Deserialize<GameState>(json, Json));
        Assert(Content.Drink(sig).Name == "The Harbourmaster", "names should survive save and load");
        g.RenameDrink(sig, "");
        Assert(Content.Drink(sig).Name == Content.Drink(sig).DefaultName, "an empty name puts the original back");
        int reviewed = 0;
        for (int d = 0; d < 21 && reviewed == 0; d++) { PlayDay(g, true); reviewed = g.S.drinksReviewed.Count; }
        Assert(reviewed > 0, "the drinks writer should review a selling creation within three weeks");
        Assert(g.S.reviews.Exists(r => r.author.StartsWith("Hamish Gill")), "the review should be on the Reviews tab");
        Check(g);
    }

    static void Daily()
    {
        var day = new DateTime(2026, 11, 29);
        var a = Game.NewDaily(day); var b = Game.NewDaily(day);
        Assert(Snapshot(a) == Snapshot(b), "the same day should give the same challenge");
        var twists = new HashSet<int>(); var names = new HashSet<string>();
        for (int i = 0; i < 30; i++) { var g = Game.NewDaily(day.AddDays(i)); twists.Add(g.S.GetFlag("daily_twist")); names.Add(g.S.barName); Assert(g.S.DayOfWeek == 4, "a Friday"); Assert(g.IsDaily && g.Scenario != null, "daily mode"); }
        Assert(twists.Count >= 5 && names.Count >= 4, "a month of dailies should vary");
        PlayDay(a, true, null, g => Assert(g.ScenarioJustEnded && g.S.scenarioResult == 1, "one night should end the challenge"));
        PlayDay(b, true);
        var na = a.S.history[a.S.history.Count - 1]; var nb = b.S.history[b.S.history.Count - 1];
        Assert(Scenarios.DailyScore(na) == Scenarios.DailyScore(nb), "the same play should score the same");
        Assert(Scenarios.DailyScore(na) > 0, $"a sensible night should score ({Scenarios.DailyScoreText(na)})");
        Check(a);
    }

    static void Street()
    {
        var g = Game.NewCareer(21, 1);
        for (int d = 0; d < 8; d++) PlayDay(g, true);
        Assert(Neighbourhood.Active(g.S) && g.S.street.Count == Neighbourhood.Slots, "the street should be set up in week 2");
        float g0 = g.S.gentrify; var kinds0 = string.Join(",", g.S.street.ConvertAll(x => x.kind + x.name));
        bool council = false;
        for (int d = 0; d < 140 && PlayDay(g, true); d++) if (g.S.GetFlag("nb_council") >= 1) council = true;
        Assert(g.S.gentrify > g0, $"a well-run bar should lift the street ({g0:0.00} -> {g.S.gentrify:0.00})");
        Assert(string.Join(",", g.S.street.ConvertAll(x => x.kind + x.name)) != kinds0, "shops should change over twenty weeks");
        Assert(Neighbourhood.RentMult(g.S) >= 1f, "rent never drops below the lease");
        // Who walks past follows the street.
        var s = g.S; float keep = s.gentrify;
        s.gentrify = 0.9f; float upYP = Neighbourhood.ShareMult(s, (int)Seg.YoungPros), upSt = Neighbourhood.ShareMult(s, (int)Seg.Students);
        s.gentrify = 0.1f; float dnYP = Neighbourhood.ShareMult(s, (int)Seg.YoungPros), dnSt = Neighbourhood.ShareMult(s, (int)Seg.Students);
        s.gentrify = keep;
        Assert(upYP > dnYP && upSt < dnSt, "a trendy street brings young professionals and prices out students");
        Assert(council || g.S.gentrify < 0.4f, "crossing into up-and-coming should prompt the council consultation");
        var copy = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g.S, Json), Json));
        Assert(copy.S.street.Count == Neighbourhood.Slots && Math.Abs(copy.S.gentrify - g.S.gentrify) < 1e-4, "the street survives save and load");
        Check(g);
    }

    static void SharedBars()
    {
        var g = Game.NewCareer(31, 1);
        for (int d = 0; d < 5; d++) PlayDay(g, true);
        g.S.items[0].tint = 0x1f3b5c; g.S.featureWall = Content.Walls[3].Id; g.S.awningColor = 0x7a1f2b;
        var json = JsonSerializer.Serialize(SharedLayout.From(g.S, "Pub"), Json);
        var back = JsonSerializer.Deserialize<SharedLayout>(json, Json);
        Assert(back.Validate() == null, "a real bar should validate: " + back.Validate());
        var v = back.Build(7, false, out int skipped);
        Assert(skipped == 0, $"{skipped} items didn't fit on rebuild");
        Assert(v.S.mode == 4 && v.S.items.Count == g.S.items.Count && v.S.featureWall == g.S.featureWall && v.S.awningColor == 0x7a1f2b, "the visit should match the original");
        Assert(v.S.items.Exists(i => i.tint == 0x1f3b5c), "paint should travel");
        PlayDay(v, true); // you can run a night in someone else's bar
        var keep = back.Build(8, true, out _);
        Assert(keep.S.mode == 1, "copying makes a sandbox");
        var bad = JsonSerializer.Deserialize<SharedLayout>(json, Json); bad.items[0].id = "nuclear_reactor";
        Assert(bad.Validate() != null, "unknown furniture should be refused");
        bad = JsonSerializer.Deserialize<SharedLayout>(json, Json); bad.gridW = 500;
        Assert(bad.Validate() != null, "a silly room size should be refused");
        bad = JsonSerializer.Deserialize<SharedLayout>(json, Json); bad.items.RemoveAll(i => Content.Item(i.id).Fn == ItemFn.BarCounter);
        Assert(bad.Validate() != null, "a bar needs a bar");
        bad = JsonSerializer.Deserialize<SharedLayout>(json, Json); bad.items.Add(new SharedItem { id = bad.items[1].id, x = bad.items[1].x, y = bad.items[1].y });
        Assert(bad.Validate() == null && bad.Build(9, false, out int sk2).S.items.Count == g.S.items.Count && sk2 == 1, "overlapping furniture is skipped, not crashed on");
    }

    static void Dining()
    {
        var g = Game.NewCareer(41, 1);
        PlayDay(g, true);
        Assert(g.LastNight.takings > 0 && Food.Entry(g.S, "crisps").onMenu, "snacks on from night one");
        Assert(g.ToggleDish("burger") != null, "a burger needs a kitchen");
        g.S.cash = 50000; g.S.reputation = 30;
        Assert(g.BuyPrestige("galley") == null && Food.Tier(g.S) == 1, "galley");
        Assert(g.ToggleDish("steak") != null, "steak needs the full kitchen");
        foreach (var id in new[] { "burger", "fish_chips", "pie", "loaded_fries", "wings", "curry" }) Assert(g.ToggleDish(id) == null, "dish " + id);
        Assert(g.ToggleDish("halloumi") != null, "the galley cooks six at most");
        // No chef: hot food is off.
        int covers = -1, snacks = 0, plates = 0; float foodTakings = 0, quality = 0;
        PlayDay(g, false, (game, t) => { if (game.Svc.Finished) { covers = game.Svc.Covers; } });
        Assert(covers == 0, $"no chef should mean no hot food ({covers})");
        var a = g.S.applicants[0]; a.role = Roles.Chef; Assert(g.Hire(a.uid) == null, "hire a chef");
        var f = g.S.applicants.FirstOrDefault(x => x.role == Roles.Floor) ?? g.S.applicants[0]; f.role = Roles.Floor; g.Hire(f.uid);
        for (int d = 0; d < 6; d++)
            PlayDay(g, false, (game, t) =>
            {
                var svc = game.Svc;
                foreach (var i in svc.Incidents) if (i.kind == IncidentKind.Plate && !i.resolved) plates = Math.Max(plates, 1);
                if (svc.Finished) { covers = Math.Max(covers, svc.Covers); snacks += svc.SnacksSold; foodTakings += svc.FoodTakings; quality = Math.Max(quality, svc.AvgFoodQuality); }
            });
        Assert(covers > 3 && plates > 0 && foodTakings > 50 && quality > 10, $"the kitchen should serve: covers {covers}, plates {plates}, food £{foodTakings:0}, quality {quality:0}");
        var n = g.LastNight;
        Assert(Math.Abs(n.takings - n.costs - n.profit) < 1f, "the night's money adds up");
        var copy = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g.S, Json), Json));
        Assert(Food.Entry(copy.S, "burger").onMenu && copy.S.galley, "the menu survives save and load");
        Check(g);
    }

    static Game KitchenGame(ulong seed)
    {
        var g = Game.NewCareer(seed, 1);
        PlayDay(g, true);
        g.S.cash = 50000; g.S.reputation = 30; g.BuyPrestige("galley");
        foreach (var id in new[] { "burger", "fish_chips", "pie", "loaded_fries", "wings", "curry" }) g.ToggleDish(id);
        var a = g.S.applicants[0]; a.role = Roles.Chef; g.Hire(a.uid);
        var f = g.S.applicants[0]; f.role = Roles.Floor; g.Hire(f.uid);
        return g;
    }

    static void FoodPrep()
    {
        var g = KitchenGame(51);
        g.SetPrepCovers(2);
        int covers = 0; float waste = -1;
        PlayDay(g, false, (game, t) => { if (game.Svc.Finished) covers = game.Svc.Covers; });
        Assert(covers <= 2, $"only 2 plates prepped, {covers} served");
        Assert(g.S.food.Exists(x => x.missedTonight > 0) || covers < 2, "people should miss out when the kitchen runs out");
        g.SetPrepCovers(80);
        PlayDay(g, false, (game, t) => { if (game.Svc.Finished) waste = game.Svc.FoodWaste; });
        Assert(waste > 0, "over-prepping should waste food");
        g.SetPrepCovers(-1);
        Assert(Food.CoversTonight(g.S) == Food.SuggestedCovers(g.S) && g.S.coversAvg > 0, "auto prep follows demand");
        // Premium produce makes better plates than basic.
        float qb = 0, qp = 0;
        for (int k = 0; k < 2; k++)
        {
            var h = KitchenGame(61); h.SetProduce(k == 0 ? 0 : 2);
            float q = 0; for (int d = 0; d < 3; d++) PlayDay(h, false, (game, t) => { if (game.Svc.Finished && game.Svc.Covers > 0) q += game.Svc.AvgFoodQuality; });
            if (k == 0) qb = q; else qp = q;
        }
        Assert(qp > qb, $"premium produce should taste better ({qp:0} vs {qb:0})");
        // The critic.
        g.S.SetFlag("food_critic", g.S.day + 1);
        PlayDay(g, false);
        Assert(g.S.reviews.Exists(r => r.author.StartsWith("Marguerite Bell")), "the restaurant critic should publish");
        Check(g);
    }

    static void FoodOccasions()
    {
        // The special sells more of that dish.
        int Sold(string special)
        {
            var g = KitchenGame(71); g.SetPrepCovers(200); if (special != null) Assert(g.SetSpecial(special) == null, "set special");
            int n = 0; for (int d = 0; d < 4; d++) PlayDay(g, false, (game, t) => { if (game.Svc.Finished) n += Food.Entry(game.S, "curry").soldTonight; });
            return n;
        }
        int plain = Sold(null), boosted = Sold("curry");
        Assert(boosted > plain, $"the special should sell more ({boosted} vs {plain})");
        var h = KitchenGame(72);
        Assert(h.SetSpecial("steak") != null, "the special must be on the menu");
        Assert(h.HostSupperClub() != null, "a supper club needs the full kitchen");
        h.S.cash = 80000; h.S.reputation = 60; Assert(h.BuyPrestige("kitchen") == null, "full kitchen");
        foreach (var id in new[] { "steak", "sticky_toffee", "roast_beef" }) Assert(h.ToggleDish(id) == null, "dish " + id);
        Assert(h.HostSupperClub() == null, "book the supper club");
        Assert(h.HostSupperClub() != null, "only one a night");
        int guests = 0; float tickets = 0;
        PlayDay(h, false, (game, t) => { if (game.Svc.Finished) { guests = game.Svc.SupperGuests; tickets = game.Svc.TicketIncome; } });
        Assert(guests >= 4 && tickets >= guests * Food.SupperTicket, $"supper club guests {guests}, tickets £{tickets}");
        Assert(h.LastNight.moments.Exists(m => m.StartsWith("Supper club")), "the report should cover the supper club");
        // A Sunday roast pulls in locals.
        while (h.S.DayOfWeek != 6) PlayDay(h, false);
        Assert(Food.DrawMult(h.S, (int)Seg.Locals) > 1.15f, "the roast should draw locals on a Sunday");
        Check(h);
    }

    static void StreetFront()
    {
        var g = Game.NewCareer(81, 1);
        float cash = g.S.cash, foot0 = Frontage.FootMult(g.S);
        Assert(g.SetStreetFront("facade", Frontage.Facades[0]) == null && g.S.cash < cash, "paint costs");
        foreach (var k in new[] { "baskets", "festoon", "lanterns", "aboard" }) Assert(g.SetStreetFront(k, 1) == null, k);
        Assert(g.SetStreetFront("sign", 2) == null && g.S.signStyle == 2, "neon sign");
        Assert(g.SetStreetFront("planters", 3) == null && g.S.planterStyle == 3, "olive trees");
        Assert(Frontage.FootMult(g.S) > foot0 && Frontage.FootMult(g.S) <= 1.05f, "kerb appeal draws a few more, capped at 5%");
        float st0 = Frontage.SegMult(g.S, (int)Seg.SportsFans);
        Assert(g.TogglePoster("sports") != null || g.S.items.Exists(i => Content.Item(i.id).Fn == ItemFn.Screen), "a sport poster needs a screen");
        Assert(g.TogglePoster("food") != null, "a food poster needs a kitchen");
        Assert(g.TogglePoster("quiz") == null && g.TogglePoster("happy") == null && g.TogglePoster("ale") == null, "three posters");
        Assert(g.TogglePoster("dogs") != null, "three is the limit");
        Assert(Frontage.SegMult(g.S, (int)Seg.Students) > 1.05f, "quiz and happy hour posters draw students");
        Assert(g.TogglePoster("quiz") == null && !g.S.posters.Contains("quiz"), "take one down");
        var copy = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g.S, Json), Json));
        Assert(copy.S.signStyle == 2 && copy.S.festoon && copy.S.posters.Count == 2, "survives save and load");
        var shared = JsonSerializer.Deserialize<SharedLayout>(JsonSerializer.Serialize(SharedLayout.From(g.S, ""), Json), Json);
        shared.posters.Add("not_a_poster");
        var v = shared.Build(3, false, out _);
        Assert(v.S.facadeColor == Frontage.Facades[0] && v.S.aboard && v.S.posters.Count == 2, "the street front travels with a shared bar; junk posters are dropped");
        PlayDay(g, true);
        Check(g);
    }

    static void Weekly()
    {
        var g = Game.NewCareer(91, 0);
        for (int d = 0; d < 10; d++) PlayDay(g, true);
        Assert(string.IsNullOrEmpty(g.S.weekly), "no weekly challenge while the acts are running");
        g.S.goalIndex = Goals.Career.Count; // the career is done
        var seen = new HashSet<string>(); int paid = 0;
        for (int d = 0; d < 42 && PlayDay(g, true); d++)
        {
            Assert(!string.IsNullOrEmpty(g.S.weekly) && Challenges.Get(g.S.weekly) != null && g.S.weeklyTarget > 0, "a challenge every day once the acts are done");
            Assert(Challenges.ProgressText(g).Length > 0 && Challenges.Describe(g) != null, "describable");
            seen.Add(g.S.weekly);
            if (g.LastNight.moments.Exists(m => m.StartsWith("Weekly challenge done"))) paid++;
        }
        Assert(seen.Count >= 4, $"six weeks should bring several different challenges ({seen.Count})");
        Warnings.Add($"weekly challenges: {paid} of 6 weeks completed by the scripted player ({string.Join(", ", seen)})");
        // Force an easy one and check the payout.
        g.S.weekly = "happy"; g.S.weeklyTarget = 1; g.S.weeklyStart = g.S.day; g.S.SetFlag(Challenges.Flag + "done", 0);
        float cash = g.S.cash; int streak = g.S.weeklyStreak;
        PlayDay(g, true);
        Assert(g.LastNight.satisfaction < 75 || (g.S.GetFlag(Challenges.Flag + "done") == 1 && g.S.weeklyStreak == streak + 1), "a met challenge pays and extends the streak");
        var copy = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g.S, Json), Json));
        Assert(copy.S.weekly == g.S.weekly && copy.S.weeklyTarget == g.S.weeklyTarget, "survives save and load");
        Check(g);
    }

    static void TrophyCabinet()
    {
        var g = Game.NewCareer(101, 1);
        for (int d = 0; d < 40 && PlayDay(g, true); d++) { }
        Assert(g.S.trophies.Contains("first_night"), "the first trophy comes on night one");
        Assert(g.S.trophies.Count == g.S.trophies.Distinct().Count(), "each trophy once");
        Assert(g.S.trophies.All(id => Trophies.Get(id) != null), "only real trophies");
        Assert(Trophies.All.Select(t => t.Id).Distinct().Count() == Trophies.All.Count, "trophy ids are unique");
        int n = g.S.trophies.Count;
        g.S.cash = 200000; g.S.reputation = 92;
        PlayDay(g, false); // no prep, so the scripted player doesn't spend it first
        Assert(g.S.trophies.Contains("hundred_k") && g.S.trophies.Contains("rep_90") && g.S.trophies.Count > n, "big milestones award trophies");
        Assert(g.LastNight.moments.Exists(m => m.StartsWith("New trophy")), "a new trophy makes the report");
        var copy = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g.S, Json), Json));
        Assert(copy.S.trophies.Count == g.S.trophies.Count, "survives save and load");
        var sand = Game.NewSandbox(3); PlayDay(sand, true);
        Assert(sand.S.trophies.Count == 0, "no trophies in the sandbox");
        Check(g);
    }

    static void CityAwards()
    {
        var g = Game.NewCareer(111, 1);
        for (int d = 0; d < 60; d++) PlayDay(g, true);
        g.S.goalIndex = Goals.Career.Count;
        Assert(!Loab.Sim.Awards.CardDue(g.S) || g.S.Season == 3, "only at the end of summer");
        g.S.day = 112 + 3 * 28 + 22; // year 2, the last week of summer
        Assert(Loab.Sim.Awards.CardDue(g.S), "the ceremony is due");
        g.S.reputation = 95; g.S.rating = 4.8f; g.S.cleanliness = 95; g.S.facadeColor = Frontage.Facades[0]; g.S.baskets = g.S.festoon = g.S.aboard = true; g.S.planterStyle = 2;
        float cash = g.S.cash;
        Loab.Sim.Awards.Attend(g);
        Assert(!Loab.Sim.Awards.CardDue(g.S), "once a year");
        Assert(g.S.cash >= cash + 1000 && g.S.GetFlag("award_kept") > 0, "a well-kept, decorated pub should win Best Kept Pub");
        var moments = new List<string>();
        Loab.Sim.Awards.Announce(g.S, moments);
        Assert(moments.Count == 1 && moments[0].StartsWith("The City Bar Awards"), "the report announces it");
        g.S.day += 112;
        Assert(Loab.Sim.Awards.CardDue(g.S), "and again next year");
        Assert(Director.Cards.Exists(c => c.Id == "city_awards"), "there's a card for it");
    }

    static void RetireLegacy()
    {
        var g = Game.NewCareer(121, 1);
        for (int d = 0; d < 30; d++) PlayDay(g, true);
        int score = Legacy.Score(g.S);
        Assert(score > 0, "a career has a score");
        g.S.cash += 50000;
        Assert(Legacy.Score(g.S) > score, "more money, more score");
        int offer = Legacy.BuyoutOffer(g.S);
        Assert(offer >= 40000, "a serious offer");
        float cash = g.S.cash;
        int final = Legacy.Retire(g, offer);
        Assert(g.S.retired && g.Phase == Phase.GameOver && g.S.cash >= cash + offer && final == g.S.GetFlag("retire_score"), "selling up ends the career with the money and a score");
        var copy = new Game(JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(g.S, Json), Json));
        Assert(copy.Phase == Phase.GameOver && copy.S.retired, "a retired career reloads as retired");
        Assert(Director.Cards.Exists(c => c.Id == "buyout"), "the offer card exists");
        // Perks for the next career.
        foreach (var perk in Legacy.PerkIds)
        {
            var n = Game.NewCareer(122, 1); float rep = n.S.reputation, c0 = n.S.cash; int staff = n.S.staff.Count, sigs = n.S.signatures.Count;
            Legacy.ApplyPerk(n, perk);
            Assert(n.S.legacyPerk == perk, "perk recorded");
            Assert(perk != "name" || n.S.reputation > rep, "known name");
            Assert(perk != "savings" || n.S.cash == c0 + 3000, "savings");
            Assert(perk != "recipe" || (n.S.signatures.Count == sigs + 1 && n.S.Menu(n.S.signatures[0]).onMenu), "recipe");
            Assert(perk != "bartender" || n.S.staff.Count == staff + 1, "bartender");
            PlayDay(n, true);
            Check(n);
        }
    }

    static void LateCards()
    {
        var g = Game.NewCareer(131, 1);
        for (int d = 0; d < 14; d++) PlayDay(g, true);
        foreach (var id in new[] { "developer", "tribunal", "listed" }) Assert(Director.Cards.Exists(c => c.Id == id), id + " card");
        var dev = Director.Cards.Find(c => c.Id == "developer");
        Assert(!dev.When(g.S), "no developer in the first year");
        float rent = Economy.WeeklyRent(g.S);
        g.S.SetFlag("rent_up", 1);
        Assert(Economy.WeeklyRent(g.S) > rent * 1.05f, "taking the developer's money raises the rent");
        g.S.SetFlag("rent_up", 0); g.S.SetFlag("rent_cut_until", g.S.day + 10);
        Assert(Economy.WeeklyRent(g.S) < rent * 0.9f, "winning the tribunal cuts the rent");
        g.S.SetFlag("rent_cut_until", 0);
        int up = Economy.PrestigeUpkeep(g.S); g.S.SetFlag("heritage_upkeep", 1);
        Assert(Economy.PrestigeUpkeep(g.S) == up + 30, "listed-building upkeep");
        var listed = Director.Cards.Find(c => c.Id == "listed");
        g.S.stats.nights = 150; g.S.reputation = 75;
        Assert(listed.When(g.S), "a well-known old pub gets listed");
    }
}
