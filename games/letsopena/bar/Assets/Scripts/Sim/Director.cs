using System.Linq;
using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    public sealed class CardOption
    {
        public string Label, Detail;
        public Func<Game, string> CanChoose; // null = always
        public Action<Game> Apply;
    }

    public sealed class CardDef
    {
        public string Id, Title, Text, Art;
        public bool Once;
        public float Weight = 1f;
        public Func<GameState, bool> When;
        public Func<Game, string> Format; // optional dynamic text
        public List<CardOption> Options = new List<CardOption>();
    }

    /// <summary>The storyteller: one opportunity or problem most mornings, scaled to the bar's situation.</summary>
    public static class Director
    {
        public static readonly List<CardDef> Cards = new List<CardDef>();

        public static CardDef Get(string id) => Cards.Find(c => c.Id == id);

        static void Aware(GameState s, int seg, float add)
        {
            if (seg < s.awareness.Length) s.awareness[seg] = Math.Min(1f, s.awareness[seg] + add);
        }

        static CardOption Opt(string label, string detail, Action<Game> apply, Func<Game, string> can = null) =>
            new CardOption { Label = label, Detail = detail, Apply = apply, CanChoose = can };

        static Func<Game, string> Afford(float amount) => g => g.S.cash >= amount || g.S.difficulty == 0 ? null : "Not enough cash";

        static Director()
        {
            Cards.Add(new CardDef
            {
                Id = "dog", Title = "A visitor", Art = "dog", Once = true, Weight = 1.4f,
                Text = "A scruffy, extremely polite dog has wandered in and lain down by the bar. Nobody knows whose it is. It does not want to leave.",
                When = s => s.day >= 3,
                Options =
                {
                    Opt("Adopt them", "Meet Biscuit, the bar dog. +Quirk, customers love it. £5 a night in biscuits.", g =>
                    {
                        g.S.SetFlag("dog", 1);
                        g.S.unlockedItems.Add("dog_bed");
                        g.TryAutoPlace("dog_bed");
                    }),
                    Opt("Find the owner", "Locals appreciate it. Small reputation boost.", g => g.S.reputation += 1.5f),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "brewery", Title = "Brewery offer", Art = "keg", Weight = 1f,
                Text = "Docklands Brewing Co. are launching a new hazy IPA and want it on your bar. They'll give you a free keg to get started.",
                When = s => s.day >= 4,
                Options =
                {
                    Opt("Pour it", "A free keg of Docklands IPA goes on the menu. Craft beer fans take note.", g =>
                    {
                        var m = g.S.Menu("ipa"); m.onMenu = true; m.stock += 88;
                        g.S.awareness[(int)Seg.Creatives] += 0.03f;
                    }),
                    Opt("Not for us", "Keep your menu as it is.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "pipe", Title = "Burst pipe", Art = "pipe", Weight = 0.9f,
                Text = "Water is pouring through the ceiling of the toilets. It's not clear where from. It's definitely not clean.",
                When = s => s.day >= 2,
                Options =
                {
                    Opt("Emergency plumber", "£250. Fixed properly before opening.", g => g.Spend(250, "Emergency plumber"), Afford(250)),
                    Opt("Bodge it", "Free, but the place will be grim tonight (cleanliness down).", g => g.S.cleanliness = Math.Max(20, g.S.cleanliness - 30)),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "rival", Title = "Rival opening", Art = "rival", Weight = 0.8f,
                Text = "'The Gilded Pint' opens across the road this week, with £2.50 pints and a man in a giant pint costume outside.",
                When = s => s.day >= 7 && s.rivalDays <= 0,
                Options =
                {
                    Opt("Fight back", "Run a daily 6-7pm happy hour this week. Rival impact halved.", g => { g.S.rivalPressure = 0.25f; g.S.rivalDays = 7; g.S.happyHourStart = 18; }),
                    Opt("Hold your nerve", "Trust your regulars. Footfall dips for a week.", g => { g.S.rivalPressure = 0.5f; g.S.rivalDays = 7; }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "film", Title = "Lights, camera...", Art = "film", Once = true,
                Text = "A TV crew wants to film a scene for a gritty detective drama in your bar tonight. They'll pay well, but you'll have to stay closed.",
                When = s => s.day >= 5 && !s.events.Exists(e => e.day == s.day),
                Options =
                {
                    Opt("Take the money", "+£1,100, closed tonight. Your bar will be on telly!", g => { g.S.closedTonight = true; g.S.cash += 1100; g.S.SetFlag("film", 1); }),
                    Opt("No thanks", "Business as usual.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "hen", Title = "Hen party!", Art = "hen", Weight = 1f,
                Text = "A hen party of twelve wants to make your bar their first stop tonight. Sashes, inflatables, enormous enthusiasm.",
                When = s => s.day >= 3 && s.DayOfWeek >= 3,
                Options =
                {
                    Opt("Welcome them", "Twelve big spenders arrive at 8pm. It may get loud.", g => g.S.SetFlag("hen_day", g.S.day + 1)),
                    Opt("Politely decline", "A quieter night.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "inspector", Title = "Inspection tip-off", Art = "clipboard", Weight = 0.9f,
                Text = "A friendly neighbour mentions the licensing inspector is doing the rounds tonight.",
                When = s => s.day >= 6,
                Options =
                {
                    Opt("Deep clean", "Spotless tonight. The inspector will be impressed.", g => { g.Spend(g.DeepCleanCost, "Deep clean"); g.S.cleanliness = 100; g.S.SetFlag("inspector", g.S.day + 1); }, g => g.S.cash >= g.DeepCleanCost || g.S.difficulty == 0 ? null : "Not enough cash"),
                    Opt("Wing it", "If it's grubby or rowdy, expect a fine.", g => g.S.SetFlag("inspector", g.S.day + 1)),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "critic", Title = "The critic", Art = "critic", Weight = 0.8f,
                Text = "Fenella Crisp, the city's most feared bar critic, has requested a table tonight.",
                When = s => s.day >= 8,
                Options =
                {
                    Opt("Roll out the red carpet", "She'll judge the whole night. Big reputation swing either way.", g => g.S.SetFlag("critic", g.S.day + 1)),
                    Opt("'Fully booked'", "Avoid the risk.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "influencer", Title = "Sponsored post", Art = "phone", Weight = 1f,
                Text = "A local influencer with a suspicious number of followers offers to post about your bar for £150.",
                When = s => s.day >= 3,
                Options =
                {
                    Opt("Pay up (£150)", "Awareness boost with students, young professionals and creatives.", g =>
                    {
                        g.Spend(150, "Influencer post");
                        g.S.awareness[(int)Seg.Students] += 0.05f; g.S.awareness[(int)Seg.YoungPros] += 0.05f; g.S.awareness[(int)Seg.Creatives] += 0.04f;
                    }, Afford(150)),
                    Opt("Pass", "Save your money.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "raise", Title = "Pay rise request", Art = "staff", Weight = 1.1f,
                When = s => s.staff.Count > 0 && s.day >= 6,
                Format = g => $"{g.CardStaff()?.name ?? "A member of staff"} has asked for a £10 a night pay rise. They say they've been carrying the place.",
                Options =
                {
                    Opt("Agree", "+£10 a night, big morale boost.", g => { var m = g.CardStaff(); if (m != null) { m.wage += 10; m.morale = Math.Min(100, m.morale + 25); } }),
                    Opt("Refuse", "Saves money. Morale will suffer.", g => { var m = g.CardStaff(); if (m != null) m.morale -= 25; }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "charity", Title = "Community collection", Art = "heart", Weight = 0.8f,
                Text = "The locals are raising money to fix the community centre roof. Would the bar like to chip in and host a collection tin?",
                When = s => s.day >= 4,
                Options =
                {
                    Opt("Donate £100", "Locals will remember this. Reputation and local awareness up.", g => { g.Spend(100, "Charity donation"); g.S.reputation += 3; g.S.awareness[(int)Seg.Locals] += 0.06f; }, Afford(100)),
                    Opt("Just the tin", "A small gesture.", g => g.S.awareness[(int)Seg.Locals] += 0.015f),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "glasswasher", Title = "Grinding noises", Art = "glass", Weight = 0.9f,
                Text = "The glass washer is making a noise like a dying walrus.",
                When = s => s.day >= 5,
                Options =
                {
                    Opt("Repair it (£120)", "Business as usual.", g => g.Spend(120, "Glass washer repair"), Afford(120)),
                    Opt("Ignore it", "You'll start tonight with far fewer clean glasses.", g => g.S.SetFlag("glasswasher", g.S.day + 1)),
                },
            });
            // ---- More stories (task K7) ---------------------------------------------------------------
            Cards.Add(new CardDef
            {
                Id = "power_cut", Title = "Power cut", Art = "pipe", Weight = 0.7f,
                Text = "The electrics trip at five o'clock. The whole street's dark.",
                When = s => s.day >= 4,
                Options =
                {
                    Opt("Emergency electrician (£180)", "Lights back on in time to open.", g => g.Spend(180, "Electrician"), Afford(180)),
                    Opt("Candlelit opening", "Open an hour late by candlelight. Couples love it; everyone else is confused.", g => { g.S.SetFlag("late_open", g.S.day + 1); g.S.awareness[(int)Seg.Couples] += 0.03f; }),
                },
            });
            // ---- The buy-out offer (long game): sell up and retire, or carry on ----
            Cards.Add(new CardDef
            {
                Id = "buyout", Title = "An offer for the bar", Art = "phone", Weight = 1.2f,
                Format = g => $"A big brewery wants {g.S.barName}. Their offer: £{Legacy.BuyoutOffer(g.S):#,0}, cash, and they keep the name. Sell up and retire, or keep going?",
                When = s => s.mode == 0 && s.stats.nights >= 112 && s.reputation >= 60 && s.day - s.GetFlag("buyout_last") > 56,
                Options =
                {
                    Opt("Not for sale", "The regulars hear you turned it down. They'll stand you a pint.", g => { g.S.SetFlag("buyout_last", g.S.day); g.S.reputation = Math.Min(100, g.S.reputation + 1); }),
                    Opt("Sell up and retire", "The career ends here, with the money in your pocket and a score for the Hall of Fame.", g => { g.S.SetFlag("buyout_last", g.S.day); Legacy.Retire(g, Legacy.BuyoutOffer(g.S)); }),
                },
            });

            // ---- Late-game threats and temptations (long game, option 7) ----
            Cards.Add(new CardDef
            {
                Id = "developer", Title = "A developer on the street", Art = "clipboard", Weight = 1.5f, Once = true,
                Format = g => $"A property developer wants to turn the block into flats with a 'boutique bar' on the ground floor. They're offering the landlord a fortune, and you £8,000 to stop objecting. The street's residents are organising against it.",
                When = s => s.mode == 0 && s.stats.nights >= 112 && Neighbourhood.Active(s) && s.gentrify >= 0.6f,
                Options =
                {
                    Opt("Join the residents (£500)", "Posters, a petition, a packed council meeting. The scheme dies; the street cools a little and the locals love you for it.", g => { g.Spend(500, "Residents' campaign"); g.S.gentrify = Math.Max(0, g.S.gentrify - 0.08f); g.S.awareness[(int)Seg.Locals] = Math.Min(1f, g.S.awareness[(int)Seg.Locals] + 0.08f); g.S.reputation = Math.Min(100, g.S.reputation + 2); }, Afford(500)),
                    Opt("Take the £8,000", "The flats go up. The street gets pricier, and so does your rent (+10%, for good).", g => { g.S.cash += 8000; g.S.gentrify = Math.Min(1f, g.S.gentrify + 0.1f); g.S.SetFlag("rent_up", 1); }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "tribunal", Title = "The rent review", Art = "clipboard", Weight = 1.2f,
                Format = g => $"The landlord's latest rent review puts you at £{Economy.WeeklyRent(g.S):#,0} a week. Your accountant thinks a tribunal might knock it down. Might.",
                When = s => s.mode == 0 && s.stats.nights >= 112 && Economy.WeeklyRent(s) >= 2600 && s.day >= s.GetFlag("rent_cut_until") && s.day - s.GetFlag("tribunal_last") > 112,
                Options =
                {
                    Opt("Pay it", "Keep the peace with the landlord.", g => g.S.SetFlag("tribunal_last", g.S.day)),
                    Opt("Go to the tribunal (£600)", "About a 60% chance of 15% off the rent for six months. Lose and the fees are gone.", g =>
                    {
                        g.Spend(600, "Rent tribunal"); g.S.SetFlag("tribunal_last", g.S.day);
                        if (((ulong)g.S.day * 2654435761UL + g.S.seed) % 10 < 6) g.S.SetFlag("rent_cut_until", g.S.day + 168);
                    }, Afford(600)),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "listed", Title = "A letter from the heritage people", Art = "clipboard", Weight = 1.0f, Once = true,
                Format = g => $"{g.S.barName} has been made a listed building: 'a fine example of a Victorian public house'. Lovely. It also means duties: the old features have to be kept up.",
                When = s => s.mode == 0 && s.stats.nights >= 140 && s.reputation >= 70 && s.venues <= 1,
                Options =
                {
                    Opt("Restore it properly (£4,000)", "Tiles, glass, the old bar back. Tourists come looking for it, and the judges notice.", g => { g.Spend(4000, "Restoration"); g.S.awareness[(int)Seg.Tourists] = Math.Min(1f, g.S.awareness[(int)Seg.Tourists] + 0.1f); g.S.reputation = Math.Min(100, g.S.reputation + 3); g.AddTagPublic("Listed Building"); }, Afford(4000)),
                    Opt("Do the minimum", "A plaque by the door, and £30 a night to keep the inspectors happy.", g => { g.S.SetFlag("heritage_upkeep", 1); g.AddTagPublic("Listed Building"); }),
                },
            });

            // ---- The yearly City Bar Awards (long game) ----
            Cards.Add(new CardDef
            {
                Id = "city_awards", Title = "The City Bar Awards", Art = "critic", Weight = 50f,
                Format = g => $"It's awards night again. {g.S.barName} is shortlisted in five categories this year: Bar of the Year, Best Pub Food, Best Music Venue, Community Pub and Best Kept Pub.",
                When = s => Awards.CardDue(s),
                Options =
                {
                    Opt("Put on your best shirt and go", "Every category is judged on this year: prizes of £1,000 (£5,000 for Bar of the Year).", g => Awards.Attend(g)),
                },
            });

            // ---- Dining (Phase 8, F5): a restaurant critic ----
            Cards.Add(new CardDef
            {
                Id = "food_critic", Title = "A table for one", Art = "phone", Weight = 1.4f,
                Text = "Marguerite Bell, who writes the city's restaurant column, wants a table tonight. She doesn't do drinks reviews. She's here for the food.",
                When = s => Food.Tier(s) > 0 && s.staff.Exists(m => m.role == Roles.Chef) && s.coversAvg >= 8 && s.day - s.GetFlag("food_critic_last") > 35,
                Options =
                {
                    Opt("Book her the best table", "Tonight's food will be judged in print. Make sure the chef's on.", g => { g.S.SetFlag("food_critic", g.S.day + 1); g.S.SetFlag("food_critic_last", g.S.day); }),
                    Opt("Sorry, we're fully booked", "No review this time.", g => g.S.SetFlag("food_critic_last", g.S.day)),
                },
            });

            // ---- The living neighbourhood (E4): the council and the locals have their say ----
            Cards.Add(new CardDef
            {
                Id = "nb_council", Title = "Council consultation", Art = "clipboard", Weight = 6f, Once = true,
                Text = "The street's changed, and the council wants a late-night levy: every bar chips in for street wardens and better lighting. They're asking local businesses to back it or oppose it.",
                When = s => s.GetFlag("nb_council") == 1,
                Options =
                {
                    Opt($"Back the levy (£{Neighbourhood.LevyPerWeek} a week)", "Safer streets: a few more people come out at night.", g => { g.S.SetFlag("nb_council", 2); g.S.SetFlag("nb_levy", 1); g.S.reputation += 1; }),
                    Opt("Oppose it", "No levy. The other landlords buy you a drink; the residents' group is less keen.", g => { g.S.SetFlag("nb_council", 2); g.S.awareness[(int)Seg.Locals] = Math.Min(1f, g.S.awareness[(int)Seg.Locals] + 0.02f); g.S.awareness[(int)Seg.Couples] = Math.Max(0.05f, g.S.awareness[(int)Seg.Couples] - 0.02f); }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "nb_petition", Title = "\"The street's lost its soul\"", Art = "phone", Weight = 6f, Once = true,
                Text = "The old regulars have started a petition: the street's all flat whites and boutique gyms now, and they feel priced out. They're asking whether you're still their local.",
                When = s => s.GetFlag("nb_petition") == 1,
                Options =
                {
                    Opt("Host a locals' night (£150)", "Old prices for one night a month, a raffle, the lot. The regulars stay; the street cools a little.", g => { g.Spend(150, "Locals' night"); g.S.SetFlag("nb_petition", 2); g.S.awareness[(int)Seg.Locals] = Math.Min(1f, g.S.awareness[(int)Seg.Locals] + 0.06f); g.S.gentrify = Math.Max(0, g.S.gentrify - 0.05f); }, Afford(150)),
                    Opt("Move with the times", "The new crowd spends more. The old one drifts away.", g => { g.S.SetFlag("nb_petition", 2); g.S.awareness[(int)Seg.Locals] = Math.Max(0.05f, g.S.awareness[(int)Seg.Locals] - 0.06f); g.S.awareness[(int)Seg.YoungPros] = Math.Min(1f, g.S.awareness[(int)Seg.YoungPros] + 0.03f); }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "burst_keg", Title = "Burst keg", Art = "keg", Weight = 0.8f,
                Format = g => $"A keg of {BurstName(g)} has split in the cellar. It's all over the floor.",
                When = s => s.day >= 4 && s.menu.Exists(m => m.onMenu && m.stock > 0 && Content.Drink(m.id).CaseSize == 88),
                Options =
                {
                    Opt("Order a replacement (£150)", "Back in stock tonight.", g => { g.Spend(150, "Replacement keg"); }, Afford(150)),
                    Opt("Do without", "It's off tonight. Mop and move on.", g => { var m = BurstEntry(g); if (m != null) m.stock = 0; }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "stag", Title = "Stag do", Art = "hen", Weight = 0.7f,
                Text = "A stag party of twelve, matching T-shirts and all, wants to make your bar their first stop tonight.",
                When = s => s.day >= 5 && s.DayOfWeek >= 3,
                Options =
                {
                    Opt("Welcome them", "Big spenders. Also big singers. Expect a rowdier night.", g => { g.S.SetFlag("hen_day", g.S.day + 1); g.S.SetFlag("stag", g.S.day + 1); }),
                    Opt("Politely decline", "A quieter night for your regulars.", g => g.S.reputation += 0.5f),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "scout", Title = "Location scout", Art = "film", Weight = 0.5f, Once = true,
                Text = "A TV drama wants to film a scene at your bar tomorrow morning. They'll be gone by opening.",
                When = s => s.reputation >= 25,
                Options =
                {
                    Opt("Roll camera", "£400, and the bar's on telly. They'll leave a bit of a mess.", g => { g.S.cash += 400; g.S.cleanliness = Math.Max(0, g.S.cleanliness - 12); g.S.reputation += 2; g.AddTagPublic("As Seen on TV"); }),
                    Opt("No thanks", "Peace and quiet.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "licensing", Title = "Licensing review", Art = "clipboard", Weight = 0.6f,
                Text = "The council is reviewing late licences in the area, and yours is on the list.",
                When = s => s.day >= 14,
                Options =
                {
                    Opt("Show them your policies", "If responsible service is on, you'll sail through. If not, a £400 fine.", g =>
                    {
                        if (g.S.responsibleService) g.S.reputation += 2;
                        else g.Spend(400, "Licensing fine");
                    }),
                    Opt("Hire a licensing consultant (£250)", "Expensive, but guaranteed to pass.", g => g.Spend(250, "Licensing consultant"), Afford(250)),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "romance", Title = "Behind-the-bar romance", Art = "heart", Weight = 0.5f,
                Format = g => { var p = Pair(g); return p == null ? "Love is in the air." : $"{p.Item1.name} and {p.Item2.name} have started seeing each other. Everyone knows. They think nobody knows."; },
                When = s => s.staff.Count >= 2,
                Options =
                {
                    Opt("Wish them well", "Morale up for both, for now.", g => { var p = Pair(g); if (p != null) { p.Item1.morale = Math.Min(100, p.Item1.morale + 10); p.Item2.morale = Math.Min(100, p.Item2.morale + 10); } }),
                    Opt("Keep it professional", "Different shifts where you can. A little grumbling.", g => { var p = Pair(g); if (p != null) { p.Item1.morale = Math.Max(0, p.Item1.morale - 5); p.Item2.morale = Math.Max(0, p.Item2.morale - 5); } }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "poach", Title = "Poaching attempt", Art = "rival", Weight = 0.6f,
                Format = g => { var m = Best(g); return m == null ? "A rival is sniffing around your staff." : $"The bar across town has offered {m.name} a job, and more money."; },
                When = s => s.staff.Count >= 2 && s.day >= 10,
                Options =
                {
                    Opt("Match it (+£15 a night)", "They stay, and they're touched you fought for them.", g => { var m = Best(g); if (m != null) { m.wage += 15; m.morale = Math.Min(100, m.morale + 12); } }),
                    Opt("Let them decide", "If they're happy here, they'll stay. If not...", g =>
                    {
                        var m = Best(g);
                        if (m != null && m.morale < 60) { g.S.staff.Remove(m); g.S.reputation -= 1; }
                        else if (m != null) m.morale = Math.Min(100, m.morale + 5);
                    }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "quiz_vote", Title = "Best Quiz in Town?", Art = "phone", Weight = 0.6f, Once = true,
                Text = "The local paper is running a reader vote for the best pub quiz in the city. You're on the shortlist.",
                When = s => s.GetFlag("quiz_hosted") >= 3,
                Options =
                {
                    Opt("Campaign for votes (£100)", "Posters, social posts, shameless begging. You'll probably win.", g => { g.Spend(100, "Quiz campaign"); g.AddTagPublic("Best Quiz in Town"); g.S.awareness[(int)Seg.Locals] += 0.05f; }, Afford(100)),
                    Opt("Let the quiz speak for itself", "If your quizzes have been hits, you'll win anyway.", g => { if (g.S.GetFlag("quiz_hits") >= 2) g.AddTagPublic("Best Quiz in Town"); }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "snow", Title = "Snow forecast", Art = "phone", Weight = 1.2f,
                Text = "Heavy snow is forecast for tonight. Most people will stay home.",
                When = s => s.Season == 1,
                Options =
                {
                    Opt("Snow night special (£60)", "Light the fire, post a cosy photo, mulled wine on the board. The locals will trudge in.", g => { g.Spend(60, "Snow night promo"); g.S.weather = "Storm"; g.S.socialPostBoost += 0.4f; g.S.awareness[(int)Seg.Locals] += 0.02f; }, Afford(60)),
                    Opt("Batten down the hatches", "A quiet night.", g => g.S.weather = "Storm"),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "heatwave", Title = "Heatwave", Art = "keg", Weight = 1.2f,
                Text = "It's going to be scorching tonight. Everyone will want something cold.",
                When = s => s.Season == 3,
                Options =
                {
                    Opt("Stock up on cold ones (£200)", "An extra keg of lager and one of cider.", g =>
                    {
                        g.Spend(200, "Heatwave stock");
                        g.S.weather = "Sunny";
                        foreach (var id in new[] { "lager", "cider" }) { var m = g.S.Menu(id); if (m != null) { m.onMenu = true; m.stock += 88; } }
                    }, Afford(200)),
                    Opt("Hope for the best", "Sunny and hot. Staff will tire fast.", g => g.S.weather = "Sunny"),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "ring", Title = "Lost and found", Art = "heart", Weight = 0.5f, Once = true,
                Text = "Your cleaner found a wedding ring under a booth. Someone, somewhere, is in a lot of trouble.",
                When = s => s.day >= 6,
                Options =
                {
                    Opt("Track down the owner", "A grateful couple and a lovely story in the local paper.", g => { g.S.reputation += 2.5f; g.S.awareness[(int)Seg.Couples] += 0.04f; }),
                    Opt("Put up a notice", "They'll find it eventually. Probably.", g => g.S.reputation += 0.5f),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "food_truck", Title = "Street-food van", Art = "keg", Weight = 0.5f, Once = true,
                Text = "A street-food van wants to park outside on Fridays and Saturdays. Hungry people are thirsty people.",
                When = s => s.day >= 10,
                Options =
                {
                    Opt("Let them park", "They pay you £50 a week, and weekends get busier.", g => g.S.SetFlag("food_truck", 1)),
                    Opt("No thanks", "Your bar, your rules.", g => { }),
                },
            });
            // ---- District cards (second venue, task X5) ----------------------------------------------
            Cards.Add(new CardDef
            {
                Id = "regatta", Title = "Harbour regatta", Art = "glass", Weight = 1.2f,
                Text = "The harbour regatta is on this weekend: boats, bunting and thousands of day-trippers on the quay. The organisers are after sponsors.",
                When = s => s.district == "harbour" && (s.Season == 2 || s.Season == 3) && s.day % 28 < 7,
                Options =
                {
                    Opt("Sponsor a boat (£800)", "Your name on a sail. Tourists and couples hear about you, and the town notices.", g =>
                    {
                        g.Spend(800, "Regatta sponsorship");
                        Aware(g.S, 6, 0.12f); Aware(g.S, 7, 0.08f);
                        g.S.reputation = Math.Min(100, g.S.reputation + 2);
                    }, g => g.S.cash < 800 ? "Not enough cash" : null),
                    Opt("Just make the most of it", "A chalkboard on the quay. It's free.", g => Aware(g.S, 6, 0.04f)),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "freshers_fair", Title = "Freshers' fair", Art = "clipboard", Weight = 1.4f,
                Text = "The students' union fair is next week. Every society, every club, and several thousand new students looking for a local.",
                When = s => s.district == "campus" && s.Season == 0 && s.day % 28 < 10,
                Options =
                {
                    Opt("Take a stall (£300)", "Free shots and a loyalty card. Students and creatives find out about you.", g =>
                    {
                        g.Spend(300, "Freshers' fair stall");
                        Aware(g.S, 0, 0.18f); Aware(g.S, 4, 0.08f);
                    }, g => g.S.cash < 300 ? "Not enough cash" : null),
                    Opt("Leave it to the chains", "They'll find you eventually.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "bonus_day", Title = "Bonus day", Art = "phone", Weight = 1.2f,
                Text = "It's bonus week in the City. The trading floors empty at five and everyone wants to be seen buying a round.",
                When = s => s.district == "financial" && s.Season == 1 && s.day % 28 < 10,
                Options =
                {
                    Opt("Champagne night (£600)", "Fizz on ice and a guest list. The after-work crowd and young professionals take note.", g =>
                    {
                        g.Spend(600, "Champagne night");
                        Aware(g.S, 5, 0.12f); Aware(g.S, 1, 0.1f);
                        g.S.reputation = Math.Min(100, g.S.reputation + 1);
                    }, g => g.S.cash < 600 ? "Not enough cash" : null),
                    Opt("Business as usual", "They'll come anyway. Probably.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "noise", Title = "Noise complaint", Art = "clipboard", Weight = 1.1f,
                Text = "The flat upstairs has complained about the music again. They've mentioned the council.",
                When = s => s.volume >= 70 && s.day >= 5,
                Options =
                {
                    Opt("Turn it down", "Volume to 50. Peace with the neighbours.", g => g.SetVolume(50)),
                    Opt("It's a bar", "Keep it loud. The council sends a warning letter and a £150 fine.", g => { g.Spend(150, "Noise fine"); g.S.reputation -= 1; }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "radio", Title = "On the radio", Art = "mic", Weight = 0.6f,
                Text = "Local radio wants you on the breakfast show to talk about the bar.",
                When = s => s.reputation >= 20,
                Options =
                {
                    Opt("Do the interview", "Everyone in town hears about you.", g => { for (int i = 0; i < g.S.awareness.Length; i++) g.S.awareness[i] += 0.025f; }),
                    Opt("Too early for me", "You need your sleep.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "beer_fest", Title = "Beer festival", Art = "keg", Weight = 0.5f,
                Text = "The city beer festival has offered you a stall this weekend.",
                When = s => s.day >= 12,
                Options =
                {
                    Opt("Take a stall (£150)", "Craft fans and creatives get to know you.", g => { g.Spend(150, "Beer festival stall"); g.S.awareness[(int)Seg.Creatives] += 0.05f; g.S.awareness[(int)Seg.Tourists] += 0.04f; g.S.reputation += 1; }, Afford(150)),
                    Opt("Skip it", "Not this year.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "student_union", Title = "Student union deal", Art = "phone", Weight = 0.6f, Once = true,
                Text = "The student union wants to list you as a 'partner bar' in their freshers' guide.",
                When = s => s.Season == 0 || s.day >= 20,
                Options =
                {
                    Opt("Sign up", "Students hear about you. Expect them to want the cheap stuff.", g => g.S.awareness[(int)Seg.Students] += 0.1f),
                    Opt("Not our crowd", "Keep it grown-up.", g => g.S.awareness[(int)Seg.YoungPros] += 0.02f),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "mystery_shopper", Title = "Mystery shopper", Art = "glass", Weight = 0.6f,
                Text = "Word is the brewery is sending a mystery shopper to check how their beer is kept.",
                When = s => s.day >= 7,
                Options =
                {
                    Opt("Clean the lines now (£40)", "Perfect pints. They'll be impressed.", g => { g.Spend(40, "Line clean"); g.S.lineQuality = 100; g.S.reputation += 1; }, Afford(40)),
                    Opt("Leave it", "If your lines are clean, no harm done.", g => { if (g.S.lineQuality >= 70) g.S.reputation += 1; else g.S.reputation -= 1; }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "awards", Title = "The City Bar Awards", Art = "critic", Weight = 50f,
                Format = g => $"An embossed invitation: {g.S.barName} has been shortlisted for Bar of the Year. The judges have been in, incognito, all season. The ceremony is tonight.",
                // The ceremony is once a year, in the last week of summer.
                When = s => Goals.Career.Count > s.goalIndex && Goals.Career[s.goalIndex].Text.Contains("Bar of the Year") && s.mode == 0
                            && s.Season == 3 && s.day % 28 >= 21 && (s.GetFlag("awards_tried") == 0 || s.day - s.GetFlag("awards_tried") >= 28),
                Options =
                {
                    Opt("Put on your best shirt and go", "The judges' verdict is based on your whole season: rating, reputation, how happy people have been, and what they say about you.", g =>
                    {
                        g.S.SetFlag("awards_tried", g.S.day);
                        int score = AwardsScore(g.S);
                        g.S.SetFlag("awards_score", score);
                        if (score >= Rivals.AwardsNeeded(g.S))
                        {
                            g.S.SetFlag("bar_of_year", 1);
                            if (g.S.venues > 1) g.S.SetFlag("bar_of_year_2", 1);
                            g.S.cash += 5000;
                            g.S.reputation = Math.Min(100, g.S.reputation + 8);
                            g.AddTagPublic("Bar of the Year");
                            if (!g.S.unlockedItems.Contains("award_trophy")) g.S.unlockedItems.Add("award_trophy");
                            g.TryAutoPlace("award_trophy");
                        }
                        else
                        {
                            g.S.reputation = Math.Min(100, g.S.reputation + 2);
                            g.AddTagPublic("Bar of the Year Nominee");
                        }
                    }),
                    Opt("Not this year", "Stay behind the bar. There's always next summer.", g => g.S.SetFlag("awards_tried", g.S.day)),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "bailiff", Title = "Final demand", Art = "letter", Weight = 0, When = s => false,
                Format = g => $"A letter in red ink. You're £{-g.S.cash:#,0} overdrawn and the bank wants it back. Get above £0 by {Content.DayNames[Math.Max(0, g.FinalDemandDeadline) % 7]} ({g.FinalDemandDays} days), or the bailiffs take the keys.",
                Options =
                {
                    Opt("Sell something", "Sell your most valuable piece (never the last bar counter or the toilets) for cash today.", g =>
                    {
                        var it = g.BestToSell();
                        if (it != null) { g.S.cash += g.SellValue(it); g.S.items.Remove(it); } // not undoable
                    }, g => g.BestToSell() == null ? "Nothing left worth selling" : null),
                    Opt("Second loan", "£2,000 now, £3,000 to repay at £110 a night. Expensive, but it buys time.", g => g.TakeSecondLoan(), g => g.SecondLoanBlocker()),
                    Opt("Tough it out", "Trust the takings. Cut costs, fill the room and hope.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "residency", Title = "A residency offer", Art = "mic", Weight = 0, When = s => false,
                Format = g => $"{g.S.residencyOffer.name} loved your crowd. They'd like a weekly residency every {Content.DayNames[Math.Max(0, g.S.residencyOfferDay)]}, for their usual £{g.S.residencyOffer.fee} a night. Their following grows every time it goes well.",
                Options =
                {
                    Opt("Make it a weekly fixture", "Booked automatically every week. End it any time from the Events tab.", g =>
                    {
                        var o = g.S.residencyOffer;
                        g.S.residencyAct = new Act { uid = g.S.nextUid++, kind = o.kind, name = o.name, style = o.style, fee = o.fee, quality = o.quality, reliability = o.reliability, following = o.following, volatility = o.volatility };
                        g.S.residencyDay = g.S.residencyOfferDay;
                        g.BookResidency();
                    }),
                    Opt("Not right now", "Maybe another time.", g => { }),
                },
            });
            Cards.Add(new CardDef
            {
                Id = "busker", Title = "The busker", Art = "guitar", Weight = 0.8f,
                Text = "A genuinely talented busker asks if she can play a few songs in the corner tonight, just for tips.",
                When = s => s.day >= 2,
                Options =
                {
                    Opt("Let her play", "Everyone's a bit happier tonight.", g => g.S.SetFlag("busker", g.S.day + 1)),
                    Opt("Not tonight", "Keep your usual music.", g => { }),
                },
            });
        }

        // Helpers for the K7 cards. Deterministic, so a card's text and effect agree.
        static MenuEntry BurstEntry(Game g) => g.S.menu.Find(m => m.onMenu && m.stock > 0 && Content.Drink(m.id).CaseSize == 88);
        static string BurstName(Game g) { var m = BurstEntry(g); return m != null ? Content.Drink(m.id).Name : "beer"; }
        static Tuple<StaffMember, StaffMember> Pair(Game g) => g.S.staff.Count >= 2 ? Tuple.Create(g.S.staff[0], g.S.staff[1]) : null;
        static StaffMember Best(Game g)
        {
            StaffMember best = null;
            foreach (var m in g.S.staff) if (best == null || m.speed + m.charm + m.skill > best.speed + best.charm + best.skill) best = m;
            return best;
        }

        public static int KindsHosted(GameState s)
        {
            int n = 0;
            for (int k = 0; k < EventKinds.Count; k++) if (s.GetFlag(EventKinds.FlagKey[k] + "_hosted") > 0) n++;
            return n;
        }

        // ---- Bar of the Year (task P2) ----
        public const int AwardsWinScore = 126;

        /// The judges' score for the season so far: rating, reputation, recent satisfaction and good reputation tags.
        public static int AwardsScore(GameState s)
        {
            float sat = 0; int n = 0;
            for (int i = s.history.Count - 1; i >= 0 && n < 28; i--, n++) sat += s.history[i].satisfaction;
            sat = n > 0 ? sat / n : 50;
            int goodTags = 0; foreach (var t in s.tags) if (!Economy.IsBadTag(t)) goodTags++;
            int badTags = s.tags.Count - goodTags;
            return (int)Math.Round(s.rating * 14 + s.reputation * 0.4f + sat * 0.45f + goodTags * 2 - badTags * 4);
        }

        public static void Roll(Game g, Rng r)
        {
            var s = g.S;
            // A card most mornings early on; fewer once the bar's established, so a long career doesn't feel like re-runs.
            if (s.day < 2 || !r.Chance(s.day < 56 ? 0.5 : 0.35)) return;
            var options = new List<CardDef>();
            var weights = new List<float>();
            foreach (var c in Cards)
            {
                if (c.When != null && !c.When(s)) continue;
                if (c.Once && s.cardHistory.Contains(c.Id)) continue;
                int lastIdx = s.cardHistory.LastIndexOf(c.Id);
                if (lastIdx >= 0 && s.cardHistory.Count - lastIdx < 10) continue; // not too often
                // Variety over a long career (task Z5): the more often a card has come up, the less likely it is.
                int seen = 0; foreach (var h in s.cardHistory) if (h == c.Id) seen++;
                options.Add(c); weights.Add(c.Weight / (1f + 0.35f * seen));
            }
            int i = r.WeightedIndex(weights);
            if (i < 0) return;
            s.pendingCard = options[i].Id;
            if (options[i].Id == "raise") s.SetFlag("card_staff", s.staff[r.Range(0, s.staff.Count)].uid);
        }
    }

    public sealed class GoalDef
    {
        public string Text, Mentor;
        public int Reward;
        public Func<Game, bool> Done;
    }

    public static class Goals
    {
        public static readonly List<GoalDef> Career = new List<GoalDef>
        {
            new GoalDef { Text = "Open the doors for your first night", Reward = 0, Done = g => g.S.history.Count >= 1,
                Mentor = "You did it, love. First night under your belt. Read the report, it tells you what people thought." },
            new GoalDef { Text = "Take £400 at the bar in a single night", Reward = 200, Done = g => g.S.history.Exists(h => h.takings >= 400),
                Mentor = "Four hundred quid through the till! Now keep an eye on your stock, running dry is the worst." },
            new GoalDef { Text = "Hire a second member of staff", Reward = 200, Done = g => g.S.staff.Count >= 2,
                Mentor = "Good. You can't do it all yourself. Floor staff keep the place clean, bartenders keep the queue down." },
            new GoalDef { Text = "Host a Pub Quiz", Reward = 300, Done = g => g.S.GetFlag("quiz_hosted") > 0,
                Mentor = "Quiz night! Nothing builds a crowd of regulars like a weekly quiz." },
            new GoalDef { Text = "Reach a 3.5★ BarHopper rating (10+ reviews)", Reward = 400, Done = g => g.S.rating >= 3.5f && g.S.reviewCount >= 10,
                Mentor = "Three and a half stars. People are starting to talk about you, in a good way." },
            new GoalDef { Text = "Build a stage and host a Comedy Night", Reward = 500, Done = g => g.S.GetFlag("comedy_hosted") > 0,
                Mentor = "Comedy's a gamble. Some nights they bomb. But when it lands, the whole city hears about it." },
            new GoalDef { Text = "Get a bar theme recognised (see the Vibe panel)", Reward = 500, Done = g => g.V != null && g.V.ActiveTheme != null,
                Mentor = "Now it feels like a proper place with its own identity. Customers who love that style will seek you out." },
            new GoalDef { Text = "Serve 100 customers in one night", Reward = 600, Done = g => g.S.history.Exists(h => h.customers >= 100),
                Mentor = "A hundred people through the door! You'll want more bar staff and seats if this keeps up." },
            new GoalDef { Text = "Earn the loyalty of 6 regulars", Reward = 600, Done = g => g.S.regulars.Count >= 6,
                Mentor = "Regulars are the heart of a bar. Look after them and they'll look after you." },
            new GoalDef { Text = "Build up £10,000 in the bank", Reward = 1000, Done = g => g.S.cash >= 10000,
                Mentor = "Act One complete, my love. You survived the dream. I always knew you would. Keep going, the city's yours." },
            // ---- Act 2: Making a Name (build brief 8.2)
            new GoalDef { Text = "Act 2: land a weekly residency (a hit comedy or open mic night)", Reward = 800, Done = g => g.S.residencyDay >= 0,
                Mentor = "A regular night with a regular crowd. That's how a bar becomes an institution." },
            new GoalDef { Text = "Act 2: earn a Stained Oak plinth (reputation 40)", Reward = 800, Done = g => g.S.reputation >= 40,
                Mentor = "Look at that base! People are starting to think of this place as somewhere special." },
            new GoalDef { Text = "Act 2: knock through into the unit next door", Reward = 1500, Done = g => g.S.gridW > 16,
                Mentor = "More room, more trade, more trouble. I wouldn't have it any other way." },
            new GoalDef { Text = "Act 2: host three different kinds of event night", Reward = 800, Done = g => Director.KindsHosted(g.S) >= 3,
                Mentor = "Quiz one night, a band the next. Give people a reason to come back on a Tuesday." },
            new GoalDef { Text = "Act 2: earn 16 regulars", Reward = 1000, Done = g => g.S.regulars.Count >= 16,
                Mentor = "Sixteen regulars. That's a darts team, a quiz team and a few strays. Lovely." },
            new GoalDef { Text = "Act 2: build up £20,000 in the bank", Reward = 1500, Done = g => g.S.cash >= 20000,
                Mentor = "Twenty thousand. You could buy a new van with that. Don't. Buy a better glass washer." },
            new GoalDef { Text = "Act 2: reach a Walnut plinth (reputation 65) and a 4.3★ rating", Reward = 2500, Done = g => g.S.reputation >= 65 && g.S.rating >= 4.3f,
                Mentor = "Act Two complete. You've made a name for yourself. Bar of the Year next? I'd bet on it." },
            // ---- Act 3: Bar of the Year (task P2)
            new GoalDef { Text = "Act 3: a viral hit with an event night", Reward = 1500, Done = g => EventKinds.ViralTag.Any(t => g.S.tags.Contains(t)),
                Mentor = "Half the city's seen the clips. The other half will by Friday." },
            new GoalDef { Text = "Act 3: 25 regulars", Reward = 1500, Done = g => g.S.regulars.Count >= 25,
                Mentor = "Twenty-five regulars. They've started calling it 'ours', not 'yours'. Take that as a compliment." },
            new GoalDef { Text = "Act 3: make £5,000 profit in a single week", Reward = 2000, Done = g => Economy.LastWeek(g.S).Profit >= 5000,
                Mentor = "Five grand in a week. My accountant would have wept." },
            new GoalDef { Text = "Act 3: earn a Marble plinth (reputation 80)", Reward = 2500, Done = g => g.S.reputation >= 80,
                Mentor = "Marble. Who'd have thought it, from this old place." },
            new GoalDef { Text = "Act 3: a 4.5★ BarHopper rating (60+ reviews)", Reward = 2500, Done = g => g.S.rating >= 4.5f && g.S.reviewCount >= 60,
                Mentor = "Four and a half stars. The judges will have noticed. Keep your eye on the post." },
            new GoalDef { Text = "Act 3: win Bar of the Year at the city awards", Reward = 5000, Done = g => g.S.GetFlag("bar_of_year") > 0,
                Mentor = "Bar of the Year. I'm not crying, you're crying. Thirty years I ran this place and never got close. You did it, love." },
            // ---- Act 4: a second bar (task Y1). Ends with Bar of the Year again, for the new place.
            new GoalDef { Text = "Act 4: open a second bar (Money tab)", Reward = 0, Done = g => g.S.venues > 1,
                Mentor = "A second bar! Your manager's got the old place. Now, this lot round here don't know you from Adam. Win them over." },
            new GoalDef { Text = "Act 4: 15 regulars at your new bar", Reward = 1500, Done = g => g.S.venues > 1 && g.S.regulars.Count >= 15,
                Mentor = "Regulars already. That's the moment a bar stops being new and starts being somewhere." },
            new GoalDef { Text = "Act 4: reach reputation 50 at your new bar", Reward = 2000, Done = g => g.S.venues > 1 && g.S.reputation >= 50,
                Mentor = "Half the city knows both your bars now. Not bad for someone who quit the day job." },
            new GoalDef { Text = "Act 4: make £8,000 in a week across both bars", Reward = 2500, Done = g => g.S.venues > 1 && Economy.LastWeek(g.S).Profit + g.S.managedIncome >= 8000,
                Mentor = "Eight grand in a week. You're not running a bar anymore, love, you're running a business." },
            new GoalDef { Text = "Act 4: win Bar of the Year again, with your new bar", Reward = 5000, Done = g => g.S.GetFlag("bar_of_year_2") > 0,
                Mentor = "Twice! With two different bars! I'll have to tell the whole Docklands. Pour us one, would you?" },
        };
    }

    public static class Mentor
    {
        public const string Name = "Maggie";

        public static readonly Dictionary<string, string> Tips = new Dictionary<string, string>
        {
            { "welcome", "Welcome to The Crooked Anchor! I ran this place for thirty years before you bought the lease. It's tired, but it's got good bones. Let's get you open." },
            { "prep", "This is Prep time. The clock's stopped, so take as long as you like. Build, set the menu, sort staff, then hit OPEN DOORS when you're ready." },
            { "service", "Doors are open! Customers come in, queue at the bar and find a seat. Tap spills and rowdy customers to deal with them. Use the buttons at the bottom if things get busy." },
            { "report", "Here's how the night went. Reviews tell you what to fix: slow service, prices, dirty tables, the lot." },
            { "vibe", "Everything you put in here changes the Vibe. Different crowds like different things. Students like it lively and cheap; young professionals want it polished and modern. Match the crowd you want." },
            { "stock", "Keep an eye on stock. A keg's about 88 pints. If you run out mid-service, people get grumpy. Use Restock All if you can't be bothered with the maths." },
            { "events", "Book a Pub Quiz or a Comedy Night from the Events tab. Promote it for a bigger crowd. Comedy needs a stage." },
            { "staff", "One bartender can manage about 30 drinks an hour. If queues are long, hire more. Floor staff collect glasses and mop spills." },
            { "cash", "Cash is getting low. Watch your wages and stock spending. Rent's due every Sunday night." },
            { "card", "Every so often something happens: an opportunity, a problem, or a dog. Choose wisely." },
            { "full_house", "Turning people away? That's a nice problem. When you're full most nights, put your prices up a touch. The ones who get in won't mind, and you'll take more for less work." },
            { "prestige", "You've money in the bank and a name in the city. Have a look at the bottom of the Build tab: a kitchen, a rooftop, even your own brewery. Mind the running costs." },
            // New features (task X4)
            { "garden", "There's a scruffy yard out the back. Put a beer garden in from the Build tab: more room, and a goldmine on a sunny summer evening. Rain empties it, and in winter you'll want heaters." },
            { "second_bar", "You've built something special here. If you fancy it, the Money tab lets you hand this place to a manager and open a second bar somewhere new. Big step. Think about which crowd you want." },
            { "new_district", "New room, new crowd. Have a look at the Vibe tab: this part of town doesn't drink like the old place. Your manager will send money over every Sunday, so don't panic about the first few weeks." },
            // First visit to each tab (task U1)
            { "tab_build", "This is where you change the place. Tap an item, then tap the floor. Everything you add shifts the Vibe, and some things only unlock as your reputation grows." },
            { "tab_vibe", "The Vibe tab tells you who'll love your bar. Match a crowd, or build towards a theme: get one recognised and the right people will seek you out. The reputation track shows what unlocks next." },
            { "tab_drinks", "Red prices are above normal, blue are bargains. Restock all orders what actually sells. And the Cocktail Lab up top lets you invent your own signature drinks." },
            { "tab_staff", "Bartenders serve, floor staff tidy, door security keeps the peace and cleaners work after closing. Give people a night off on the rota or they'll burn out." },
            { "tab_events", "Events bring in crowds and build regulars. Check Coming up for special nights: a quiz in freshers' week, the big match on a tournament night." },
            { "tab_promote", "Awareness is how many people in each crowd know you exist. A social post is free once a day. Flyers and ads cost money but reach further." },
            { "tab_money", "Rent is due on Sunday nights and goes up as you get better known. Keep a cushion in the bank: it's the quiet Mondays that catch you out." },
            { "tab_reviews", "BarHopper reviews come from real customers' nights. If three people mention sticky tables, you've got sticky tables." },
            { "calendar", "It's a special night tonight. Check the feed and the Events tab: the calendar changes who comes in and what they drink." },
        };
    }
}
