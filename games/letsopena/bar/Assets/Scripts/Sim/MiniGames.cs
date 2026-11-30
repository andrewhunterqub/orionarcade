using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// One person at the door, ID in hand (E12).
    public sealed class IdCase
    {
        public string name, looks, card;
        public DateTime born, expires;
        public bool fake;
        public bool ShouldRefuse(DateTime today) => fake || expires < today || born.AddYears(18) > today;
        public int Age(DateTime today) { int a = today.Year - born.Year; if (born.AddYears(a) > today) a--; return a; }
    }

    /// Hands-on mini-games (Phase 7, E12): the perfect pint, shaking a cocktail, and checking IDs on the door.
    /// The skill parts live in the UI; the scoring and consequences live here, so they are deterministic and tested.
    public sealed partial class Service
    {
        public int PerfectPints, GreatCocktails;
        public int DoorChecks, DoorCorrect, DoorMistakes;
        public float DoorCalm;           // fewer troublemakers once you've been seen checking IDs (0 to 0.3)
        int _underageIn;
        public const int DoorShiftsPerNight = 3;
        public int DoorShifts;

        /// Tonight's date on the ID-check calendar: the career starts on Monday 7 September 2026 (autumn, like the game).
        public DateTime Today => new DateTime(2026, 9, 7).AddDays(S.day);

        // ---- The perfect pint: the glass fills while you hold; let go with the head just right ----
        public const float PintSweetLow = 0.88f, PintSweetHigh = 0.97f;
        /// fill: 0 to 1.05 (over 1 is overflowing). Returns quality -1 to 1.
        public static float PintQuality(float fill)
        {
            if (fill > 1f) return -1f;                                         // all over the bar
            if (fill >= PintSweetLow && fill <= PintSweetHigh) return 1f;      // perfect
            if (fill > PintSweetHigh) return 0.4f;                              // a bit full, fine
            return Math.Max(-0.6f, (fill - PintSweetLow) * 4f);               // short measure
        }
        public static string PintVerdict(float q) => q >= 0.99f ? "Perfect pint!" : q >= 0.3f ? "Bit full, but fine." : q > -0.9f ? "Short measure. They noticed." : "Overflowed everywhere!";

        // ---- Cocktail shaking: four shakes on the beat ----
        public const float ShakeBeat = 0.5f; // seconds between beats
        /// offsets: how far each shake was from its beat, in seconds. Returns quality -1 to 1.
        public static float ShakeQuality(IList<float> offsets)
        {
            if (offsets == null || offsets.Count == 0) return -1f;
            float err = 0; foreach (var o in offsets) err += Math.Min(ShakeBeat / 2f, Math.Abs(o));
            err /= offsets.Count;                    // 0 (perfect) to 0.25
            float q = 1f - err / 0.12f * 1.4f;       // within ~0.05s average is excellent
            if (offsets.Count < 4) q -= (4 - offsets.Count) * 0.4f;
            return Math.Max(-1f, Math.Min(1f, q));
        }
        public static string ShakeVerdict(float q) => q >= 0.75f ? "Shaken to perfection!" : q >= 0.2f ? "Decent shake." : "A bit of a mess.";

        // ---- ID checks on the door ----
        static readonly string[] IdFirst = { "Jamie", "Priya", "Connor", "Aoife", "Marcus", "Zara", "Ollie", "Niamh", "Kwame", "Sophie", "Dev", "Ellie", "Callum", "Mei", "Ruairi", "Hannah" };
        static readonly string[] IdLast = { "Byrne", "Shah", "McCann", "Okafor", "Doyle", "Chen", "Walsh", "Patel", "Kelly", "Novak", "Quinn", "Adeyemi" };

        public string StartDoorShift()
        {
            if (Finished || T >= LastOrdersAt) return "The doors are closing";
            if (DoorShifts >= DoorShiftsPerNight) return "You've done enough door shifts tonight";
            DoorShifts++;
            return null;
        }

        /// The next person in line. Deterministic for a given night and index.
        public IdCase NextIdCase(int index)
        {
            var r = new Rng(S.seed * 31UL + (ulong)S.day * 977UL + (ulong)index * 7919UL + 5UL);
            var today = Today;
            var c = new IdCase { name = IdFirst[r.Range(0, IdFirst.Length)] + " " + IdLast[r.Range(0, IdLast.Length)] };
            double roll = r.Next();
            int ageDays;
            if (roll < 0.2) ageDays = 17 * 365 + r.Range(30, 360);            // underage, sometimes only just
            else if (roll < 0.35) ageDays = 18 * 365 + r.Range(0, 40);        // only just eighteen: let them in
            else ageDays = r.Range(19, 60) * 365 + r.Range(0, 365);
            c.born = today.AddDays(-ageDays);
            c.expires = today.AddDays(r.Range(60, 3000));
            double odd = r.Next();
            if (odd < 0.1) c.expires = today.AddDays(-r.Range(5, 400));        // expired
            else if (odd < 0.16) c.fake = true;
            c.card = c.fake ? (r.Chance(0.5) ? "A laminated card that says \"OFFICIAL ID\" in Comic Sans" : "A driving licence with the photo stuck on with tape") : r.Chance(0.5) ? "Driving licence" : "Passport card";
            int age = c.Age(today);
            c.looks = age < 18 ? (r.Chance(0.5) ? "Looks young. Very nervous." : "Trying very hard to look relaxed.") : age < 21 ? "Looks about twenty." : age < 35 ? "Looks late twenties." : "Has definitely done this before.";
            return c;
        }

        /// The player's call. Returns the line to show (right or wrong).
        public string JudgeId(IdCase c, bool letIn)
        {
            DoorChecks++;
            bool refuse = c.ShouldRefuse(Today);
            int age = c.Age(Today);
            if (letIn == !refuse)
            {
                DoorCorrect++;
                DoorCalm = Math.Min(0.3f, DoorCalm + 0.03f);
                return refuse ? (c.fake ? "Nice try. Fake ID spotted." : c.expires < Today ? "Expired card. Rules are rules." : $"Good catch: they're {age}.") : "Welcome in!";
            }
            DoorMistakes++;
            if (letIn) { _underageIn++; return c.fake ? "That ID was fake..." : c.expires < Today ? "That card had expired..." : $"Oops: they're only {age}."; }
            S.awareness[(int)Seg.Students] = Math.Max(0.05f, S.awareness[(int)Seg.Students] - 0.002f);
            return $"They were {age}, with a valid card. Awkward.";
        }

        /// End of night: letting underage drinkers in can come back to bite you.
        void DoorConsequences()
        {
            FoodWrap();
            if (Covers + SnacksSold > 0)
                Moments.Add(Covers > 0
                    ? $"The kitchen sent out {Covers} plate{(Covers == 1 ? "" : "s")} (average {AvgFoodQuality:0}/100)" + (SnacksSold > 0 ? $" and you sold {SnacksSold} bar snack{(SnacksSold == 1 ? "" : "s")}" : "") + $": £{FoodTakings:#,0} of food." + (PlatesCold > 0 ? $" {PlatesCold} went cold on the pass." : "") + (FoodWalkouts > 0 ? $" {FoodWalkouts} left before their food came." : "")
                    : $"You sold {SnacksSold} bar snack{(SnacksSold == 1 ? "" : "s")}: £{FoodTakings:#,0}.");
            if (PerfectPints + GreatCocktails > 0)
                Moments.Add(PerfectPints > 0 && GreatCocktails > 0 ? $"You pulled {PerfectPints} perfect pint{(PerfectPints == 1 ? "" : "s")} and shook {GreatCocktails} great cocktail{(GreatCocktails == 1 ? "" : "s")}."
                    : PerfectPints > 0 ? $"You pulled {PerfectPints} perfect pint{(PerfectPints == 1 ? "" : "s")} yourself." : $"You shook {GreatCocktails} great cocktail{(GreatCocktails == 1 ? "" : "s")} yourself.");
            if (DoorChecks == 0) return;
            if (_underageIn > 0 && R.Chance(Math.Min(0.8, 0.3 * _underageIn)))
            {
                float fine = 150 * _underageIn;
                S.cash -= fine; CrisisSpend += fine; CrisisRep -= 2;
                Moments.Add($"Trading Standards caught an underage drinker you let in. £{fine:0} fine.");
            }
            else Moments.Add($"You checked {DoorChecks} IDs on the door and got {DoorCorrect} right.");
        }
    }
}
