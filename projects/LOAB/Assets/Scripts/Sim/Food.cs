using System;
using System.Collections.Generic;

namespace Loab.Sim
{
    public enum Course { Snack, Small, Main, Roast, Dessert }

    /// A dish on the food menu (Phase 8, F1).
    public sealed class DishDef
    {
        public string Id, Name, Blurb;
        public Course Course;
        public float Cost, Price;       // ingredient cost per portion; the suggested menu price
        public float CookMinutes;       // at a chef with speed 10; 0 = served straight from the bar
        public int Difficulty;          // 1..9: how much the chef's skill matters
        public int Tier;                // 0 bar snack, 1 galley kitchen, 2 full kitchen
        public float[] Love;            // per crowd, how keen they are (order of Content.Segments)
        public string[] Themes;
        public int Season = -1;         // -1 all year, else the season it's best in
        public bool Veg;
        public bool Hot => CookMinutes > 0;
    }

    /// One dish as the bar runs it.
    [Serializable]
    public class FoodEntry
    {
        public string id;
        public bool onMenu;
        public float price;
        public int soldTonight, missedTonight;
        public float demandAvg;
    }

    public static class Food
    {
        // ---- Kitchens (F2) ----
        public const int GalleyCost = 4000, GalleyRep = 20, GalleyUpkeep = 40;
        /// 0 no kitchen (bar snacks only), 1 galley kitchen, 2 full kitchen (the prestige build).
        public static int Tier(GameState s) => s.kitchen ? 2 : s.galley ? 1 : 0;
        public static string TierName(int t) => t == 2 ? "Full kitchen" : t == 1 ? "Galley kitchen" : "No kitchen";
        /// Dishes cooking at once: one per chef, up to the kitchen's stations.
        public static int Stations(GameState s) => Tier(s) == 2 ? 3 : Tier(s) == 1 ? 1 : 0;
        public const int MaxSnacks = 4;
        /// Hot dishes on the menu at once.
        public static int MaxHot(GameState s) => Tier(s) == 2 ? 14 : Tier(s) == 1 ? 6 : 0;

        // ---- Prep and produce (F4) ----
        public static readonly string[] ProduceNames = { "Basic", "Local", "Premium" };
        public static readonly float[] ProduceCost = { 0.85f, 1f, 1.3f };
        public static readonly float[] ProduceQuality = { -7f, 0f, 7f };
        public static readonly string[] ProduceBlurb = { "Cash and carry: cheaper, and it shows.", "A local butcher and grocer: the sensible choice.", "Heritage veg and dry-aged beef: costs more, tastes it." };
        /// Suggested hot portions to prep tonight, from recent demand (busier at weekends).
        public static int SuggestedCovers(GameState s)
        {
            float b = s.coversAvg > 0 ? s.coversAvg : 12;
            if (s.DayOfWeek >= 4) b *= 1.3f;
            if (s.DayOfWeek == 6 && Tier(s) == 2) b *= 1.2f; // roast day
            return Math.Max(6, (int)Math.Ceiling(b * 1.15f + 4));
        }
        public static int CoversTonight(GameState s) => s.prepCovers < 0 ? SuggestedCovers(s) : s.prepCovers;
        /// What a prepped-but-unsold portion costs you (about half can't be saved for tomorrow).
        public static float WastePerPortion(GameState s) => 2.0f * ProduceCost[Math.Max(0, Math.Min(2, s.produce))] * Economy.CostMult(s);

        // ---- Specials and occasions (F6) ----
        public const int SupperTicket = 38, SupperPromo = 150, SupperMaxGuests = 16;
        public static bool ChefOn(GameState s) => s.staff.Exists(m => m.role == Roles.Chef && !m.OffOn(s.DayOfWeek));
        public static bool ServesHot(GameState s) => Tier(s) > 0 && ChefOn(s) && OnMenuHot(s) > 0;
        public static bool RoastOn(GameState s) => Tier(s) == 2 && s.food.Exists(f => f.onMenu && Dish(f.id)?.Course == Course.Roast);
        /// Good food brings people in: diners pick a pub that cooks, a Sunday roast fills it, and a name for food travels.
        public static float DrawMult(GameState s, int seg)
        {
            if (!ServesHot(s)) return 1f;
            var sg = (Seg)seg;
            bool eaters = sg == Seg.Couples || sg == Seg.Tourists || sg == Seg.AfterWork || sg == Seg.YoungPros || sg == Seg.Locals;
            float m = eaters ? 1.04f : 1f;
            if (s.DayOfWeek == 6 && RoastOn(s) && (sg == Seg.Locals || sg == Seg.Couples || sg == Seg.Tourists)) m *= 1.2f;
            if (s.tags.Contains("Great Food") && (sg == Seg.Couples || sg == Seg.Tourists || sg == Seg.YoungPros)) m *= 1.12f;
            return m;
        }
        /// How many book a supper club: a name for food and the right crowd fill the table.
        public static int SupperGuests(GameState s)
        {
            float n = 5 + s.reputation / 9f + (s.tags.Contains("Great Food") ? 4 : 0) + (s.awareness[(int)Seg.Couples] + s.awareness[(int)Seg.Creatives]) * 6;
            return Math.Max(4, Math.Min(SupperMaxGuests, (int)Math.Round(n)));
        }

        /// How likely each crowd is to eat at all, at the peak of the evening (order of Content.Segments).
        public static readonly float[] Appetite = { 0.28f, 0.5f, 0.42f, 0.45f, 0.38f, 0.55f, 0.62f, 0.7f };

        static float[] L(float st = 0.3f, float yp = 0.3f, float lo = 0.3f, float sp = 0.3f, float cr = 0.3f, float aw = 0.3f, float to = 0.3f, float co = 0.3f) => new[] { st, yp, lo, sp, cr, aw, to, co };

        public static readonly List<DishDef> Dishes = new List<DishDef>
        {
            // Bar snacks: no kitchen needed, handed over with the drink.
            new DishDef { Id = "crisps", Name = "Crisps", Course = Course.Snack, Cost = 0.65f, Price = 1.6f, Tier = 0, Difficulty = 1, Love = L(0.8f, 0.3f, 0.7f, 0.8f, 0.4f, 0.5f, 0.4f, 0.3f), Themes = new[] { "pub", "dive", "sports" }, Veg = true, Blurb = "Salt and vinegar, obviously" },
            new DishDef { Id = "nuts", Name = "Salted nuts", Course = Course.Snack, Cost = 0.8f, Price = 2.2f, Tier = 0, Difficulty = 1, Love = L(0.4f, 0.4f, 0.7f, 0.7f, 0.3f, 0.6f, 0.4f, 0.4f), Themes = new[] { "pub", "sports" }, Veg = true, Blurb = "A bowl for the table" },
            new DishDef { Id = "scratchings", Name = "Pork scratchings", Course = Course.Snack, Cost = 0.85f, Price = 2.4f, Tier = 0, Difficulty = 1, Love = L(0.3f, 0.2f, 0.9f, 0.8f, 0.2f, 0.4f, 0.5f, 0.2f), Themes = new[] { "pub" }, Blurb = "Not for the faint-hearted" },
            new DishDef { Id = "olives", Name = "Olives and bread", Course = Course.Snack, Cost = 1.7f, Price = 4.8f, Tier = 0, Difficulty = 1, Love = L(0.2f, 0.8f, 0.2f, 0.1f, 0.7f, 0.6f, 0.6f, 0.9f), Themes = new[] { "lounge" }, Veg = true, Blurb = "Nocellara and sourdough" },
            new DishDef { Id = "scotch_egg", Name = "Scotch egg", Course = Course.Snack, Cost = 1.7f, Price = 4.6f, Tier = 0, Difficulty = 1, Love = L(0.3f, 0.5f, 0.8f, 0.6f, 0.4f, 0.6f, 0.7f, 0.4f), Themes = new[] { "pub", "craft" }, Blurb = "Runny yolk, made locally" },
            new DishDef { Id = "sausage_roll", Name = "Sausage roll", Course = Course.Snack, Cost = 1.4f, Price = 3.9f, Tier = 0, Difficulty = 1, Love = L(0.7f, 0.3f, 0.7f, 0.8f, 0.3f, 0.5f, 0.6f, 0.2f), Themes = new[] { "pub", "sports", "dive" }, Blurb = "Flaky, warm, gone in four bites" },

            // Small plates: the galley kitchen.
            new DishDef { Id = "loaded_fries", Name = "Loaded fries", Course = Course.Small, Cost = 1.7f, Price = 6.5f, CookMinutes = 7, Tier = 1, Difficulty = 2, Love = L(0.9f, 0.4f, 0.4f, 0.8f, 0.5f, 0.4f, 0.4f, 0.3f), Themes = new[] { "dive", "sports", "arcade" }, Blurb = "Cheese, jalapeños, regret" },
            new DishDef { Id = "wings", Name = "Chicken wings", Course = Course.Small, Cost = 2.3f, Price = 7.5f, CookMinutes = 10, Tier = 1, Difficulty = 3, Love = L(0.7f, 0.4f, 0.5f, 1.0f, 0.3f, 0.5f, 0.4f, 0.2f), Themes = new[] { "sports", "dive" }, Blurb = "Buffalo or sticky soy" },
            new DishDef { Id = "halloumi", Name = "Halloumi fries", Course = Course.Small, Cost = 2.0f, Price = 7.0f, CookMinutes = 6, Tier = 1, Difficulty = 2, Love = L(0.6f, 0.8f, 0.3f, 0.3f, 0.8f, 0.5f, 0.5f, 0.6f), Themes = new[] { "craft", "lounge" }, Veg = true, Blurb = "With pomegranate and yoghurt" },
            new DishDef { Id = "nachos", Name = "Nachos to share", Course = Course.Small, Cost = 2.5f, Price = 8.5f, CookMinutes = 8, Tier = 1, Difficulty = 2, Love = L(1.0f, 0.4f, 0.3f, 0.9f, 0.5f, 0.5f, 0.4f, 0.4f), Themes = new[] { "sports", "arcade", "dive" }, Veg = true, Blurb = "A mountain of them" },
            new DishDef { Id = "calamari", Name = "Salt and pepper squid", Course = Course.Small, Cost = 2.8f, Price = 8.5f, CookMinutes = 7, Tier = 1, Difficulty = 4, Love = L(0.2f, 0.7f, 0.3f, 0.3f, 0.5f, 0.5f, 0.9f, 0.8f), Themes = new[] { "lounge" }, Blurb = "Crisp, with aioli" },

            // Mains: the galley can do the classics, the full kitchen the rest.
            new DishDef { Id = "fish_chips", Name = "Fish and chips", Course = Course.Main, Cost = 4.2f, Price = 15.5f, CookMinutes = 14, Tier = 1, Difficulty = 4, Love = L(0.4f, 0.5f, 0.9f, 0.7f, 0.4f, 0.7f, 1.0f, 0.6f), Themes = new[] { "pub" }, Blurb = "Beer-battered haddock, mushy peas" },
            new DishDef { Id = "pie", Name = "Steak and ale pie", Course = Course.Main, Cost = 4.0f, Price = 15.5f, CookMinutes = 16, Tier = 1, Difficulty = 4, Love = L(0.3f, 0.4f, 1.0f, 0.8f, 0.3f, 0.6f, 0.8f, 0.5f), Themes = new[] { "pub", "craft" }, Season = 1, Blurb = "Proper shortcrust, mash and gravy" },
            new DishDef { Id = "burger", Name = "Smash burger", Course = Course.Main, Cost = 3.8f, Price = 14.0f, CookMinutes = 11, Tier = 1, Difficulty = 3, Love = L(0.9f, 0.7f, 0.5f, 0.9f, 0.5f, 0.7f, 0.6f, 0.4f), Themes = new[] { "dive", "sports", "craft", "arcade" }, Blurb = "Double patty, pickles, fries" },
            new DishDef { Id = "curry", Name = "Chickpea curry", Course = Course.Main, Cost = 2.8f, Price = 12.5f, CookMinutes = 10, Tier = 1, Difficulty = 3, Love = L(0.8f, 0.6f, 0.4f, 0.4f, 0.9f, 0.5f, 0.4f, 0.5f), Themes = new[] { "craft", "dive" }, Veg = true, Blurb = "Rice, naan, homemade chutney" },
            new DishDef { Id = "mac_cheese", Name = "Mac and cheese", Course = Course.Main, Cost = 2.6f, Price = 12.0f, CookMinutes = 12, Tier = 1, Difficulty = 2, Love = L(0.8f, 0.5f, 0.5f, 0.5f, 0.6f, 0.5f, 0.4f, 0.5f), Themes = new[] { "dive", "arcade" }, Veg = true, Season = 1, Blurb = "Three cheeses and a crunchy top" },
            new DishDef { Id = "steak", Name = "Steak frites", Course = Course.Main, Cost = 8.5f, Price = 24.0f, CookMinutes = 13, Tier = 2, Difficulty = 6, Love = L(0.1f, 0.8f, 0.4f, 0.4f, 0.3f, 0.9f, 0.6f, 1.0f), Themes = new[] { "speakeasy", "lounge" }, Blurb = "Bavette, béarnaise, skinny fries" },
            new DishDef { Id = "cod", Name = "Pan-roast cod", Course = Course.Main, Cost = 6.5f, Price = 21.0f, CookMinutes = 14, Tier = 2, Difficulty = 7, Love = L(0.1f, 0.8f, 0.3f, 0.2f, 0.5f, 0.6f, 0.8f, 0.9f), Themes = new[] { "lounge" }, Season = 3, Blurb = "Brown shrimp butter, samphire" },
            new DishDef { Id = "bowl", Name = "Miso glazed veg bowl", Course = Course.Main, Cost = 3.2f, Price = 14.0f, CookMinutes = 9, Tier = 2, Difficulty = 4, Love = L(0.5f, 0.9f, 0.1f, 0.1f, 0.9f, 0.5f, 0.5f, 0.6f), Themes = new[] { "lounge", "craft" }, Veg = true, Season = 2, Blurb = "Vegan, and nobody minds" },
            new DishDef { Id = "lamb", Name = "Braised lamb shank", Course = Course.Main, Cost = 7.0f, Price = 22.0f, CookMinutes = 15, Tier = 2, Difficulty = 6, Love = L(0.1f, 0.6f, 0.7f, 0.4f, 0.3f, 0.6f, 0.7f, 0.9f), Themes = new[] { "pub", "speakeasy" }, Season = 1, Blurb = "Falls off the bone" },

            // The Sunday roast: best on a Sunday, sells on any cold night.
            new DishDef { Id = "roast_beef", Name = "Roast beef and all the trimmings", Course = Course.Roast, Cost = 6.0f, Price = 18.5f, CookMinutes = 12, Tier = 2, Difficulty = 5, Love = L(0.3f, 0.6f, 1.0f, 0.6f, 0.4f, 0.6f, 0.9f, 0.8f), Themes = new[] { "pub", "craft" }, Blurb = "Yorkshires the size of your head" },
            new DishDef { Id = "nut_roast", Name = "Nut roast and all the trimmings", Course = Course.Roast, Cost = 3.5f, Price = 16.0f, CookMinutes = 12, Tier = 2, Difficulty = 4, Love = L(0.4f, 0.6f, 0.4f, 0.2f, 0.8f, 0.4f, 0.6f, 0.6f), Themes = new[] { "pub", "craft" }, Veg = true, Blurb = "With proper gravy" },

            // Desserts: the full kitchen. People who've eaten a main may stay for one.
            new DishDef { Id = "sticky_toffee", Name = "Sticky toffee pudding", Course = Course.Dessert, Cost = 1.4f, Price = 7.0f, CookMinutes = 5, Tier = 2, Difficulty = 3, Love = L(0.5f, 0.6f, 0.9f, 0.6f, 0.5f, 0.6f, 0.9f, 0.9f), Themes = new[] { "pub" }, Veg = true, Season = 1, Blurb = "Custard or ice cream" },
            new DishDef { Id = "brownie", Name = "Chocolate brownie", Course = Course.Dessert, Cost = 1.2f, Price = 6.5f, CookMinutes = 4, Tier = 2, Difficulty = 2, Love = L(0.8f, 0.6f, 0.5f, 0.6f, 0.6f, 0.5f, 0.6f, 0.8f), Themes = new[] { "arcade", "dive", "lounge" }, Veg = true, Blurb = "Warm, with salted caramel" },
            new DishDef { Id = "eton_mess", Name = "Eton mess", Course = Course.Dessert, Cost = 1.6f, Price = 7.0f, CookMinutes = 3, Tier = 2, Difficulty = 2, Love = L(0.4f, 0.7f, 0.6f, 0.3f, 0.5f, 0.5f, 0.8f, 0.9f), Themes = new[] { "pub", "lounge" }, Veg = true, Season = 3, Blurb = "Strawberries, cream, meringue" },
            new DishDef { Id = "cheeseboard", Name = "Cheeseboard", Course = Course.Dessert, Cost = 3.5f, Price = 10.5f, CookMinutes = 3, Tier = 2, Difficulty = 2, Love = L(0.1f, 0.7f, 0.5f, 0.2f, 0.6f, 0.6f, 0.6f, 1.0f), Themes = new[] { "speakeasy", "lounge" }, Veg = true, Blurb = "Three British cheeses, chutney, crackers" },
        };

        static readonly Dictionary<string, DishDef> _byId = new Dictionary<string, DishDef>();
        public static DishDef Dish(string id) { if (_byId.Count == 0) foreach (var d in Dishes) _byId[d.Id] = d; return id != null && _byId.TryGetValue(id, out var x) ? x : null; }

        public static string CourseName(Course c) => c switch { Course.Snack => "Bar snacks", Course.Small => "Small plates", Course.Main => "Mains", Course.Roast => "Roasts", _ => "Desserts" };

        /// Every dish gets an entry (off the menu) so the save always has the full list.
        public static void EnsureMenu(GameState s)
        {
            if (s.food == null) s.food = new List<FoodEntry>();
            foreach (var d in Dishes)
                if (!s.food.Exists(f => f.id == d.Id))
                    s.food.Add(new FoodEntry { id = d.Id, onMenu = false, price = d.Price });
        }

        public static FoodEntry Entry(GameState s, string id) => s.food?.Find(f => f.id == id);

        public static bool Available(GameState s, DishDef d) => d.Tier <= Tier(s);

        public static int OnMenuHot(GameState s) { int n = 0; foreach (var f in s.food) { var d = Dish(f.id); if (f.onMenu && d != null && d.Hot) n++; } return n; }
        public static int OnMenuSnacks(GameState s) { int n = 0; foreach (var f in s.food) { var d = Dish(f.id); if (f.onMenu && d != null && !d.Hot) n++; } return n; }
    }
}
