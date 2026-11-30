using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    public static class Economy
    {
        public static string[] EventNames => EventKinds.Names;
        public static string EventName(int kind) => EventNames[Math.Max(0, Math.Min(EventNames.Length - 1, kind))];
        /// <summary>How much a segment wants to come to / join in with this kind of event.</summary>
        public static float EventAffinity(SegmentDef d, int kind) => EventKinds.Affinity(d, kind);

        public const float RentPerWeek = 1650f;
        public const float UtilitiesPerNight = 60f;
        /// How strongly footfall falls as prices rise above normal (times each segment's price sensitivity).
        public const float PriceElasticity = 4.0f;
        /// How strongly footfall rises when prices are below normal ("great value" draws a crowd).
        public const float ValueDraw = 0.6f; // was 1.2: cheap prices now build a name over time (D1 option c) rather than an instant crowd
        public const float BaseFootfall = 260f;

        // ---- Difficulty and running costs (task T5) ---------------------------------------------------
        /// Supplier prices: Relaxed 0.92x, Hardcore 1.05x.
        public static float CostMult(GameState s) => s.difficulty == 0 ? 0.92f : s.difficulty == 2 ? 1.08f : 1f;
        /// Footfall: Relaxed 1.08x, Hardcore 0.96x.
        public static float FootfallMult(GameState s) => (s.difficulty == 0 ? 1.08f : s.difficulty == 2 ? 0.96f : 1f) * (Content.District(s.district)?.FootMult ?? 1f);
        /// The district's pull on each crowd (second venue, task P5); 1 for the original bar.
        public static float DistrictShare(GameState s, int seg)
        {
            var d = Content.District(s.district);
            return (d == null || seg >= d.ShareMult.Length ? 1f : d.ShareMult[seg]) * Neighbourhood.ShareMult(s, seg);
        }
        /// The landlord reviews the rent as the bar's reputation grows, and a bigger unit costs more.
        public static float WeeklyRent(GameState s)
        {
            float diff = s.difficulty == 0 ? 0.8f : s.difficulty == 2 ? 1.2f : 1f;
            float rent = RentPerWeek * diff * (1f + s.reputation / 100f * 0.75f) * (float)Math.Pow(s.gridW / 16f, 0.7) * (Content.District(s.district)?.RentMult ?? 1f) * Neighbourhood.RentMult(s)
                         * (s.GetFlag("rent_up") > 0 ? 1.1f : 1f) * (s.day < s.GetFlag("rent_cut_until") ? 0.85f : 1f); // late-game cards
            return (float)Math.Round(rent / 10f) * 10f;
        }

        public static readonly string[] Weathers = { "Sunny", "Cloudy", "Rain", "Storm", "Mild" };

        public static float WeatherMult(string w) => w switch
        {
            "Sunny" => 1.08f, "Mild" => 1.04f, "Rain" => 0.85f, "Storm" => 0.68f, _ => 1f,
        };

        public static float SeasonMult(GameState s)
        {
            int dayInSeason = s.day % 28;
            switch (s.Season)
            {
                case 0: return 1.0f;                                   // autumn (freshers' week is on the Calendar)
                case 1: return 1.05f;                                  // winter (Christmas, New Year and Dry January are on the Calendar)
                case 2: return 1.0f;
                default: return 1.12f;                                 // summer
            }
        }

        // ---- Seasons that matter (task C1) -------------------------------------------------------------

        /// How much more (or less) people want a kind of drink, given the season and tonight's weather.
        public static float SeasonalDrinkMult(GameState s, DrinkCat cat)
        {
            float m = Calendar.DrinkMult(s, cat);
            switch (s.Season)
            {
                case 1: // winter
                    if (cat == DrinkCat.Hot) m *= 2.5f; else if (cat == DrinkCat.Stout) m *= 1.3f; else if (cat == DrinkCat.Wine) m *= 1.15f;
                    else if (cat == DrinkCat.Cider || cat == DrinkCat.Lager) m *= 0.85f;
                    break;
                case 3: // summer
                    if (cat == DrinkCat.Cider) m *= 1.5f; else if (cat == DrinkCat.Lager) m *= 1.3f; else if (cat == DrinkCat.AlcoholFree) m *= 1.2f;
                    else if (cat == DrinkCat.Hot) m *= 0.3f; else if (cat == DrinkCat.Stout) m *= 0.8f;
                    break;
            }
            switch (s.weather)
            {
                case "Sunny": if (cat == DrinkCat.Lager || cat == DrinkCat.Cider) m *= 1.2f; else if (cat == DrinkCat.Hot) m *= 0.6f; break;
                case "Rain":
                case "Storm": if (cat == DrinkCat.Hot) m *= 1.4f; else if (cat == DrinkCat.Stout) m *= 1.1f; break;
            }
            return m;
        }

        /// The season's trend: cosy, intimate bars draw better in winter; lively ones in summer. Roughly ±8%.
        public static float SeasonalVibeMult(GameState s, VibeReport v)
        {
            if (v == null) return 1f;
            if (s.Season == 1) return 1f + (v.Axes[Axis.Intimacy] - 50f) / 50f * 0.08f;
            if (s.Season == 3) return 1f + (v.Axes[Axis.Energy] - 50f) / 50f * 0.08f;
            return 1f;
        }

        /// Sunny summer nights wear staff out faster.
        public static bool Heatwave(GameState s) => s.Season == 3 && s.weather == "Sunny";

        public static string SeasonNote(GameState s)
        {
            int d = s.day % 28;
            var cal = Calendar.Today(s);
            if (cal != null) return cal.Blurb;
            if (Heatwave(s)) return "A hot summer night: cider and lager will fly, and staff will tire faster.";
            if (s.Season == 1 && d < 14 && (s.weather == "Rain" || s.weather == "Storm")) return "A cold, wet winter night: hot drinks and stout sell well, and cosy bars win.";
            if (s.Season == 3) return "Summer evenings: everyone's out.";
            return null;
        }

        /// <summary>Expected customers per segment tonight, plus extra event-driven arrivals.</summary>
        public static void ExpectedArrivals(GameState s, VibeReport v, float[] outExpected, BookedEvent ev, out float eventExtra)
        {
            float foot = BaseFootfall * FootfallMult(s) * SeasonMult(s) * SeasonalVibeMult(s, v) * WeatherMult(s.weather) * GardenMult(s) * RooftopMult(s) * LateLicenceFootfall(s) * Rivals.FootfallMult(s, v) * Neighbourhood.FootMult(s) * Frontage.FootMult(s) * (1f - s.rivalPressure * 0.3f);
            if (s.day == 0) foot *= 1.5f; // opening-night curiosity
            float rep = 0.35f + s.reputation / 100f * 1.25f;
            float ratio = VibeCalc.PriceRatio(s);
            bool canServe = v.BarPoints > 0;
            eventExtra = 0;
            for (int i = 0; i < Content.Segments.Count; i++)
            {
                var d = Content.Segments[i];
                float day = d.DayWeights[s.DayOfWeek] * (s.DayOfWeek >= 4 ? 1.15f : 1f);
                float price = (float)Math.Exp(-d.PriceSensitivity * Math.Max(0, ratio - 1f) * PriceElasticity) * (1f + d.PriceSensitivity * Math.Max(0, 1f - ratio) * ValueDraw);
                float ent = 1f + d.Games * Math.Min(v.Games, 3) * 0.06f + d.Screens * (v.Screens > 0 ? 0.22f : 0f) + d.Stage * (v.HasStage ? 0.06f : 0f);
                float theme = 1f;
                if (v.ActiveTheme != null && d.ThemeAffinity.TryGetValue(v.ActiveTheme.Def.Id, out float aff)) theme += aff * 0.25f;
                float sports = (s.DayOfWeek == 2 || s.DayOfWeek == 5) && i == (int)Seg.SportsFans && v.Screens > 0 ? 1.5f : 1f; // match days
                if (i == (int)Seg.Tourists) sports *= s.Season == 3 ? 1.8f : s.Season == 1 ? 0.6f : 1f; // tourist season
                if (s.GetFlag("food_truck") == 1 && (s.DayOfWeek == 4 || s.DayOfWeek == 5)) sports *= 1.08f;   // the street-food van
                float appeal = (0.15f + 0.85f * v.SegMatch[i]) * rep * price * ent * theme * sports * Calendar.SegmentMult(s, v, i) * Food.DrawMult(s, i) * Frontage.SegMult(s, i);
                float social = 1f + s.socialPostBoost;
                outExpected[i] = canServe ? foot * d.Share * DistrictShare(s, i) * s.awareness[i] * appeal * day * social : 0;

                if (ev != null)
                {
                    float aff2 = EventAffinity(d, ev.kind);
                    float draw = EventKinds.BaseDraw(ev.kind) * (ev.kind == EventKinds.Match && Calendar.Today(s)?.NeedsScreens == true ? 2.2f : 1f)
                                 + ev.act.following * 0.25f + ev.promo * 0.06f;
                    float ticketDrag = ev.ticket > 0 ? (float)Math.Exp(-ev.ticket * 0.05f * d.PriceSensitivity) : 1f;
                    eventExtra += draw * aff2 * d.Share * DistrictShare(s, i) * (0.4f + v.SegMatch[i]) * rep * ticketDrag * 1.6f * (ev.kind == EventKinds.Match && Rivals.Active(s) && s.rival.matchUndercut ? 0.8f : 1f);
                }
            }
        }

        public static float ExpectedTotal(GameState s, VibeReport v)
        {
            var e = new float[Content.Segments.Count];
            var ev = s.events.Find(x => x.day == s.day);
            ExpectedArrivals(s, v, e, ev, out float extra);
            float t = extra;
            foreach (var x in e) t += x;
            return t;
        }

        public static bool IsBadTag(string t) => t == "Overpriced" || t == "Slow Service" || t == "Sticky Tables" || t == "Rough on a Saturday";

        // ---- Beer garden (task O1, brief 6.5) ----------------------------------------------------------
        // ---- Prestige builds (owner decision D7, option a): big late-game buys with nightly running costs.
        public const int KitchenCost = 25000, KitchenRep = 50, KitchenUpkeep = 150;
        public const float FoodSpend = 3.5f, FoodCostShare = 0.4f; // per customer; 40% of it is ingredients
        public const int RooftopCost = 45000, RooftopRep = 70, RooftopUpkeep = 200, RooftopCapacity = 50;
        public const int BreweryCost = 60000, BreweryRep = 80, BreweryUpkeep = 250, BreweryTrade = 650;

        /// The rooftop terrace opens in dry weather outside winter (no heaters up there).
        public static bool RooftopOpen(GameState s) => s.rooftop && s.weather != "Rain" && s.weather != "Storm" && s.Season != 1;
        public static float RooftopMult(GameState s) => !RooftopOpen(s) ? 1f : s.weather == "Sunny" ? 1.2f : 1.1f;
        public const int LateLicenceCost = 15000, LateLicenceRep = 55, LateLicenceUpkeep = 80;
        public const float LateLicenceMult = 1.12f; // Friday and Saturday footfall
        public const int FunctionRoomCost = 35000, FunctionRoomRep = 60, FunctionRoomUpkeep = 120, PrivateHire = 800; // Mondays and Tuesdays
        public const int RoomsCost = 80000, RoomsRep = 85, RoomsUpkeep = 300, RoomsIncome = 1100;
        public static float RoomsSeasonMult(GameState s) => s.Season == 3 ? 1.3f : s.Season == 1 ? 0.7f : 1f;

        public static int PrestigeUpkeep(GameState s) => (s.GetFlag("heritage_upkeep") > 0 ? 30 : 0) + (s.kitchen ? KitchenUpkeep : s.galley ? Food.GalleyUpkeep : 0) + (s.rooftop ? RooftopUpkeep : 0) + (s.brewery ? BreweryUpkeep : 0)
            + (s.lateLicence ? LateLicenceUpkeep : 0) + (s.functionRoom ? FunctionRoomUpkeep : 0) + (s.rooms ? RoomsUpkeep : 0);
        public static float LateLicenceFootfall(GameState s) => s.lateLicence && (s.DayOfWeek == 4 || s.DayOfWeek == 5) ? LateLicenceMult : 1f;

        public const int GardenCost = 6000, GardenHeaterCost = 1500, GardenRep = 25, GardenCapacity = 40, GardenUpkeep = 20;

        /// Open tonight? Rain and storms close it; winter needs heaters.
        public static bool GardenOpen(GameState s) => s.garden && s.weather != "Rain" && s.weather != "Storm" && (s.Season != 1 || s.gardenHeaters);

        /// Extra footfall from the garden tonight: summer evenings are what it's for.
        public static float GardenMult(GameState s)
        {
            if (!GardenOpen(s)) return 1f;
            switch (s.Season)
            {
                case 3: return s.weather == "Sunny" ? 1.35f : 1.22f;
                case 2: return s.weather == "Sunny" ? 1.15f : 1.08f;
                case 0: return 1.05f;
                default: return 1.03f; // a heated winter garden for the hardy
            }
        }

        // ---- Staffing guidance (task B1) -------------------------------------------------------------------
        /// About one bartender per 45 customers expected tonight (a bartender pours roughly 30 drinks an hour),
        /// capped by how many serving points the bar has. Under-staffing spirals: queues, walkouts, bad reviews.
        public static int RecommendedBartenders(GameState s, VibeReport v)
        {
            float expected = ExpectedTotal(s, v);
            int want = Math.Max(1, (int)Math.Ceiling(expected / 45f));
            return v != null && v.BarPoints > 0 ? Math.Min(want, v.BarPoints) : want;
        }

        /// Bartenders working tonight (the rota counts).
        public static int BartendersTonight(GameState s) => s.staff.FindAll(m => m.role == Roles.Bartender && !m.OffOn(s.DayOfWeek)).Count;

        // ---- Tonight's verdict (task L5) ---------------------------------------------------------------

        static readonly Note[] Complaints =
        {
            Note.WaitedLong, Note.GaveUpQueue, Note.Dirty, Note.OutOfStock, Note.Pricey, Note.NoSeat, Note.Crowded,
            Note.ToiletQueue, Note.NoToilet, Note.HatedVibe, Note.HatedMusic, Note.RowdyNearby, Note.GrumpyStaff, Note.BadDrink,
            Note.FoodSlow, Note.BadFood, Note.NoTableToEat,
        };

        /// What to do about each complaint, in the mentor's plain words.
        public static string FixFor(Note n)
        {
            switch (n)
            {
                case Note.WaitedLong:
                case Note.GaveUpQueue: return "Hire another bartender (the Staff tab shows how many tonight needs), add a second bar counter, or jump behind the bar yourself when it's busy.";
                case Note.Dirty: return "Floor staff keep tables and spills under control. A deep clean before opening gives you a fresh start.";
                case Note.OutOfStock: return "Use Restock all before opening: it now orders what actually sells.";
                case Note.Pricey: return "Bring prices closer to normal (red prices on the Drinks tab), or try a happy hour.";
                case Note.NoSeat: return "Add more seating: long tables seat six.";
                case Note.Crowded: return "You're packed out: knock through next door, or charge a little more on busy nights.";
                case Note.ToiletQueue:
                case Note.NoToilet: return "Add a toilet block. Nobody forgives a toilet queue.";
                case Note.HatedVibe: return "Check the Vibe tab: your look doesn't match the crowd you're getting.";
                case Note.HatedMusic: return "Try different music, or turn the volume down a notch.";
                case Note.RowdyNearby: return "Keep responsible service on, call last orders early on rough nights, and deal with rowdy customers quickly.";
                case Note.GrumpyStaff: return "Low morale: check wages on the Staff tab and don't overwork people.";
                case Note.BadDrink: return "Clean the beer lines (Drinks tab).";
                case Note.FoodSlow: return "The kitchen can't keep up: hire another chef, keep a floor person free to run plates, or cut the menu to quicker dishes.";
                case Note.BadFood: return "A better chef (skill matters most), easier dishes, and a cleaner kitchen. Plates left on the pass go cold too.";
                case Note.NoTableToEat: return "People need somewhere to sit and eat: add tables (dining tables or long tables).";
                default: return null;
            }
        }

        /// Fills rec.highlight, rec.problem and rec.fix from tonight's service.
        public static void Verdict(GameState s, NightRecord rec, int[] noteCounts, int arrivals)
        {
            // Biggest problem: the most common complaint, if enough people had it to matter.
            Note worst = Note.Count; int worstCount = 0;
            foreach (var n in Complaints) if (noteCounts[(int)n] > worstCount) { worst = n; worstCount = noteCounts[(int)n]; }
            if (worst != Note.Count && arrivals > 0 && worstCount >= Math.Max(3, arrivals * 0.12f))
            {
                rec.problem = ProblemText(worst, worstCount, arrivals);
                rec.fix = FixFor(worst);
            }
            // No real complaint but people were turned away: a full house is a pricing opportunity
            // (the "when you're full, raise prices" finding from the balance work, task Y2).
            else if (rec.turnedAway >= 10 && MenuPriceRatio(s) < 1.1f)
            {
                rec.problem = $"Full house: {rec.turnedAway} people were turned away at the door.";
                rec.fix = "When you're full every night, nudge prices up about 10% in the Drinks tab. The people who get in pay a bit more, and it's calmer.";
            }

            // Best thing: a record, a big event, or what people loved most.
            float bestTakings = 0; int mostCustomers = 0;
            foreach (var h in s.history) { bestTakings = Math.Max(bestTakings, h.takings); mostCustomers = Math.Max(mostCustomers, h.customers); }
            if (rec.eventOutcome == "Viral hit") rec.highlight = $"{rec.eventName} went viral.";
            else if (s.history.Count >= 3 && rec.takings > bestTakings) rec.highlight = $"Your best takings yet: £{rec.takings:#,0}.";
            else if (s.history.Count >= 3 && rec.customers > mostCustomers) rec.highlight = $"Your busiest night yet: {rec.customers} customers.";
            else if (rec.eventOutcome == "Hit") rec.highlight = $"{rec.eventName} was a hit.";
            else
            {
                Note best = Note.Count; int bestCount = 0;
                foreach (var n in new[] { Note.LovedVibe, Note.LovedDrink, Note.LovedFood, Note.FriendlyStaff, Note.LovedMusic, Note.ComfySeat, Note.Bargain, Note.Dog, Note.Games })
                    if (noteCounts[(int)n] > bestCount) { best = n; bestCount = noteCounts[(int)n]; }
                if (best != Note.Count && arrivals > 0 && bestCount >= Math.Max(3, arrivals * 0.1f)) rec.highlight = PraiseText(best, bestCount, arrivals);
            }
        }

        /// How strongly cheap prices are building a name (owner decision D1, option c): 0 at normal prices,
        /// rising to 1 at 20% below. Scales word of mouth and a small nightly reputation gain.
        public static float ValueBoost(GameState s) => Math.Max(0f, Math.Min(1f, (1f - MenuPriceRatio(s)) / 0.2f));

        /// Reputation is harder to build at the top (owner decision D7, option d): the nightly pull towards
        /// the rating's target is full speed below 70 and slows to a quarter by 100.
        public static float FameDamping(float reputation) => reputation <= 70f ? 1f : Math.Max(0.25f, 1f - (reputation - 70f) / 40f);

        /// Average price of what's on the menu, relative to the usual price (1 = normal).
        public static float MenuPriceRatio(GameState s)
        {
            float sum = 0; int n = 0;
            foreach (var m in s.menu)
            {
                if (!m.onMenu) continue;
                var d = Content.Drink(m.id);
                if (d == null || d.DefaultPrice <= 0) continue;
                sum += m.price / d.DefaultPrice; n++;
            }
            return n == 0 ? 1f : sum / n;
        }

        static string Pct(int count, int total) => $"{Math.Round(100f * count / Math.Max(1, total))}%";

        static string ProblemText(Note n, int count, int total)
        {
            switch (n)
            {
                case Note.WaitedLong: return $"Slow service: {Pct(count, total)} waited too long at the bar.";
                case Note.GaveUpQueue: return $"{count} people gave up queuing for a drink.";
                case Note.Dirty: return $"{Pct(count, total)} thought the place was dirty.";
                case Note.OutOfStock: return $"{count} couldn't get the drink they wanted.";
                case Note.Pricey: return $"{Pct(count, total)} thought it was overpriced.";
                case Note.NoSeat: return $"{Pct(count, total)} couldn't find a seat.";
                case Note.Crowded: return $"{Pct(count, total)} found it too crowded.";
                case Note.ToiletQueue: return $"{count} complained about the toilet queue.";
                case Note.NoToilet: return $"{count} were horrified there were no toilets.";
                case Note.HatedVibe: return $"{Pct(count, total)} felt it wasn't their kind of place.";
                case Note.HatedMusic: return $"{Pct(count, total)} hated the music.";
                case Note.RowdyNearby: return $"{count} were bothered by rowdy customers.";
                case Note.GrumpyStaff: return $"{count} found the staff grumpy.";
                case Note.BadDrink: return $"{Pct(count, total)} said a drink tasted off.";
                case Note.FoodSlow: return $"{count} waited too long for their food.";
                case Note.BadFood: return $"{count} didn't enjoy their food.";
                case Note.NoTableToEat: return $"{count} had nowhere to sit and eat.";
                default: return null;
            }
        }

        static string PraiseText(Note n, int count, int total)
        {
            switch (n)
            {
                case Note.LovedVibe: return $"{Pct(count, total)} loved the vibe.";
                case Note.LovedDrink: return $"{Pct(count, total)} loved their drinks.";
                case Note.LovedFood: return $"{count} loved the food.";
                case Note.FriendlyStaff: return $"{Pct(count, total)} said the staff were lovely.";
                case Note.LovedMusic: return $"{Pct(count, total)} liked the music.";
                case Note.ComfySeat: return $"{Pct(count, total)} loved the comfy seating.";
                case Note.Bargain: return $"{Pct(count, total)} thought it was great value.";
                case Note.Dog: return $"{count} people fell for Biscuit the dog.";
                case Note.Games: return $"{count} people had fun with the games.";
                default: return null;
            }
        }

        // ---- Weekly statement (task T6) ----------------------------------------------------------------

        public sealed class WeekStatement
        {
            public int Nights;
            public float Takings, Drinks, Wages, Utilities, Rent, Loan, Other, Profit, Builds, Side;
            public float PrevProfit; public bool HasPrev;
            public int BestNightDay = -1; public float BestNightTakings;
            public int Customers;
        }

        /// The week ending with the most recent night in history (up to 7 nights), plus last week's profit for comparison.
        public static WeekStatement LastWeek(GameState s)
        {
            var w = new WeekStatement();
            int end = s.history.Count - 1;
            for (int i = end; i >= 0 && i > end - 7; i--)
            {
                var h = s.history[i];
                w.Nights++;
                w.Takings += h.takings; w.Drinks += h.cogs; w.Wages += h.wages; w.Utilities += h.utilities; w.Builds += h.buildUpkeep; w.Side += h.sideIncome;
                w.Rent += h.rent; w.Loan += h.loan; w.Other += h.other; w.Profit += h.profit;
                w.Customers += h.customers;
                if (h.takings > w.BestNightTakings) { w.BestNightTakings = h.takings; w.BestNightDay = h.day; }
            }
            for (int i = end - 7; i >= 0 && i > end - 14; i--) { w.PrevProfit += s.history[i].profit; w.HasPrev = true; }
            return w;
        }

        // ---- Staff -------------------------------------------------------------------------------------

        static readonly uint[] Shirts = { 0x264653, 0x2a9d8f, 0xe76f51, 0x6d597a, 0x355070, 0xb56576, 0x1d3557, 0x588157 };
        static readonly uint[] Skins = { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac, 0x5c3a21 };
        static readonly uint[] Hairs = { 0x2b1b10, 0x4a3020, 0xd9b26f, 0x8b4513, 0x111111, 0xa0522d, 0xc0392b };

        public static StaffMember MakeApplicant(GameState s, Rng r, int role, int quality)
        {
            int Attr() => Math.Max(1, Math.Min(20, (int)Math.Round(quality + r.Gaussian() * 3.5f)));
            var m = new StaffMember
            {
                uid = s.nextUid++, name = Content.RandomName(r), role = role,
                speed = Attr(), charm = Attr(), skill = Attr(), stamina = Attr(),
                morale = r.Range(60f, 80f), level = 1,
                shirt = r.Pick(Shirts), skin = r.Pick(Skins), hair = r.Pick(Hairs),
            };
            int traits = r.Chance(0.35) ? 2 : 1;
            while (m.traits.Count < traits)
            {
                var t = Content.Traits[r.Range(0, Content.Traits.Count)].Id;
                if ((t == "cocktail_nerd" || t == "wine_buff") && role != 0) continue;
                if (!m.traits.Contains(t)) m.traits.Add(t);
            }
            m.wage = FairWage(m);
            if (m.HasTrait("always_late") || m.HasTrait("butterfingers")) m.wage -= 8;
            if (m.HasTrait("calm") || m.HasTrait("cocktail_nerd")) m.wage += 6;
            if (m.HasTrait("night_owl") || m.HasTrait("workhorse") || m.HasTrait("wine_buff")) m.wage += 5;
            return m;
        }

        public static int FairWage(StaffMember m)
        {
            float avg = (m.speed + m.charm + m.skill + m.stamina) / 4f;
            return (int)(55 + avg * 5f);
        }

        public static void RefreshApplicants(GameState s, Rng r)
        {
            s.applicants.Clear();
            int baseQ = 7 + (int)(s.reputation / 12f);
            // Two bartenders, then bar or floor, then floor or (once you're known) door security.
            for (int i = 0; i < 4; i++)
            {
                int role = i < 2 ? Roles.Bartender : i == 2 ? (r.Chance(0.5) ? Roles.Bartender : Roles.Floor) : (r.Chance(0.5) ? Roles.Floor : (s.reputation >= 15 ? (s.Week % 2 == 0 ? Roles.Door : Roles.Cleaner) : Roles.Floor));
                if (i == 3 && Food.Tier(s) > 0 && (r.Chance(0.5) || !s.staff.Exists(m => m.role == Roles.Chef))) role = Roles.Chef; // a cook, once there's a kitchen (F2)
                var ap = MakeApplicant(s, r, role, baseQ + r.Range(-2, 4));
                { float wm = Catalog.Role(role).WageMult; if (wm != 1f) ap.wage = (int)Math.Round(ap.wage * wm); }                                              // chefs cost more
                s.applicants.Add(ap);
            }
        }

        // ---- Acts ----------------------------------------------------------------------------------------

        static readonly string[] BandFirst = { "The", "The", "Velvet", "Electric", "Paper", "Midnight", "Copper", "Brass" };
        static readonly string[] BandSecond = { "Lanterns", "Foxes", "Harbour Lights", "Satellites", "Owls", "Rivals", "Tide", "Accordions", "Static" };
        static readonly string[] BandGenres = { "indie", "folk", "blues", "jazz trio", "covers band", "soul", "ska", "rock" };

        /// Acts for Live Music, Karaoke and Big Match Screening (task K6).
        public static void AddNewEventActs(GameState s, Rng r)
        {
            for (int i = 0; i < 3; i++)
            {
                int q = r.Range(35, 85);
                int follow = Math.Max(0, q - 35 + r.Range(-10, 20));
                s.agency.Add(new Act
                {
                    uid = s.nextUid++, kind = EventKinds.LiveMusic, name = r.Pick(BandFirst) + " " + r.Pick(BandSecond), style = r.Pick(BandGenres),
                    fee = (int)(80 + q * q * 0.035f + follow * 2f) / 10 * 10, quality = q, reliability = r.Range(60, 98), following = follow,
                    volatility = r.Range(0.15f, 0.4f),
                });
            }
            s.agency.Add(new Act { uid = s.nextUid++, kind = EventKinds.Karaoke, name = "Karaoke machine (you host)", style = "DIY", fee = 25, quality = 45, reliability = 100, following = 0, volatility = 0.45f });
            s.agency.Add(new Act { uid = s.nextUid++, kind = EventKinds.Karaoke, name = "Diva Dave's Karaoke", style = "big personality", fee = 120, quality = 70, reliability = 92, following = 20, volatility = 0.25f });
            s.agency.Add(new Act { uid = s.nextUid++, kind = EventKinds.Match, name = "Basic sports channel", style = "the main games", fee = 60, quality = 50, reliability = 100, following = 10, volatility = 0.3f });
            s.agency.Add(new Act { uid = s.nextUid++, kind = EventKinds.Match, name = "Premium sports package", style = "every game, every angle", fee = 160, quality = 68, reliability = 100, following = 30, volatility = 0.25f });
        }

        public static void AddOpenMicActs(GameState s, Rng r)
        {
            s.agency.Add(new Act { uid = s.nextUid++, kind = 2, name = "Open Mic (you host)", style = "anything goes", fee = 30, quality = r.Range(30, 70), reliability = 100, following = 5, volatility = 0.6f });
            s.agency.Add(new Act { uid = s.nextUid++, kind = 2, name = "Poetry & Pints collective", style = "spoken word", fee = 80, quality = r.Range(45, 80), reliability = 90, following = 25, volatility = 0.4f });
        }

        public static void RefreshAgency(GameState s, Rng r)
        {
            s.agency.Clear();
            s.agency.Add(new Act { uid = s.nextUid++, kind = 0, name = "You (DIY quiz)", style = "home-made", fee = 0, quality = 42, reliability = 100, following = 0, volatility = 0.3f });
            s.agency.Add(new Act { uid = s.nextUid++, kind = 0, name = "Quizmaster Quentin", style = "classic", fee = 90, quality = 70, reliability = 95, following = 15, volatility = 0.15f });
            s.agency.Add(new Act { uid = s.nextUid++, kind = 0, name = "The QuizBot 3000", style = "machine", fee = 45, quality = 56, reliability = 80, following = 5, volatility = 0.45f });
            AddOpenMicActs(s, r);
            AddNewEventActs(s, new Rng(s.seed + (ulong)s.day * 7UL + 555UL)); // own stream, so older draws are unchanged
            int n = 5;
            for (int i = 0; i < n; i++)
            {
                bool star = i == n - 1 && s.reputation >= 35;
                int q = star ? r.Range(75, 92) : r.Range(28, 78);
                int follow = star ? r.Range(55, 90) : Math.Max(0, q - 30 + r.Range(-10, 15));
                int fee = (int)(40 + q * q * 0.04f + follow * 2.5f) / 10 * 10;
                s.agency.Add(new Act
                {
                    uid = s.nextUid++, kind = 1, name = Content.RandomName(r), style = r.Pick(Content.ComedyStyles),
                    fee = fee, quality = q, reliability = r.Range(62, 99), following = follow,
                    volatility = q < 50 ? r.Range(0.3f, 0.55f) : r.Range(0.1f, 0.35f),
                });
            }
        }
    }

    public static class Reviews
    {
        static readonly Dictionary<Note, string[]> Good = new Dictionary<Note, string[]>
        {
            { Note.LovedDrink, new[] { "The {drink} was spot on.", "Best {drink} I've had in ages.", "They really know their drinks." } },
            { Note.LovedFood, new[] { "The food is seriously good.", "Come for the drinks, stay for the food.", "Best pub food round here, easily.", "Clean plates all round." } },
            { Note.Bargain, new[] { "Prices are a steal.", "Great value for money." } },
            { Note.ComfySeat, new[] { "Comfiest seats in the city.", "Sank into a lovely seat for the night." } },
            { Note.LovedVibe, new[] { "Love the atmosphere.", "Just the right vibe.", "Feels like my kind of place." } },
            { Note.LovedEvent, new[] { "The {event} was brilliant!", "Came for the {event}, will be back for the next one." } },
            { Note.FriendlyStaff, new[] { "Staff were lovely.", "Bartender was a legend." } },
            { Note.Dog, new[] { "There's a DOG. Five stars for the dog alone.", "Biscuit the bar dog is the real star." } },
            { Note.Games, new[] { "Great games to keep us busy.", "Lost a fortune on the pool table, worth it." } },
            { Note.Screens, new[] { "Perfect spot to watch the match.", "Big screens, great atmosphere for the game." } },
            { Note.LovedMusic, new[] { "Music was bang on.", "Great playlist." } },
            { Note.HappyHour, new[] { "Happy hour deals are top notch." } },
            { Note.Regular, new[] { "My local. Never lets me down.", "Been coming here for weeks and it just gets better." } },
            { Note.Refused, new[] { "Staff look after you here, which I respect." } },
        };

        static readonly Dictionary<Note, string[]> Bad = new Dictionary<Note, string[]>
        {
            { Note.WaitedLong, new[] { "Waited forever at the bar.", "Service was painfully slow.", "Lovely place but waited ages for a drink." } },
            { Note.GaveUpQueue, new[] { "Gave up queuing and left.", "Never actually got served." } },
            { Note.BadDrink, new[] { "The {drink} tasted off.", "Clean your lines, please." } },
            { Note.BadFood, new[] { "The food was a let-down.", "Stick to the drinks: the food's not great.", "My dinner came out sad and beige." } },
            { Note.FoodSlow, new[] { "Waited forever for our food.", "The kitchen can't keep up.", "Ordered food at eight, ate at nine." } },
            { Note.NoTableToEat, new[] { "Had to eat standing up.", "Nowhere to sit and eat." } },
            { Note.OutOfStock, new[] { "They'd run out of half the menu.", "No {drink}? Really?" } },
            { Note.Pricey, new[] { "Overpriced for what it is.", "Daylight robbery at the bar.", "Bit of a rip-off." } },
            { Note.Dirty, new[] { "Sticky tables and empties everywhere.", "Could do with a good clean." } },
            { Note.NoSeat, new[] { "Nowhere to sit.", "Stood all night, my feet hurt." } },
            { Note.HatedVibe, new[] { "Not my kind of place.", "Weird atmosphere." } },
            { Note.EventBombed, new[] { "The {event} was painful.", "Worst {event} I've ever sat through." } },
            { Note.ToiletQueue, new[] { "Toilet queue was a nightmare.", "Need more toilets!" } },
            { Note.NoToilet, new[] { "No toilets. NO TOILETS.", "How can a bar not have toilets?" } },
            { Note.GrumpyStaff, new[] { "Bartender had a face like thunder.", "Staff were rude." } },
            { Note.RowdyNearby, new[] { "Some idiot ruined the night for everyone.", "Got a bit rough." } },
            { Note.Slipped, new[] { "Someone went flying on a spill. Hilarious but dangerous." } },
            { Note.HatedMusic, new[] { "The music was dreadful.", "Who picks these tunes?" } },
            { Note.Crowded, new[] { "Absolutely rammed.", "Couldn't move for people." } },
            { Note.ShownDoor, new[] { "Got thrown out for having fun. Rubbish." } },
        };

        public static Review Write(Customer c, int stars, Rng r, GameState s, Service svc)
        {
            var parts = new List<string>();
            var goods = new List<Note>(); var bads = new List<Note>();
            foreach (var kv in Good) if (c.Has(kv.Key)) goods.Add(kv.Key);
            foreach (var kv in Bad) if (c.Has(kv.Key)) bads.Add(kv.Key);
            string evName = svc.Event == null ? "event" : EventKinds.Short[svc.Event.kind];
            string drink = c.drink?.Name ?? (c.regular != null ? Content.Drink(c.regular.favDrink)?.Name : null) ?? "pint";
            string Fill(string t) => t.Replace("{drink}", drink).Replace("{event}", evName);

            if (stars >= 4)
            {
                if (goods.Count > 0) parts.Add(Fill(r.Pick(Good[r.Pick(goods)])));
                if (goods.Count > 1 && r.Chance(0.5)) parts.Add(Fill(r.Pick(Good[r.Pick(goods)])));
                if (bads.Count > 0 && r.Chance(0.6)) parts.Add("Only gripe: " + Lower(Fill(r.Pick(Bad[r.Pick(bads)]))));
                if (parts.Count == 0) parts.Add(r.Pick(new[] { "Great night out.", "Lovely spot.", "Would recommend." }));
            }
            else if (stars <= 2)
            {
                if (bads.Count > 0) parts.Add(Fill(r.Pick(Bad[r.Pick(bads)])));
                if (bads.Count > 1 && r.Chance(0.6)) parts.Add(Fill(r.Pick(Bad[r.Pick(bads)])));
                var complaint = VibeCalc.Complaint(svc.V.Axes, c.def);
                if (complaint != null && r.Chance(0.5)) parts.Add(complaint + ".");
                if (parts.Count == 0) parts.Add(r.Pick(new[] { "Meh.", "Won't be rushing back.", "Disappointing." }));
            }
            else
            {
                if (goods.Count > 0) parts.Add(Fill(r.Pick(Good[r.Pick(goods)])));
                if (bads.Count > 0) parts.Add("But " + Lower(Fill(r.Pick(Bad[r.Pick(bads)]))));
                if (parts.Count == 0) parts.Add(r.Pick(new[] { "Decent enough.", "Fine for a quick one.", "Nothing special, nothing wrong." }));
            }
            // de-duplicate
            var seen = new HashSet<string>(); var final = new List<string>();
            foreach (var p in parts) if (seen.Add(p)) final.Add(p);

            var name = c.name.Split(' ');
            return new Review
            {
                day = s.day, stars = stars,
                author = c.regular != null ? c.regular.name : $"{name[0]} {name[name.Length - 1][0]}.",
                segment = c.def.Name, text = string.Join(" ", final),
            };
        }

        static string Lower(string s) => s.Length > 0 ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;
    }
}
