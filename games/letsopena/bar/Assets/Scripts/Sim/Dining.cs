using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    /// A hot dish on order: cooking in the kitchen, then a plate on the pass.
    public sealed class Ticket
    {
        public Customer customer;
        public DishDef dish;
        public float orderedAt, cookLeft = -1;   // -1 waiting for a free chef
        public StaffMember chef;
    }

    /// Food in service (Phase 8, F3): people get hungry, order at the bar, the kitchen cooks, plates wait
    /// on the pass until someone runs them to the table, and people eat.
    public sealed partial class Service
    {
        public readonly List<Ticket> Tickets = new List<Ticket>();
        public readonly List<StaffMember> Chefs = new List<StaffMember>();
        public float FoodTakings, FoodCogs;
        public int Covers, SnacksSold, PlatesCold, FoodWalkouts, PlatesServed;
        public float PlateWaitSum, TicketWaitSum;
        float _foodQualitySum; int _foodQualityN;
        public float AvgFoodQuality => _foodQualityN == 0 ? 0 : _foodQualitySum / _foodQualityN;

        public const int PansPerChef = 3;
        public const float PlateColdAfter = 6f;  // under the heat lamps   // minutes on the pass before it starts going cold
        public const float LongWaitForFoodBase = 25f;  // order to plate, minutes
        public float LongWaitForFood => S.difficulty == 2 ? 18f : S.difficulty == 0 ? 32f : LongWaitForFoodBase;

        void SetupKitchen()
        {
            Chefs.Clear();
            if (S.food != null) foreach (var f in S.food) { f.soldTonight = 0; f.missedTonight = 0; }
            if (Food.Tier(S) == 0) return;
            foreach (var m in S.staff)
                if (m.role == Roles.Chef && !m.OffOn(S.DayOfWeek)) Chefs.Add(m);
            if (Chefs.Count == 0 && Food.OnMenuHot(S) > 0) Say("No chef on tonight: hot food is off. Bar snacks only.", 2);
            _portions = Chefs.Count > 0 && Food.OnMenuHot(S) > 0 ? Food.CoversTonight(S) : 0;
        }

        int _portions, _hotWanted;
        public int PortionsLeft => Math.Max(0, _portions - Covers);
        public float FoodWaste;
        public bool KitchenOpen => Chefs.Count > 0 && Food.Tier(S) > 0 && T < LastOrdersAt - 30;

        /// How hungry people are at this point in the evening: dinner peaks 7–8.30pm, a late snack after the pub.
        static float Mealtime(float t) => t < 30 ? 0.6f : t < 150 ? 1f : t < 210 ? 0.7f : 0.3f;

        /// Called when a customer has just been served a drink at the bar.
        void MaybeOrderFood(Customer c)
        {
            if (c.foodState != 0 || c.diner || S.food == null || S.food.Count == 0) return;
            float p = Food.Appetite[(int)c.seg] * Mealtime(T) * (c.courses == 0 ? 0.55f : 0.25f);
            if (c.courses == 0 && c.drinks >= 2) p *= 1.2f;
            bool hot = KitchenOpen && Food.OnMenuHot(S) > 0 && KitchenWait < 30f; // "kitchen's running 40 minutes behind": most won't wait
            if (!hot) p *= 0.3f;   // a packet of crisps, not a meal
            if (!R.Chance(p)) return;

            float left = c.budget - c.spent;
            var options = new List<FoodEntry>(); var weights = new List<float>();
            foreach (var f in S.food)
            {
                var d = Food.Dish(f.id);
                if (d == null || !f.onMenu || !Food.Available(S, d)) continue;
                if (d.Hot && !hot) continue;
                if (d.Course == Course.Dessert && c.courses == 0) continue;               // dessert after a main
                if (c.courses > 0 && d.Course != Course.Dessert) continue;                // after a main: dessert or nothing
                if (f.price > left) continue;
                float w = d.Love[(int)c.seg];
                if (d.Course == Course.Snack) w *= hot ? 0.35f : 1f;
                if (d.Course == Course.Roast) w *= S.DayOfWeek == 6 ? 3f : S.Season == 1 ? 0.8f : 0.25f;
                if (d.Season >= 0) w *= d.Season == S.Season ? 1.4f : 0.8f;
                if (V.ActiveTheme != null && Array.IndexOf(d.Themes, V.ActiveTheme.Def.Id) >= 0) w *= 1.4f;
                if (c.regular != null && c.regular.favDrink == d.Id) w *= 3f;
                if (d.Id == S.special) w *= 2.2f; // "what's the special?"
                w *= (float)Math.Exp(-c.def.PriceSensitivity * Math.Max(0, f.price / d.Price - 1f) * 3f);
                options.Add(f); weights.Add(w);
            }
            int i = R.WeightedIndex(weights);
            if (i < 0) return;
            var fe = options[i]; var dish = Food.Dish(fe.id);
            if (dish.Hot)
            {
                _hotWanted++;
                if (Covers >= _portions)
                {
                    fe.missedTonight++; c.Mark(Note.OutOfStock);
                    if (Covers == _portions) { Say("The kitchen's run out of food for tonight! Prep more tomorrow (Drinks tab).", 2); _portions--; }
                    return;
                }
            }
            float pc = Food.ProduceCost[Math.Max(0, Math.Min(2, S.produce))];
            c.spent += fe.price; FoodTakings += fe.price; Takings += fe.price;
            float cost = dish.Cost * Economy.CostMult(S) * (dish.Hot ? pc : 1f);
            FoodCogs += cost; Cogs += cost;
            fe.soldTonight++;
            if (!dish.Hot)
            {
                SnacksSold++;
                c.mood += dish.Love[(int)c.seg] * 1.5f;
                return;
            }
            Covers++;
            c.foodState = 1; c.dish = dish; c.foodOrderedAt = T;
            c.maxStay += dish.CookMinutes + 15;
            Tickets.Add(new Ticket { customer = c, dish = dish, orderedAt = T });
            if (c.courses == 0 && R.Chance(0.2)) Think(c, $"Ooh, the {dish.Name.ToLowerInvariant()}.");
        }

        /// Roughly how long a new order would take: the queue ahead, spread over the chefs' pans.
        public float KitchenWait
        {
            get
            {
                int stations = Math.Min(Chefs.Count, Food.Stations(S));
                if (stations == 0) return 999f;
                return 11f + Tickets.Count * 11f / (stations * PansPerChef);
            }
        }

        /// Plates on the pass for the same runner: up to three per trip.
        public const int PlatesPerTrip = 3;

        float ChefSpeed(StaffMember m) => Math.Max(0.55f, 1.25f - m.speed * 0.03f) * (m.HasTrait("grumpy") ? 0.9f : 1f) * (Economy.Heatwave(S) ? 1.1f : 1f);

        /// How good a plate is, 0..100, before it waits on the pass.
        float PlateQuality(StaffMember chef, DishDef d)
        {
            float q = 45 + chef.skill * 2.6f - d.Difficulty * 2.2f;
            q += (CleanlinessNow - 65f) * 0.15f;
            if (d.Season >= 0 && d.Season == S.Season) q += 4;
            if (Food.Tier(S) == 2) q += 3; // a proper kitchen
            q += Food.ProduceQuality[Math.Max(0, Math.Min(2, S.produce))];
            if (d.Id == S.special) q += 4; // the chef's had all day on it
            return Math.Max(10, Math.Min(98, q));
        }

        void UpdateKitchen()
        {
            if (Tickets.Count == 0) return;
            int stations = Math.Min(Chefs.Count, Food.Stations(S));
            // Start the oldest waiting tickets: each working chef juggles a few pans at once.
            for (int i = 0; i < Tickets.Count; i++)
            {
                var t = Tickets[i];
                if (t.cookLeft >= 0) continue;
                StaffMember free = null;
                for (int k = 0; k < stations; k++)
                {
                    var ch = Chefs[k]; int busy = 0;
                    foreach (var x in Tickets) if (x.chef == ch && x.cookLeft >= 0) busy++;
                    if (busy < PansPerChef) { free = ch; break; }
                }
                if (free == null) break;
                t.chef = free; t.cookLeft = t.dish.CookMinutes * ChefSpeed(free);
            }
            for (int i = Tickets.Count - 1; i >= 0; i--)
            {
                var t = Tickets[i];
                if (t.customer.state == CState.Leaving || t.customer.state == CState.Gone) { Tickets.RemoveAt(i); continue; }
                if (t.cookLeft < 0) continue;
                t.cookLeft -= Tick;
                if (t.cookLeft > 0) continue;
                Tickets.RemoveAt(i);
                // Service! A plate on the pass.
                var c = t.customer;
                c.foodQuality = PlateQuality(t.chef, t.dish);
                Incidents.Add(new Incident { id = _nextIncident++, kind = IncidentKind.Plate, cell = PassCell, time = T, customer = c });
                Cue("bell");
            }
        }

        /// Where plates come out: the end of the first bar counter.
        Cell PassCell => BarPoints.Count > 0 ? BarPoints[BarPoints.Count - 1].cell : L.Door;

        /// The customer's table, or wherever they're standing, for whoever runs the food.
        Cell DeliveryCell(Customer c)
        {
            if (c.outdoorSeat >= 0) return BackDoor;
            if (c.seatSlot >= 0) { var it = S.Item(c.seatItem); var a = it != null ? ReachableApproach(it, CellOf(c)) : null; if (a.HasValue) return a.Value; }
            var here = CellOf(c);
            return L.Walkable(here) ? here : PassCell;
        }

        /// The plate reaches the customer.
        void DeliverPlate(Incident i, string by)
        {
            var c = i.customer;
            i.resolved = true;
            if (c == null || c.state == CState.Leaving || c.state == CState.Gone || c.foodState != 1) return;
            float waited = T - i.time;
            PlateWaitSum += waited; PlatesServed++; TicketWaitSum += i.time - c.foodOrderedAt;
            float q = c.foodQuality - Math.Max(0, waited - PlateColdAfter) * 4f;
            if (waited > PlateColdAfter + 3) { PlatesCold++; Think(c, "It's gone a bit cold..."); }
            q = Math.Max(5, q);
            c.foodQuality = q; _foodQualitySum += q; _foodQualityN++;
            c.foodState = 2;
            c.foodLeft = c.dish.Course == Course.Small ? 8 : c.dish.Course == Course.Dessert ? 6 : 16;
            float total = T - c.foodOrderedAt;
            c.mood += (q - 55f) / 3.5f;
            if (c.diner) { _supperQ += q; _supperPlates++; }
            if (q >= 72) { c.Mark(Note.LovedFood); if (R.Chance(0.3)) Think(c, q >= 85 ? "This is unbelievable." : "That's a proper plate of food."); }
            else if (q < 42) { c.Mark(Note.BadFood); if (R.Chance(0.4)) Think(c, "This is... not great."); }
            if (total > LongWaitForFood) { c.Mark(Note.FoodSlow); c.mood -= 6; }
            if (c.seatSlot < 0 && c.outdoorSeat < 0 && c.dish.Course != Course.Small) { c.Mark(Note.NoTableToEat); c.mood -= 5; }
            if (by != null) Say(by, 1);
        }

        /// Once a minute for each customer inside: eating, and what food does to the mood.
        float FoodMinute(Customer c)
        {
            if (c.foodState == 2)
            {
                c.foodLeft -= 1f;
                c.thirst = Math.Max(0, c.thirst - 0.01f); // eating, not drinking
                if (c.foodLeft <= 0)
                {
                    c.foodState = 0; c.courses++;
                    var plate = c.dish; c.dish = null;
                    if (c.diner && plate.Course != Course.Dessert) SupperCourse(c, true); // the set menu goes on
                    return plate.Course == Course.Dessert ? 3 : 2;
                }
                return 3; // a good meal sits well
            }
            if (c.foodState == 1 && T - c.foodOrderedAt > LongWaitForFood) return -3; // where's my food?
            return 0;
        }

        // ---- The supper club (F6) ----
        float _supperAt = -1;
        public int SupperGuests;
        float _supperQ; int _supperPlates;

        void PlanSupper()
        {
            if (S.GetFlag("supper") == S.day + 1 && Chefs.Count > 0) _supperAt = 60; // seated at seven
        }

        void UpdateSupper()
        {
            if (_supperAt < 0 || T < _supperAt) return;
            _supperAt = -1;
            int n = Food.SupperGuests(S);
            var segs = new[] { Seg.Couples, Seg.Couples, Seg.YoungPros, Seg.Creatives, Seg.Tourists, Seg.AfterWork };
            for (int k = 0; k < n; k++)
            {
                var c = Spawn(segs[k % segs.Length], true);
                if (c == null) break;
                c.diner = true; c.maxStay = 190; c.budget *= 1.3f; c.shirt = 0x3b2a4a;
                TicketIncome += Food.SupperTicket; SupperGuests++;
                SupperCourse(c, false);
            }
            if (SupperGuests > 0) { Say($"The supper club is here: {SupperGuests} guests sitting down to the set menu.", 3); Cue("chime"); }
        }

        /// A supper-club guest's next course goes to the kitchen: the special (or the chef's best main), then a dessert.
        void SupperCourse(Customer c, bool dessert)
        {
            DishDef pick = null;
            foreach (var f in S.food)
            {
                var d = Food.Dish(f.id);
                if (d == null || !f.onMenu || !d.Hot || !Food.Available(S, d)) continue;
                if (dessert ? d.Course != Course.Dessert : (d.Course != Course.Main && d.Course != Course.Roast)) continue;
                if (pick == null || d.Id == S.special || (pick.Id != S.special && d.Love[(int)c.seg] > pick.Love[(int)c.seg])) pick = d;
            }
            if (pick == null) return;
            float cost = pick.Cost * Economy.CostMult(S) * Food.ProduceCost[Math.Max(0, Math.Min(2, S.produce))];
            FoodCogs += cost; Cogs += cost; Covers++; _portions++; // set-menu plates are prepped on top of the night's
            c.foodState = 1; c.dish = pick; c.foodOrderedAt = T;
            Tickets.Add(new Ticket { customer = c, dish = pick, orderedAt = T });
        }

        /// After closing: throw away what wasn't sold, and learn how much to prep next time.
        void FoodWrap()
        {
            if (SupperGuests > 0)
            {
                float avg = _supperPlates > 0 ? _supperQ / _supperPlates : 0;
                Moments.Add($"Supper club: {SupperGuests} guests, £{SupperGuests * Food.SupperTicket:#,0} in tickets, {_supperPlates} plates averaging {avg:0}/100." + (avg >= 72 ? " They're already asking about the next one." : avg < 50 ? " Polite applause. Very polite." : ""));
                if (avg >= 72) S.reputation += 1.5f;
            }
            if (_portions <= 0 && _hotWanted == 0) return;
            int unsold = Math.Max(0, _portions - Covers);
            FoodWaste = unsold * Food.WastePerPortion(S);
            if (FoodWaste > 0) { FoodCogs += FoodWaste; Cogs += FoodWaste; }
            S.coversAvg = S.coversAvg <= 0 ? _hotWanted : S.coversAvg * 0.6f + _hotWanted * 0.4f;
            if (unsold >= 8) Moments.Add($"{unsold} prepped portions went in the bin (£{FoodWaste:0}). Prep a bit less (Drinks tab), or leave it on Auto.");
        }

        /// A customer is leaving: food they never got is a complaint (they paid for it).
        void FoodOnLeave(Customer c)
        {
            if (c.foodState != 1) return;
            c.Mark(Note.FoodSlow);
            FoodWalkouts++;
            var fe = c.dish != null && !c.diner ? Food.Entry(S, c.dish.Id) : null;
            if (fe != null) { FoodTakings -= fe.price; Takings -= fe.price; } // they got their money back
            foreach (var i in Incidents) if (i.kind == IncidentKind.Plate && i.customer == c) i.resolved = true;
            c.foodState = 0;
        }
    }
}
