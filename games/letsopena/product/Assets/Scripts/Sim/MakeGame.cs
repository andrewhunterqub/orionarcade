using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Make.Sim
{
    public enum Phase { Prep, Open, Report }

    /// Let's Make A Product! (DESIGN.md, build step P1): a product design studio on the series engine. The shared
    /// PremisesGame does the studio (building, staff, wages, weather, reviews, goals, events, trophies, scenarios,
    /// seasons, wear); this adds the project pipeline: Orion's seven stages, evidence, gates and hidden risk cards.
    public sealed class MakeGame : PremisesGame
    {
        static MakeGame() { MakePack.Ensure(); }

        public MakeState S;
        public Phase Phase;
        public float Minute;
        public DayRecord LastDay;
        /// What happened since the last look (risks found or surfacing, gates, hand-overs), for the HUD to show.
        public readonly List<string> News = new List<string>();

        public const float Rent = 40f;                              // the spare room
        public const float DayStart = 9 * 60, DayEnd = 17.5f * 60;
        public const int Founder = 1;                               // your own staff uid

        public MakeGame(MakeState s) : base(s)
        {
            S = s;
            if (S.offers.Count == 0) Offers();
            if (S.applicants.Count == 0) Applicants();
            // Saves from before products had stats (build step P2): give them an average start.
            foreach (var p in S.projects) if (p.stats == null || p.stats.Length != Stat.Count || Array.TrueForAll(p.stats, x => x == 0)) { p.stats = new float[Stat.Count]; for (int i = 0; i < Stat.Count; i++) p.stats[i] = 35; }
        }

        // ---- This game's side of the shared rules (engine PremisesGame) ----
        public override IList<Goal> Goals => GoalList;
        public static readonly List<Goal> GoalList = new List<Goal>
        {
            Goal.Of<MakeGame>("Finish your first client job", 0, g => g.S.delivered >= 1),
            Goal.Of<MakeGame>("Hire your first team member", 300, g => g.S.staff.Count >= 2),
            Goal.Of<MakeGame>("Earn £3,000 in fees", 400, g => g.S.feesTotal >= 3000),
            Goal.Of<MakeGame>("Hand over a job with no hidden risks left in it", 600, g => g.S.deliveredClean >= 1),
            Goal.Of<MakeGame>("Reach a reputation of 20, when clients start offering full development", 800, g => g.S.reputation >= 20),
            Goal.Of<MakeGame>("Deliver a full development project, idea to launch", 1500, g => g.S.tags.Contains("full-delivered")),
            Goal.Of<MakeGame>("Have a client's product become a hit (sell 40% over its forecast)", 700, g => g.S.hits >= 1),
            Goal.Of<MakeGame>("Launch a product of your own", 1000, g => g.S.launched >= 1),
            Goal.Of<MakeGame>("Put an upgrade into one of your own products", 800, g => g.S.tags.Contains("own-upgrade")),
            Goal.Of<MakeGame>("Try five different hands-on activities", 500, g => g.S.played.Count >= 5),
            Goal.Of<MakeGame>("Make £10,000 profit from your own products", 2000, g => g.S.sales.Exists(x => x.own) && SumOwnProfit(g.S) >= 10000),
        };
        protected override IEnumerable<Trophy> GameTrophies => new[]
        {
            new Trophy("clean", "Nothing hidden", "Hand over five jobs with no hidden risks left in them.", g => ((MakeGame)g).S.deliveredClean >= 5),
            new Trophy("idea-to-launch", "Idea to launch", "Deliver a full development project.", g => ((MakeGame)g).S.tags.Contains("full-delivered")),
            new Trophy("every-trade", "Every trade", "Try every hands-on activity, from interviews to freight.", g => ((MakeGame)g).S.played.Count >= MakeContent.MiniGames.Count),
            new Trophy("own-hit", "Our own hit", "Have one of your own products become a hit.", g => ((MakeGame)g).S.ownHits >= 1),
            new Trophy("hit-maker", "Hit maker", "Have three clients' products become hits.", g => ((MakeGame)g).S.hits >= 3),
        };
        static float SumOwnProfit(MakeState s) { float t = 0; foreach (var x in s.sales) if (x.own) t += x.profit; return t; }
        public float OwnProfit => SumOwnProfit(S);
        public override bool IsOpen => Phase == Phase.Open;
        public override bool InReport => Phase == Phase.Report;
        protected override string BuildBlocked => Phase == Phase.Open ? "Wait until the end of the day" : null;
        protected override int[] ApplicantRoles => new[] { Roles.Designer, Roles.Engineer, Roles.Engineer, Roles.Prototyper, Roles.Researcher, Roles.Tester, Roles.Manufacturing, Roles.Marketer };
        protected override uint Uniform => 0x3E5E9A;   // Orion indigo
        protected override float WageBase => 45f;
        protected override float WageStep => 3f;
        /// One desk per person, and only as many people as the premises hold.
        public static readonly int[] PremisesHold = { 3, 6, 12 };
        public static readonly string[] PremisesName = { "the spare room", "a small studio", "a studio with a workshop" };
        public int RoomFor => PremisesHold[Math.Max(0, Math.Min(PremisesHold.Length - 1, S.premises))];
        protected override int MaxStaff => Math.Min(RoomFor, S.items.FindAll(i => i.id == "desk").Count);
        protected override string TooManyStaff => S.staff.Count >= RoomFor ? $"There's no room for anyone else in {PremisesName[S.premises]}" : "Everyone needs a desk: build another one first (Build, Desks)";
        protected override string CantSell(PlacedItem it) => it.id == "desk" && S.items.FindAll(i => i.id == "desk").Count <= S.staff.Count ? "Someone's working at that desk" : null;
        protected override string CantFire(StaffMember m) => m.uid == Founder ? "That's you" : null;

        // Hands-on (the shared timing bar): put in a focused hour on whichever project is furthest behind.
        public override int AssistWaiting => Phase == Phase.Open ? S.projects.FindAll(p => !p.done && !p.atGate && p.team.Count > 0).Count : 0;
        public override string AssistText => "{0} projects on the go. Put in a focused hour?";
        public override string AssistHow => "Press Focus (or P) when the marker is over the green.";
        public override string AssistButton => "Focus";
        public override string Assist(float quality)
        {
            Project behind = null;
            foreach (var p in S.projects) if (!p.done && !p.atGate && p.team.Count > 0 && (behind == null || p.Evidence < behind.Evidence)) behind = p;
            if (behind == null) return null;
            if (quality < 0.35f) return "You got distracted. Not much done.";
            behind.work += 0.6f * quality;
            behind.quality = Math.Min(100, behind.quality + 2 * quality);
            Grow(behind, 0.6f * quality, 0.8f);
            return quality >= 0.8f ? $"A really good hour on the {behind.product}." : $"An hour on the {behind.product}.";
        }

        // =====================================================================================
        //  A new career: a spare room, two desks, you, and a first small job
        // =====================================================================================

        public static MakeGame NewCareer(ulong seed, int difficulty = 1)
        {
            var s = new MakeState { seed = seed, difficulty = difficulty, cash = difficulty == 0 ? 4000 : difficulty == 2 ? 2000 : 3000, rating = 3f, reputation = 2, gridW = 8, gridH = 7, doorX = 3, floor = "boards", wall = "white" };
            void Put(string id, int x, int y, int rot = 0) => s.items.Add(new PlacedItem { uid = s.nextUid++, id = id, x = x, y = y, rot = rot });
            Put("desk", 1, 5, 0);
            Put("desk", 4, 5, 0);
            Put("shelf", 7, 6, 0);
            Put("plant", 0, 6, 0);
            Put("lamp", 7, 0, 0);
            var g = new MakeGame(s);
            var you = g.MakeStaff(Roles.Designer, 11);
            you.uid = Founder; s.nextUid = Math.Max(s.nextUid, Founder + 1);
            you.name = "You"; you.wage = 0;     // you're paid out of the profits
            s.staff.Add(you);
            g.NewWeather();
            // The first job: a small product review, already agreed, with you on it.
            var first = new Brief { engagement = "review", client = MakeContent.ClientName(g.R), family = "simple", segment = "youngpro", product = "phone stand", fee = 0, days = 10 };
            first.fee = Fee(first);
            s.offers.Insert(0, first);
            var p = g.Accept(0);
            g.Assign(Founder, p.id);
            return g;
        }

        // =====================================================================================
        //  Client briefs
        // =====================================================================================

        static float Need(string engagement, string family)
        {
            var e = MakeContent.Engagement(engagement); var f = MakeContent.Family(family);
            float need = 0;
            for (int st = (int)e.From; st <= (int)e.To; st++) need += MakeContent.Stages[st].Work * f.Complexity;
            return need * e.WorkScale;
        }
        static float Fee(Brief b) => (float)Math.Round(MakeContent.Engagement(b.engagement).FeePerDay * Need(b.engagement, b.family) / 10f) * 10f;

        /// A fresh set of briefs (each Monday, or when there are none left).
        void Offers()
        {
            S.offers.Clear();
            var engagements = MakeContent.Engagements.FindAll(e => e.MinRep <= S.reputation);
            var families = MakeContent.Families.FindAll(f => f.UnlockRep <= S.reputation && (f.Needs == null || Has(f.Needs)));
            for (int i = 0; i < 3; i++)
            {
                var e = engagements[R.Range(0, engagements.Count)];
                var f = families[R.Range(0, families.Count)];
                var b = new Brief { engagement = e.Id, client = MakeContent.ClientName(R), family = f.Id, segment = f.Markets[R.Range(0, f.Markets.Length)], product = f.Products[R.Range(0, f.Products.Length)] };
                b.fee = Fee(b);
                b.days = (int)Math.Ceiling(Need(e.Id, f.Id) * 2.2f) + 5;   // one suitable person manages about 0.6 person-days of progress a day
                S.offers.Add(b);
            }
            // A past client back with an upgrade to a product you worked on (DESIGN.md 9a): it replaces one brief.
            if (S.reputation >= 8)
            {
                var past = S.sales.FindAll(x => !x.own && x.weeks >= 4 && !S.offers.Exists(o => o.upgradeOf == x.project) && !S.projects.Exists(p => !p.done && p.upgradeOf == x.project));
                if (past.Count > 0 && R.Chance(0.6))
                {
                    var x = past[R.Range(0, past.Count)];
                    var up = MakeContent.Upgrades[R.Range(0, MakeContent.Upgrades.Count)];
                    var b = new Brief { engagement = up.Id, client = x.client, family = x.family, segment = x.segment, product = x.product, upgradeOf = x.project };
                    b.fee = Fee(b);
                    b.days = (int)Math.Ceiling(Need(up.Id, x.family) * 2.2f) + 5;
                    S.offers[R.Range(0, S.offers.Count)] = b;
                }
            }
        }

        public int ActiveProjects => S.projects.FindAll(p => !p.done).Count;
        public int MaxProjects => S.staff.Count + 1;

        /// Takes on brief i. Returns the new project (or null if it can't be taken on).
        public Project Accept(int i)
        {
            if (i < 0 || i >= S.offers.Count || ActiveProjects >= MaxProjects) return null;
            var b = S.offers[i];
            var e = MakeContent.Engagement(b.engagement);
            var p = new Project { id = S.nextProject++, engagement = b.engagement, client = b.client, product = b.product, family = b.family, segment = b.segment, from = (int)e.From, to = (int)e.To, fee = b.fee, startDay = S.day, dueDay = S.day + b.days, upgradeOf = b.upgradeOf, scale = e.WorkScale };
            S.offers.RemoveAt(i);
            S.projects.Add(p);
            // What the product's like when it reaches you: a blank page for a full development, the client's own
            // earlier work otherwise.
            for (int k = 0; k < Stat.Count; k++) p.stats[k] = e.Id == "full" ? 15 : 30 + R.Range(0, 20);
            var before = S.projects.Find(x => x.id == b.upgradeOf);
            if (before != null) p.stats = (float[])before.stats.Clone();      // an upgrade starts from the product as it is
            // The client's own earlier work may have left problems in it, waiting to be found (or not).
            var earlier = MakeContent.Risks.FindAll(r => (int)r.From < p.from && r.Surfaces >= p.from);
            for (int k = 0; k < e.Inherited && earlier.Count > 0; k++)
            {
                var r = earlier[R.Range(0, earlier.Count)]; earlier.Remove(r);
                p.risks.Add(new RiskCard { id = r.Id, made = (int)r.From, inherited = true });
            }
            Enter(p, p.from);
            return p;
        }

        public string AcceptBrief(int i) => ActiveProjects >= MaxProjects ? "You've got as many projects as you can staff" : Accept(i) == null ? "That brief's gone" : null;

        /// Puts a person on a project (projectId 0 takes them off everything).
        public string Assign(int staffUid, int projectId)
        {
            if (S.Staff(staffUid) == null) return "Gone";
            foreach (var p in S.projects) p.team.Remove(staffUid);
            if (projectId == 0) return null;
            var proj = S.projects.Find(p => p.id == projectId && !p.done);
            if (proj == null) return "That project's finished";
            proj.team.Add(staffUid);
            return null;
        }

        // =====================================================================================
        //  The stages: entering, working, gates, moving on
        // =====================================================================================

        public float Complexity(Project p) => MakeContent.Family(p.family).Complexity;

        void Enter(Project p, int stage)
        {
            p.stage = stage; p.work = 0; p.atGate = false;
            p.need = MakeContent.Stages[stage].Work * Complexity(p) * p.scale;
            // Hidden risks that turn up in this stage do so now, and they've grown since they were made.
            foreach (var r in p.risks)
                if (!r.found && !r.surfaced && MakeContent.Risk(r.id).Surfaces == stage) Surface(p, r, stage);
        }

        /// How much dearer a risk is when it surfaces: doubling for every stage after the one that should have caught it.
        public static float Escalation(RiskCard r, int at) => (float)Math.Pow(2, Math.Max(0, at - (r.made + 1)));

        float _pendingCost;

        /// A hidden risk turns up. On a client's job the client pays for re-cut tools and re-tests (it's their product);
        /// what it costs the studio is the extra days, the quality of the work and, if it was the studio's own shortcut,
        /// reputation. (On the studio's own products, build step P4, the money is the studio's too.)
        void Surface(Project p, RiskCard r, int at)
        {
            var d = MakeContent.Risk(r.id);
            float x = Escalation(r, at), days = d.Days * (float)Math.Sqrt(x);
            r.surfaced = true; p.surfaced++;
            p.need += days;
            p.quality = Math.Max(0, p.quality - (r.inherited ? 2 : 6));
            if (p.own)
            {
                // Your product, your bill.
                float cost = CostOf(r, at);
                _pendingCost += cost;
                News.Add($"{p.product}: {d.Surfaced} ({days:0} more days, and it's costing you {Money(cost)})");
                return;
            }
            if (!r.inherited) S.reputation = Math.Max(0, S.reputation - Math.Min(6, x));
            News.Add($"{p.product}: {d.Surfaced} ({days:0} more days" + (r.inherited ? ", from before you started)" : ", and the client's paying for it)"));
        }

        /// What a surfaced risk costs whoever owns the product (the client, for now): it doubles for every stage it was missed.
        public static float CostOf(RiskCard r, int at) => MakeContent.Risk(r.id).Cost * Escalation(r, at);

        /// Moves a project past its gate. Any missing evidence is left in the product as hidden risks.
        public string MoveOn(int projectId)
        {
            var p = S.projects.Find(x => x.id == projectId);
            if (p == null || p.done) return "That project's finished";
            if (Phase == Phase.Open) return "Wait until the end of the day";
            if (p.own && p.stage >= p.to && S.cash - _pendingStock < OwnCost(p)) return p.upgradeOf > 0 ? $"Putting it in needs {Money(OwnCost(p))} for new tooling" : $"Launching needs {Money(OwnCost(p))} for the tooling and the first stock";
            float gap = 1f - p.Evidence;
            if (gap > 0.01f)
            {
                var pool = MakeContent.Risks.FindAll(r => (int)r.From == p.stage);
                int n = (int)Math.Floor(gap * 2.2f * Math.Sqrt(Complexity(p)) + R.NextF());
                for (int k = 0; k < n && pool.Count > 0; k++)
                {
                    var r = pool[R.Range(0, pool.Count)]; pool.Remove(r);
                    p.risks.Add(new RiskCard { id = r.Id, made = p.stage });
                }
            }
            Pay(p, StageShare(p, p.stage));
            if (p.stage >= p.to) { if (p.own && p.upgradeOf > 0) RunningChange(p); else if (p.own) LaunchOwn(p); else Deliver(p); }
            else Enter(p, p.stage + 1);
            return null;
        }

        /// The part of the fee for one stage (in proportion to its work).
        float StageShare(Project p, int stage)
        {
            float total = 0; for (int s = p.from; s <= p.to; s++) total += MakeContent.Stages[s].Work;
            return p.fee * MakeContent.Stages[stage].Work / total;
        }

        float _pendingFees;
        void Pay(Project p, float amount)
        {
            amount = Math.Min(amount, p.fee - p.paid);
            if (amount <= 0) return;
            p.paid += amount; S.feesTotal += amount; _pendingFees += amount;
        }

        readonly List<Review> _pendingReviews = new List<Review>();

        /// Hands the work over to the client: the last of the fee, their verdict, and any problems still hidden
        /// that will turn up in their hands later.
        void Deliver(Project p)
        {
            Pay(p, p.fee - p.paid);
            p.done = true; p.team.Clear();
            S.delivered++;
            int hidden = p.Hidden;
            if (hidden == 0) S.deliveredClean++;
            if (p.engagement == "full") S.tags.Add("full-delivered");
            if (p.upgradeOf > 0) { S.reputation = Math.Min(100, S.reputation + 1); S.tags.Add("upgrade-delivered"); }   // repeat clients count
            Launch(p);
            foreach (var r in p.risks)
                if (!r.found && !r.surfaced)
                    S.callbacks.Add(new Callback { day = S.day + R.Range(7, 22), client = p.client, product = p.product, risk = r.id, inherited = r.inherited });
            // What the client thinks now (they don't know yet what's still hidden).
            int late = Math.Max(0, S.day - p.dueDay);
            float stars = p.quality / 20f - Math.Min(2f, late * 0.15f) - 0.4f * p.surfaced + 0.2f * p.found;
            int st = Math.Max(1, Math.Min(5, (int)Math.Round(stars)));
            _pendingReviews.Add(new Review { day = S.day, stars = st, author = p.client, segment = MakeContent.Engagement(p.engagement).Name, text = ClientSays(st, late, p) });
            S.reputation = Math.Max(0, Math.Min(100, S.reputation + 2 + (st - 3) * 2));
            News.Add($"{p.product} handed over to {p.client}: {st} star{(st == 1 ? "" : "s")}." + (late > 0 ? $" {late} days late." : ""));
        }

        static string ClientSays(int stars, int late, Project p)
        {
            if (stars >= 5) return "Clear thinking and no nasty surprises. We'll be back.";
            if (stars == 4) return late > 0 ? "Good work, if a bit late." : "Good work, and we understood every decision.";
            if (stars == 3) return "It did the job.";
            if (stars == 2) return late > 0 ? "Late, and we found problems they should have caught." : "We expected more.";
            return "Expensive surprises. We won't be back.";
        }

        // =====================================================================================
        //  The day
        // =====================================================================================

        public override string Open()
        {
            if (Phase != Phase.Prep) return "Already working";
            Phase = Phase.Open; Minute = DayStart;
            return null;
        }

        public override bool Tick(float minutes)
        {
            if (Phase != Phase.Open) return false;
            Minute += minutes;
            if (Minute < DayEnd) return false;
            EndDay();
            return true;
        }

        void EndDay()
        {
            var rec = new DayRecord { day = S.day, weather = S.weather };
            foreach (var p in S.projects) if (!p.done) Work(p, rec);
            // Problems that turn up in clients' hands after you've handed over.
            for (int i = S.callbacks.Count - 1; i >= 0; i--)
            {
                var c = S.callbacks[i];
                if (c.day > S.day) continue;
                S.callbacks.RemoveAt(i);
                var d = MakeContent.Risk(c.risk);
                if (c.own)
                {
                    // In your customers' hands: refunds, repairs, maybe a recall, and your name on it.
                    var r0 = new RiskCard { id = c.risk, made = (int)d.From };
                    float cost = d.Cost * Math.Min(4f, Escalation(r0, MakeContent.AfterLaunch));
                    _pendingCost += cost;
                    var own = S.sales.Find(x => x.own && x.product == c.product);
                    if (own != null) own.profit -= cost;
                    S.reputation = Math.Max(0, S.reputation - 2);
                    News.Add($"Your {c.product}: {d.Surfaced} Putting it right costs {Money(cost)}.");
                    continue;
                }
                // Your own shortcut costs you dearly; a problem of theirs you didn't spot, less so.
                S.reputation = Math.Max(0, S.reputation - (c.inherited ? 1 : 4));
                _pendingReviews.Add(new Review { day = S.day, stars = c.inherited ? 2 : 1, author = c.client, segment = "After hand-over", text = $"Our {c.product}: {d.Surfaced[0].ToString().ToLowerInvariant()}{d.Surfaced.Substring(1)}" });
                News.Add($"{c.client} has been in touch about the {c.product}: {d.Surfaced}");
            }
            if (S.DayOfWeek == 4) SellWeek(rec);
            rec.fees = _pendingFees; rec.fixes += _pendingCost;
            rec.sales = _pendingSales; rec.stock = _pendingStock;
            rec.wages = WagesPerDay(); rec.rent = Rent;
            rec.profit = rec.fees + rec.sales - rec.boughtIn - rec.fixes - rec.stock - rec.wages - rec.rent;
            S.cash += rec.profit;
            _pendingFees = 0; _pendingCost = 0; _pendingSales = 0; _pendingStock = 0;
            rec.reviews.AddRange(_pendingReviews); _pendingReviews.Clear();
            AddReviews(rec.reviews);
            rec.moments.AddRange(News);
            foreach (var m in S.staff) m.nightsWorked++;
            foreach (var it in S.items) it.wear = Math.Min(100, it.wear + 0.15f);
            if (S.cash < -2000) rec.moments.Add("The bank's getting nervous. Take on more client work or cut costs.");
            S.history.Add(rec);
            if (S.history.Count > 28) S.history.RemoveAt(0);
            LastDay = rec;
            CheckGoals(rec.moments);
            Phase = Phase.Report;
        }

        /// A day's work on one project by its team.
        void Work(Project p, DayRecord rec)
        {
            if (p.atGate) return;
            var team = p.team.ConvertAll(uid => S.Staff(uid)).FindAll(m => m != null && !m.OffOn(S.DayOfWeek));
            if (team.Count == 0) return;
            var st = MakeContent.Stages[p.stage];
            float output = 0, craft = 0; bool tester = false;
            foreach (var m in team)
            {
                float fit = st.RoleFit[Math.Max(0, Math.Min(Roles.Count - 1, m.role))];
                output += fit * (0.5f + m.skill / 20f);
                craft += fit * m.skill / 20f;
                if (m.role == Roles.Tester) tester = true;
                m.xp++;
                if (m.xp % 15 == 0 && m.skill < 20) m.skill++;
            }
            var kit = Kit(p.stage);
            output *= kit.Output;
            p.work += output;
            rec.boughtIn += st.BoughtIn * kit.BoughtIn;
            Grow(p, output, (Math.Min(1f, craft / Math.Max(1f, 0.45f * team.Count)) * 0.6f + 0.35f) * kit.Build, kit.Brand);
            // How good the work is follows how well the team suits the stage (the right people, and how skilled).
            float target = 35 + 60 * Math.Min(1f, craft / Math.Max(1f, 0.45f * team.Count));
            p.quality += (target - p.quality) * 0.25f;
            // Good, thorough work finds hidden problems while they're still cheap; testing finds the most.
            float findRate = (p.stage == (int)Stage.Verify ? 2.5f : p.stage == (int)Stage.Prototype || p.stage == (int)Stage.Industrialise ? 1.5f : 0.7f) * kit.Find;
            if (p.engagement != "full") findRate *= 5f;     // a review is about finding what the client missed
            foreach (var r in p.risks)
            {
                if (r.found || r.surfaced || MakeContent.Risk(r.id).Surfaces < p.stage) continue;
                if (!R.Chance(Math.Min(0.6, 0.05 * output * findRate * (tester ? 1.6 : 1.0)))) continue;
                var d = MakeContent.Risk(r.id);
                r.found = true; p.found++;
                p.need += d.Days * 0.25f;
                News.Add($"{p.product}: found and fixed early. {d.Found}");
            }
            if (p.work >= p.need)
            {
                p.atGate = true;
                News.Add($"{p.product}: {st.Name} is done. Ready to move on.");
            }
        }

        /// The product gets better as a stage's work is done: a full stage of good work takes each stat the stage
        /// builds about two thirds of the way to 100; rushed or poorly suited work, less.
        void Grow(Project p, float output, float q, float brand = 1f)
        {
            if (p.need <= 0) return;
            var b = MakeContent.Stages[p.stage].Builds;
            var tg = MakeContent.Engagement(p.engagement)?.Targets;      // an upgrade works on its own targets in every stage
            float f = output / p.need * 1.2f * q;
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = Math.Min(100, p.stats[i] + Math.Min(1f, (b[i] + (tg != null ? tg[i] : 0)) * f * (i == Stat.Brand ? brand : 1f)) * (100 - p.stats[i]));
        }

        // =====================================================================================
        //  Kit: the investment ladder (DESIGN.md 6)
        // =====================================================================================

        public bool Has(string id) => S.items.Exists(i => i.id == id);

        /// What the studio's kit does to a stage: how fast it goes, what's still bought in, how well hidden problems
        /// are found and how much better the product gets.
        public struct KitMods { public float Output, BoughtIn, Find, Build, Brand; }

        public KitMods Kit(int stage)
        {
            var m = new KitMods { Output = 1, BoughtIn = 1, Find = 1, Build = 1, Brand = 1 };
            bool cad = Has("cad"), printer = Has("printer"), resin = Has("resin"), workshop = Has("workshop"), lab = Has("testlab"), photo = Has("photo");
            switch ((Stage)stage)
            {
                case Stage.Define: if (cad) m.Output *= 1.1f; break;
                case Stage.Concept: if (cad) m.Output *= 1.15f; break;
                case Stage.Prototype:
                    if (printer) { m.Output *= 1.3f; m.BoughtIn *= 0.5f; }
                    if (resin) { m.Build *= 1.2f; m.BoughtIn *= 0.75f; }
                    if (workshop) { m.Output *= 1.1f; m.BoughtIn = printer ? 0 : m.BoughtIn * 0.5f; }
                    break;
                case Stage.Verify: if (lab) { m.Output *= 1.2f; m.BoughtIn *= 0.1f; m.Find *= 1.6f; } break;
                case Stage.Industrialise: if (cad) m.Output *= 1.1f; if (workshop) m.Output *= 1.15f; break;
                case Stage.Launch: if (photo) { m.Output *= 1.2f; m.Brand *= 1.6f; } break;
            }
            return m;
        }

        // =====================================================================================
        //  Your own products (DESIGN.md 6): your idea, your money, your margin
        // =====================================================================================

        static string Money(float v) => (v < 0 ? "-£" : "£") + Math.Abs(v).ToString("#,0");
        public const float OwnRep = 10, OwnCash = 5000;
        /// Of every sale at the shop price, what reaches the studio (shops, platforms and postage take the rest).
        public const float NetShare = 0.6f;

        /// Why you can't start a product of your own yet (null if you can).
        public string CantStartOwn =>
            S.reputation < OwnRep ? $"Build a reputation of {OwnRep:0} first (now {S.reputation:0}): banks and suppliers want to know you can deliver" :
            S.cash < OwnCash ? $"Have {Money(OwnCash)} in the bank first: you'll be paying for everything" :
            ActiveProjects >= MaxProjects ? "You've got as many projects as you can staff" : null;

        public List<FamilyDef> OwnFamilies() => MakeContent.Families.FindAll(f => f.UnlockRep <= S.reputation && (f.Needs == null || Has(f.Needs)));

        /// Starts a product of your own: all seven stages, no fee and no deadline. Every bill is yours.
        public Project StartOwn(string family, string segment, string product)
        {
            if (CantStartOwn != null || MakeContent.Family(family) == null || MakeContent.Segment(segment) == null) return null;
            if (!OwnFamilies().Exists(f => f.Id == family)) return null;
            var p = new Project { id = S.nextProject++, engagement = "own", own = true, client = S.studioName, product = product, family = family, segment = segment, from = 0, to = (int)Stage.Launch, fee = 0, startDay = S.day, dueDay = S.day + 9999 };
            for (int k = 0; k < Stat.Count; k++) p.stats[k] = 15;
            S.projects.Add(p);
            Enter(p, 0);
            return p;
        }

        /// What each unit costs to make: the family's price, less the better its manufacturability.
        public static float UnitCost(Project p) => MakeContent.Family(p.family).Price * (0.6f - 0.35f * p.stats[Stat.Make] / 100f);
        /// The first stock order: about six weeks of what you expect to sell.
        public static int FirstOrder(Project p)
        {
            var seg = MakeContent.Segment(p.segment); var fam = MakeContent.Family(p.family);
            float n = 0; for (int w = 0; w < 6; w++) n += seg.Size * fam.Demand * Curve(w);
            return (int)Math.Max(50, Math.Round(n * Math.Min(2f, (float)Math.Pow(Appeal(p) / ForecastAppeal, 2)) / 10) * 10);
        }
        public static float LaunchCost(Project p) => MakeContent.Family(p.family).Tooling + FirstOrder(p) * UnitCost(p);

        float _pendingStock, _pendingSales;

        /// What your own project costs to finish: launch (tooling and first stock), or an upgrade's new tooling.
        public static float OwnCost(Project p) => p.upgradeOf > 0 ? MakeContent.Family(p.family).Tooling * (MakeContent.Engagement(p.engagement)?.ToolShare ?? 0) : LaunchCost(p);

        /// Why an upgrade can't start on your product on sale (null if it can).
        public string CantUpgrade(Sale sale) =>
            sale == null || !sale.own || sale.ended ? "It's not on sale" :
            S.projects.Exists(p => !p.done && p.upgradeOf == sale.project) ? "An upgrade's already under way" :
            ActiveProjects >= MaxProjects ? "You've got as many projects as you can staff" : null;

        /// Starts an upgrade on one of your own products on sale. It starts from the product as it is.
        public Project StartUpgrade(int saleProject, string upgrade)
        {
            var sale = S.sales.Find(x => x.own && x.project == saleProject);
            var e = MakeContent.Engagement(upgrade);
            var orig = S.projects.Find(x => x.id == saleProject);
            if (CantUpgrade(sale) != null || e == null || !e.Upgrade || orig == null) return null;
            var p = new Project { id = S.nextProject++, engagement = e.Id, own = true, upgradeOf = saleProject, scale = e.WorkScale, client = S.studioName, product = sale.product, family = sale.family, segment = sale.segment, from = (int)e.From, to = (int)e.To, fee = 0, startDay = S.day, dueDay = S.day + 9999, stats = (float[])orig.stats.Clone() };
            S.projects.Add(p);
            Enter(p, p.from);
            return p;
        }

        /// An upgrade to your own product goes in as a running change: the improved product replaces the old one on
        /// the shelf (new stock at the new cost), and the fresh look brings a lift in sales.
        void RunningChange(Project p)
        {
            p.done = true; p.team.Clear();
            var sale = S.sales.Find(x => x.own && x.project == p.upgradeOf);
            var orig = S.projects.Find(x => x.id == p.upgradeOf);
            _pendingStock += OwnCost(p);
            if (sale == null || orig == null) return;
            sale.profit -= OwnCost(p);
            orig.stats = (float[])p.stats.Clone();
            // What was hidden before stays hidden unless this upgrade found it; add what this one left behind.
            var risks = new List<RiskCard>(orig.risks); risks.AddRange(p.risks);
            Assess(orig, risks, out float appeal, out float returnRate, out bool demand);
            sale.appeal = appeal; sale.returnRate = returnRate; sale.demandFlaw = demand;
            sale.unitCost = UnitCost(orig);
            sale.weeks = Math.Max(1, sale.weeks - 6);
            sale.upgrades++;
            S.tags.Add("own-upgrade");
            foreach (var r in p.risks)
                if (!r.found && !r.surfaced)
                    S.callbacks.Add(new Callback { day = S.day + R.Range(10, 40), client = S.studioName, product = p.product, risk = r.id, own = true });
            News.Add($"Your {p.product}: {MakeContent.Engagement(p.engagement).Name.ToLowerInvariant()} is in. It now costs {Money(sale.unitCost)} to make, appeal {appeal:0}.");
        }

        /// Launches your own product: pays for tooling and the first stock, and puts it on sale.
        void LaunchOwn(Project p)
        {
            p.done = true; p.team.Clear();
            S.launched++;
            float unit = UnitCost(p); int order = FirstOrder(p);
            _pendingStock += MakeContent.Family(p.family).Tooling + order * unit;
            Launch(p);
            var sale = S.sales[S.sales.Count - 1];
            sale.own = true; sale.share = 1; sale.stock = order; sale.unitCost = unit;
            sale.profit = -(MakeContent.Family(p.family).Tooling + order * unit);
            foreach (var r in p.risks)
                if (!r.found && !r.surfaced)
                    S.callbacks.Add(new Callback { day = S.day + R.Range(10, 40), client = S.studioName, product = p.product, risk = r.id, own = true });
            News.Add($"Launched: your {p.product}, with {order:#,0} in stock at {Money(unit)} each to make.");
        }

        /// QA: ten weeks on, with kit, a client's product and one of your own on sale, and a past client's upgrade brief.
        public void QaStudio()
        {
            S.day = 70; S.reputation = 22; S.cash = 60000;
            foreach (var k in new[] { "printer", "workshop", "photo" })
                for (int x = 0; x < S.gridW; x++) { bool done = false; for (int y = 0; y < S.gridH && !done; y++) done = Place(k, x, y, 0) == null; if (done) break; }
            var first = S.projects[0];
            for (int i = 0; i < Stat.Count; i++) first.stats[i] = 58;
            first.work = first.need; first.atGate = true; MoveOn(first.id);
            S.sales[0].weeks = 5;
            var own = StartOwn("simple", "youngpro", "desk organiser");
            for (int i = 0; i < Stat.Count; i++) own.stats[i] = 66;
            while (!own.done) { own.work = own.need; own.atGate = true; if (MoveOn(own.id) != null) break; }
            S.cash = 40000;
            for (int w = 0; w < 30 && !S.offers.Exists(o => o.upgradeOf > 0); w++) Offers();
        }

        /// QA: two projects at the given stage (a client's and your own), so both of its hands-on games are on offer.
        public void QaMini(int stage)
        {
            S.reputation = 22; S.cash = 60000;
            Enter(S.projects[0], stage);
            var own = StartOwn("simple", "youngpro", "desk organiser");
            if (own != null) Enter(own, stage);
        }

        // =====================================================================================
        //  Hands-on activities (mini-games, DESIGN.md 11)
        // =====================================================================================

        /// Today's hands-on activity for a project: one of its stage's, taking turns day by day.
        public MiniGameDef HandsOnGame(Project p)
        {
            var list = MakeContent.MiniGames.FindAll(g => (int)g.Stage == p.stage);
            return list.Count == 0 ? null : list[(S.day + p.id) % list.Count];
        }

        /// Why you can't do a hands-on activity on a project now (null if you can).
        public string CantHandsOn(Project p) =>
            p == null || p.done ? "That project's finished" :
            p.atGate ? "This stage is done: open its gate" :
            Phase != Phase.Prep ? "Hands-on work is done before you start the day" :
            p.handsOnDay == S.day ? "You've already put in a hands-on session on this one today" :
            HandsOnGame(p) == null ? "Nothing to do hands-on here" : null;

        /// The result of a hands-on activity (score 0..1): evidence, the stats it builds, perhaps a hidden problem found.
        /// Returns what happened, or why it couldn't.
        public string HandsOn(int projectId, string gameId, float score)
        {
            var p = S.projects.Find(x => x.id == projectId);
            var why = CantHandsOn(p); if (why != null) return why;
            var g = MakeContent.MiniGame(gameId);
            if (g == null || (int)g.Stage != p.stage) return "That isn't part of this stage";
            score = Math.Max(0, Math.Min(1, score));
            p.handsOnDay = S.day;
            S.handsOn++;
            if (!S.played.Contains(g.Id)) S.played.Add(g.Id);
            // Evidence: up to an eighth of the stage.
            float before = p.Evidence;
            p.work = Math.Min(p.need, p.work + p.need * 0.125f * score);
            // The stats the activity builds.
            for (int i = 0; i < Stat.Count; i++) p.stats[i] = Math.Min(100, p.stats[i] + g.Targets[i] * score * 0.25f * (100 - p.stats[i]));
            p.quality = Math.Max(0, Math.Min(100, p.quality + 6 * (score - 0.4f)));
            var said = new List<string>();
            said.Add(score >= 0.85f ? "Excellent work." : score >= 0.6f ? "Good work." : score >= 0.35f ? "Some progress." : "That didn't go well.");
            said.Add($"Evidence {before * 100:0}% to {p.Evidence * 100:0}%.");
            // The checking activities can find a hidden problem while it's cheap.
            if (g.Finds != null && g.Finds.Length > 0 && score >= 0.5f)
            {
                var hidden = p.risks.Find(r => !r.found && !r.surfaced && Array.IndexOf(g.Finds, r.id) >= 0);
                if (hidden != null && R.Chance(0.25 + 0.6 * score))
                {
                    var d = MakeContent.Risk(hidden.id);
                    hidden.found = true; p.found++;
                    p.need += d.Days * 0.25f;
                    said.Add($"And you found something: {d.Found}");
                }
            }
            if (p.work >= p.need) { p.atGate = true; said.Add($"{MakeContent.Stages[p.stage].Name} is done. Ready to move on."); }
            return string.Join(" ", said);
        }

        /// A fresh set of briefs now (tests).
        public void NextDayForTest() => Offers();

        /// Product families clients won't bring until the studio has the kit for them.
        public List<FamilyDef> FamiliesWaitingOnKit() => MakeContent.Families.FindAll(f => f.Needs != null && !Has(f.Needs));

        /// How much the product's market segment likes it as it stands.
        public static float Appeal(Project p) => MakeContent.Appeal(MakeContent.Segment(p.segment), p.stats);

        // =====================================================================================
        //  On sale (DESIGN.md 9): clients' products after hand-over, for twelve weeks
        // =====================================================================================

        public const int SaleWeeks = 12;
        /// The client's forecast assumes a typical product for its market: this appeal sells exactly the forecast.
        public const float ForecastAppeal = 48f;
        static float Curve(int week) => (week == 0 ? 0.6f : 1f) * (float)Math.Pow(0.9, week);
        public static float Forecast(SegmentDef seg, FamilyDef fam) { float n = 0; for (int w = 0; w < SaleWeeks; w++) n += seg.Size * fam.Demand * Curve(w); return n; }

        void Launch(Project p)
        {
            var seg = MakeContent.Segment(p.segment); var fam = MakeContent.Family(p.family);
            // What's still hidden in it drags down what buyers will think of it.
            Assess(p, p.risks, out float appeal, out float returnRate, out bool demand);
            S.sales.Add(new Sale
            {
                project = p.id, launchDay = S.day, client = p.client, product = p.product, family = p.family, segment = p.segment,
                appeal = appeal, forecast = Forecast(seg, fam), share = (p.to - p.from + 1) / 7f,
                returnRate = returnRate, demandFlaw = demand, verdict = "",
            });
            while (S.sales.Count > 30) { int old = S.sales.FindIndex(x => x.ended); if (old < 0) break; S.sales.RemoveAt(old); }
        }

        /// What buyers will make of a product: its appeal and returns, with anything still hidden in it dragging them down.
        static void Assess(Project p, List<RiskCard> risks, out float appeal, out float returnRate, out bool demand)
        {
            var stats = (float[])p.stats.Clone();
            int faults = 0; demand = false;
            foreach (var r in risks)
            {
                if (r.found || r.surfaced) continue;
                var d = MakeContent.Risk(r.id);
                if (d.Hurts >= 0) stats[d.Hurts] = Math.Max(0, stats[d.Hurts] - 15);
                if (d.Hurts == Stat.Reliability || d.Hurts == Stat.Usability || d.Hurts == Stat.Function) faults++;
                if (r.id == "demand") demand = true;
            }
            appeal = MakeContent.Appeal(MakeContent.Segment(p.segment), stats);
            returnRate = 0.02f + 0.03f * (100 - stats[Stat.Reliability]) / 100f + 0.04f * faults;
        }

        /// A week of sales for every product on sale (the figures come in on Fridays).
        void SellWeek(DayRecord rec)
        {
            foreach (var sale in S.sales)
            {
                if (sale.ended) continue;
                var seg = MakeContent.Segment(sale.segment); var fam = MakeContent.Family(sale.family);
                float units = seg.Size * fam.Demand * (float)Math.Pow(sale.appeal / ForecastAppeal, 2) * Curve(sale.weeks) * (sale.demandFlaw ? 0.4f : 1f) * (0.85f + 0.3f * R.NextF());
                units = (float)Math.Round(units);
                if (sale.own)
                {
                    // Last week's restock arrives; you can only sell what's on the shelf.
                    sale.stock += sale.incoming; sale.incoming = 0;
                    float demand = units;
                    units = Math.Min(units, sale.stock);
                    if (demand > units) { sale.lost += demand - units; News.Add($"Your {sale.product} sold out this week: {demand - units:#,0} sales missed."); }
                    sale.stock -= units;
                    float takings = units * fam.Price * NetShare, refunds = (float)Math.Round(units * sale.returnRate) * fam.Price * NetShare;
                    _pendingSales += takings - refunds; S.salesTotal += takings - refunds;
                    sale.profit += takings - refunds;
                    // Order more when there's under two weeks left (it takes a week to come).
                    if (sale.reorder && sale.stock < demand * 2 && demand >= 5)
                    {
                        float order = (float)Math.Round(demand * 4 / 10) * 10, cost = order * sale.unitCost;
                        if (order > 0 && S.cash - _pendingStock > cost + 1000) { sale.incoming = order; _pendingStock += cost; sale.profit -= cost; }
                    }
                }
                sale.weekly.Add(units);
                sale.units += units;
                sale.returns += (float)Math.Round(units * sale.returnRate);
                sale.revenue += units * fam.Price;
                sale.weeks++;
                rec.customers.Add(CustomerReview(sale, seg));
                if (sale.own && sale.weeks > SaleWeeks && !sale.ended)
                {
                    // Your own product sells on until people stop buying it.
                    if (units < 5 && sale.incoming == 0) { sale.ended = true; News.Add($"Your {sale.product} has run its course: {sale.units:#,0} sold, {Money(sale.profit)} profit."); }
                    continue;
                }
                if (sale.weeks < SaleWeeks) continue;
                if (!sale.own) sale.ended = true;
                float ratio = sale.forecast <= 0 ? 1 : sale.units / sale.forecast;
                if (ratio >= 1.4f)
                {
                    sale.verdict = "hit";
                    if (sale.own) S.ownHits++; else S.hits++;
                    S.reputation = Math.Min(100, S.reputation + 1 + 3 * sale.share);
                    News.Add($"{(sale.own ? "Your" : sale.client + "'s")} {sale.product} is a hit: {sale.units:#,0} sold in twelve weeks, {ratio * 100 - 100:0}% over the forecast.");
                }
                else if (ratio < 0.6f)
                {
                    sale.verdict = "flop";
                    S.reputation = Math.Max(0, S.reputation - 2 * sale.share);
                    News.Add($"{(sale.own ? "Your" : sale.client + "'s")} {sale.product} hasn't sold: {sale.units:#,0} in twelve weeks, well under the forecast.");
                }
                else
                {
                    sale.verdict = "steady";
                    News.Add($"{(sale.own ? "Your" : sale.client + "'s")} {sale.product} has sold {sale.units:#,0} in its first twelve weeks.");
                }
            }
        }

        static readonly string[] Praise = { "Looks great.", "Does exactly what it should.", "So easy to use.", "Great value for the price.", "Still going strong after months.", "Love that it's repairable, and the packaging's all card.", "Lovely unboxing." };
        static readonly string[] Gripe = { "Looks a bit dull.", "Doesn't quite do the job.", "Took ages to work out how to use it.", "Too expensive for what it is.", "Mine broke within a month.", "So much plastic in the packaging.", "Never heard of them, and the box arrived battered." };

        Review CustomerReview(Sale sale, SegmentDef seg)
        {
            var p = S.projects.Find(x => x.id == sale.project);
            var stats = p?.stats ?? new float[Stat.Count];
            int stars = Math.Max(1, Math.Min(5, (int)Math.Round(sale.appeal / 20f + 0.6f - sale.returnRate * 8 + (R.NextF() - 0.5f))));
            // Praise for what they care about that it does best; a gripe about what they care about that it does worst.
            int best = 0, worst = 0; float hi = -1, lo = 1e9f;
            for (int i = 0; i < Stat.Count; i++)
            {
                if (seg.Wants[i] < 0.5f) continue;
                if (stats[i] > hi) { hi = stats[i]; best = i; }
                if (stats[i] < lo) { lo = stats[i]; worst = i; }
            }
            if (sale.returnRate > 0.08f) worst = Stat.Reliability;
            string text = stars >= 4 ? Praise[best] : stars <= 2 ? Gripe[worst] : Praise[best] + " " + Gripe[worst];
            return new Review { day = S.day, stars = stars, author = $"{sale.client}'s {sale.product}", segment = seg.Name, text = text };
        }

        public override void NextDay()
        {
            if (Phase != Phase.Report) return;
            S.day++;
            Reseed();
            Phase = Phase.Prep;
            News.Clear();
            NewWeather();
            Applicants();
            if (S.DayOfWeek == 0 || S.offers.Count == 0) Offers();
            // A finished last stage hands itself over: the client's waiting.
            foreach (var p in S.projects.ToArray()) if (!p.done && !p.own && p.atGate && p.stage >= p.to) MoveOn(p.id);
            RollEvent();
        }
    }
}
