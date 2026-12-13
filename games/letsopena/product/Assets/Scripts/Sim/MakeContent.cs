using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Make.Sim
{
    /// Let's Make A Product! in the Let's Open A… family (DESIGN.md). The studio is a premises on the shared engine;
    /// what's new is the project pipeline: Orion Design's seven stages, evidence, gates and hidden risks.
    public sealed class MakePack : GamePack
    {
        public override string Slug => "product";
        public override string Title => "Let's Make A Product!";
        protected override void Load() => MakeContent.Load();
        public static void Ensure() => Install(new MakePack());
    }

    /// Orion Design's process, in order (oriondesign.xyz/idea-to-manufacture/).
    public enum Stage { Discover, Define, Concept, Prototype, Verify, Industrialise, Launch }

    public sealed class StageDef
    {
        public Stage Id;
        public string Name, Question, ReadyWhen, Anchor;
        public float Work;          // person-days for a simple product (scaled by the family's complexity)
        public float BoughtIn;      // £ a day spent on outside services while a team works on it (bureaus, test houses)
        public float[] RoleFit;     // how much each role moves this stage along (indexed by role)
        public float[] Builds;      // how much a full stage of good work raises each product stat (indexed by Stat)
    }

    /// What a product is like (DESIGN.md 5): built up stage by stage, weighed differently by every market segment.
    public static class Stat
    {
        public const int Desire = 0, Function = 1, Usability = 2, Make = 3, Reliability = 4, Eco = 5, Brand = 6, Count = 7;
        public static readonly string[] Names = { "Desirability", "Function", "Usability", "Manufacturability", "Reliability", "Sustainability", "Brand" };
    }

    public static class Roles
    {
        public const int Researcher = 0, Designer = 1, Engineer = 2, Prototyper = 3, Tester = 4, Manufacturing = 5, Marketer = 6, Count = 7;
        public static void Register()
        {
            if (Catalog.Roles.Count > 0) return;
            Catalog.Roles.Add(new RoleDef { Id = "researcher", Name = "Design researcher" });
            Catalog.Roles.Add(new RoleDef { Id = "designer", Name = "Industrial designer" });
            Catalog.Roles.Add(new RoleDef { Id = "engineer", Name = "Design engineer", WageMult = 1.1f });
            Catalog.Roles.Add(new RoleDef { Id = "prototyper", Name = "Model maker" });
            Catalog.Roles.Add(new RoleDef { Id = "tester", Name = "Test engineer" });
            Catalog.Roles.Add(new RoleDef { Id = "manufacturing", Name = "Manufacturing engineer", WageMult = 1.1f });
            Catalog.Roles.Add(new RoleDef { Id = "marketer", Name = "Brand and marketing" });
        }
        public static string Name(int r) => Catalog.RoleName(r);
    }

    /// A family of products (DESIGN.md 5a): how hard they are to develop, which sector, what they're like.
    public sealed class FamilyDef
    {
        public string Id, Name, Sector;
        public float Complexity;        // multiplies the work in every stage
        public string[] Products;       // names for briefs
        public int UnlockRep;           // reputation needed before clients bring these
        public float Demand;            // how many sell, relative to a simple consumer product
        public float Price;             // a typical shop price (£)
        public string Needs;            // kit the studio must have before clients bring these (an item id), or null
        public float Tooling;           // what it costs to tool up for production (£), for the studio's own products
        public string[] Markets;        // the segments clients make these for (ids)
    }

    /// Who a product is for (DESIGN.md 5a).
    public sealed class SegmentDef
    {
        public string Id, Name;
        public float PriceSense;        // 0..1
        public float[] Wants;           // how much they care about each stat (indexed by Stat)
        public float Size;              // units a week a typical (appeal 48) simple product sells to them
        public string Says;             // what they care about, for briefs
    }

    /// A hidden risk (DESIGN.md 5): left in a product when a stage is rushed; found early it's cheap, found late it isn't.
    public sealed class RiskDef
    {
        public string Id, Name, Found, Surfaced;
        public Stage From;              // the stage whose missing evidence creates it
        public int Surfaces;            // the stage it turns up in by itself (7 = after launch, in customers' hands)
        public float Cost, Days;        // at its cheapest (found the stage after it was made); doubles for every stage later
        public int Hurts = -1;          // the stat it drags down while it's still hidden in a product on sale
    }

    /// A kind of client job, matching Orion's engagement levels (DESIGN.md 6).
    public sealed class EngagementDef
    {
        public string Id, Name, Blurb;
        public Stage From, To;
        public float FeePerDay;         // the fee, per person-day of work in the job
        public int MinRep;
        public int Inherited;           // hidden risks already in the client's product from their own earlier work
        // Upgrade projects (DESIGN.md 9a): improving a product already on sale.
        public bool Upgrade;
        public float WorkScale = 1f;    // an upgrade carries over most of the evidence, so each stage is lighter
        public float[] Targets;         // what the upgrade works on: added to what each stage builds (indexed by Stat)
        public float ToolShare;         // on your own products, the share of the family's tooling cost it takes to put in
    }

    /// A hands-on mini-game (DESIGN.md 11): one of the stage's real activities, played as a short game. How well it
    /// goes adds evidence, builds the stats the activity builds and, for the checking activities, can find a hidden
    /// problem while it's still cheap.
    public sealed class MiniGameDef
    {
        public string Id, Name, Blurb, Andrew;
        public Stage Stage;
        public float[] Targets;         // what a perfect go adds to the product (indexed by Stat)
        public string[] Finds;          // the hidden risks this activity can turn up (ids), or none
    }

    public static class MakeContent
    {
        static bool _loaded;
        public const int AfterLaunch = 7;

        public static readonly List<StageDef> Stages = new List<StageDef>
        {
            //                                                                                                             res  des  eng  pro  tst  man  mkt
            S(Stage.Discover, "Discover", "Is this a problem worth solving, and for whom?", "people describe the problem without being prompted", "discover", new[] { .5f, 0, .4f, 0, 0, .1f, 0 }, 6, 0, 1f, .5f, .2f, .1f, .2f, .1f, .5f),
            S(Stage.Define, "Define", "What exactly must the product do, at what cost?", "the requirements, target cost and volumes are written down and checked", "define", new[] { .2f, .1f, .1f, .4f, .3f, .3f, 0 }, 5, 0, .6f, .6f, .7f, .1f, .3f, .5f, .4f),
            S(Stage.Concept, "Concept", "Which design direction should we develop?", "several genuinely different concepts have been compared and one chosen, with reasons", "concept", new[] { .8f, .4f, .3f, .1f, 0, .3f, .1f }, 8, 0, .3f, 1f, .6f, .4f, .1f, .2f, .3f),
            S(Stage.Prototype, "Prototype", "Does it work, and does it work for people?", "the integrated prototype works and users can use it", "prototype", new[] { 0, .8f, .6f, .2f, .1f, 0, 0 }, 14, 45, .4f, .6f, .8f, 1f, .5f, .2f, .1f),
            S(Stage.Verify, "Verify", "Is the design proven, safe and ready to freeze?", "production-intent parts pass their tests and the design is frozen", "verify", new[] { 0, .4f, .3f, 0, .9f, 0, 0 }, 10, 60, .2f, .2f, .7f, .3f, 1f, .4f, .1f),
            S(Stage.Industrialise, "Industrialise", "Can it be made reliably, at the right cost and volume?", "first-off samples are approved and the pilot run's cost and yield are confirmed", "industrialise", new[] { 0, 0, 0, .9f, .3f, .4f, 0 }, 14, 35, .1f, .2f, .6f, .2f, .4f, 1f, .1f),
            S(Stage.Launch, "Launch", "Can we sell, deliver and support it sustainably?", "stock, channels, fulfilment and support are ready", "launch", new[] { .3f, 0, 0, 0, 0, 0, 1f }, 8, 20, .3f, .3f, .1f, .1f, .1f, .3f, 1f),
        };
        static StageDef S(Stage id, string name, string q, string ready, string anchor, float[] builds, float work, float boughtIn, params float[] fit) =>
            new StageDef { Id = id, Name = name, Question = q, ReadyWhen = ready, Anchor = anchor, Builds = builds, Work = work, BoughtIn = boughtIn, RoleFit = fit };
        public static StageDef StageOf(Stage s) => Stages[(int)s];

        public static readonly List<FamilyDef> Families = new List<FamilyDef>
        {
            new FamilyDef { Tooling = 2500, Markets = new[] { "students", "youngpro", "families", "older", "eco" }, Id = "simple", Demand = 1.0f, Price = 15, Name = "Simple consumer product", Sector = "Consumer", Complexity = 0.8f, UnlockRep = 0, Products = new[] { "phone stand", "wall hook", "cable tidy", "kitchen scraper", "bike bottle cage" } },
            new FamilyDef { Needs = "workshop", Tooling = 1500, Markets = new[] { "students", "youngpro", "outdoor", "eco", "families" }, Id = "soft", Demand = 0.9f, Price = 35, Name = "Soft goods", Sector = "Consumer", Complexity = 0.9f, UnlockRep = 5, Products = new[] { "travel organiser", "laptop sleeve", "pet bed", "camera strap" } },
            new FamilyDef { Tooling = 4000, Markets = new[] { "youngpro", "families", "older", "eco" }, Id = "home", Demand = 0.7f, Price = 60, Name = "Home and furniture", Sector = "Home", Complexity = 1.0f, UnlockRep = 8, Products = new[] { "desk lamp", "wall shelf", "planter", "side table" } },
            new FamilyDef { Tooling = 4500, Markets = new[] { "outdoor", "hobby", "youngpro", "eco" }, Id = "outdoor", Demand = 0.6f, Price = 45, Name = "Outdoor and sport", Sector = "Outdoor", Complexity = 1.1f, UnlockRep = 12, Products = new[] { "camping stove stand", "climbing chalk bag", "insulated bottle", "kayak mount" } },
            new FamilyDef { Tooling = 6000, Markets = new[] { "families", "eco" }, Id = "kids", Demand = 0.7f, Price = 30, Name = "Children's product", Sector = "Children's", Complexity = 1.3f, UnlockRep = 18, Products = new[] { "stacking toy", "bath seat", "nursery night light" } },
            new FamilyDef { Needs = "ebench", Tooling = 12000, Markets = new[] { "youngpro", "families", "older", "hobby", "trade" }, Id = "electro", Demand = 0.5f, Price = 80, Name = "Electromechanical", Sector = "Consumer", Complexity = 1.6f, UnlockRep = 25, Products = new[] { "milk frother", "cordless glue gun", "motorised blind" } },
            new FamilyDef { Needs = "ebench", Tooling = 15000, Markets = new[] { "youngpro", "hobby", "older", "b2b", "eco" }, Id = "connected", Demand = 0.45f, Price = 120, Name = "Connected device", Sector = "Consumer", Complexity = 2.0f, UnlockRep = 35, Products = new[] { "smart plant sensor", "bike tracker", "air quality monitor" } },
            new FamilyDef { Needs = "testlab", Tooling = 20000, Markets = new[] { "health", "older" }, Id = "medical", Demand = 0.25f, Price = 200, Name = "Medical and health", Sector = "Medical", Complexity = 2.4f, UnlockRep = 45, Products = new[] { "walking aid", "pill organiser", "temperature monitor" } },
            new FamilyDef { Tooling = 5000, Markets = new[] { "trade", "b2b", "hobby" }, Id = "industrial", Demand = 0.15f, Price = 600, Name = "Industrial and scientific", Sector = "Industrial", Complexity = 1.8f, UnlockRep = 30, Products = new[] { "benchtop sensor enclosure", "test fixture", "switch panel" } },
        };
        public static FamilyDef Family(string id) => Families.Find(f => f.Id == id);

        public static readonly List<SegmentDef> Segments = new List<SegmentDef>
        {
            new SegmentDef { Wants = new[] { 0.9f, .4f, .3f, .6f, .2f, .2f, .6f }, Size = 900, Says = "price and looks", Id = "students", Name = "Students", PriceSense = 0.9f },
            new SegmentDef { Wants = new[] { 1f, .5f, .7f, .3f, .3f, .3f, .7f }, Size = 600, Says = "design and convenience", Id = "youngpro", Name = "Young professionals", PriceSense = 0.5f },
            new SegmentDef { Wants = new[] { .3f, .5f, .6f, .6f, 1f, .3f, .3f }, Size = 700, Says = "safety, durability and value", Id = "families", Name = "Families with young children", PriceSense = 0.8f },
            new SegmentDef { Wants = new[] { .3f, .5f, 1f, .3f, .8f, .2f, .3f }, Size = 400, Says = "ease of use and reliability", Id = "older", Name = "Older adults", PriceSense = 0.5f },
            new SegmentDef { Wants = new[] { .5f, 1f, .4f, .2f, .6f, .2f, .3f }, Size = 250, Says = "performance and detail", Id = "hobby", Name = "Enthusiasts and hobbyists", PriceSense = 0.3f },
            new SegmentDef { Wants = new[] { .4f, .7f, .4f, .3f, 1f, .4f, .4f }, Size = 350, Says = "toughness and weight", Id = "outdoor", Name = "Outdoor and sport", PriceSense = 0.5f },
            new SegmentDef { Wants = new[] { .5f, .4f, .3f, .3f, .6f, 1f, .3f }, Size = 300, Says = "materials, repairability and packaging", Id = "eco", Name = "Eco-conscious buyers", PriceSense = 0.3f },
            new SegmentDef { Wants = new[] { .2f, .8f, .6f, .4f, 1f, .1f, .2f }, Size = 300, Says = "reliability and time saved", Id = "trade", Name = "Professionals and trade", PriceSense = 0.3f },
            new SegmentDef { Wants = new[] { .1f, .7f, .8f, .2f, 1f, .1f, .1f }, Size = 150, Says = "compliance and evidence", Id = "health", Name = "Healthcare buyers", PriceSense = 0.2f },
            new SegmentDef { Wants = new[] { .2f, .7f, .4f, .8f, .7f, .2f, .2f }, Size = 200, Says = "cost, lead time and support", Id = "b2b", Name = "Businesses", PriceSense = 0.5f },
        };

        public static readonly List<RiskDef> Risks = new List<RiskDef>
        {
            R("demand", "Polite interest, not demand", Stage.Discover, AfterLaunch, 2500, 10, "Interviews turned up the people who'd say yes to anything.", "It's selling far below the forecast: people said they liked it, not that they'd buy it."),
            R("patent", "Someone else's patent", Stage.Discover, (int)Stage.Industrialise, 2000, 12, "A patent search found a close match. Time to design round it.", "A rival's lawyer has written: the mechanism is patented. It has to be redesigned."),
            R("cost", "Target cost never checked", Stage.Define, (int)Stage.Industrialise, 1800, 8, "Working back from the price shows the target cost was never possible.", "The factory quotes come back far over the target cost."),
            R("standard", "A missed standard", Stage.Define, (int)Stage.Verify, 2200, 10, "A check of the standards turned up one nobody had listed.", "It failed certification: a standard nobody had listed."),
            R("oneidea", "Only one idea explored", Stage.Concept, (int)Stage.Launch, 1500, 8, "A second concept turned out stronger than the first.", "A competitor has launched a better take on the same idea."),
            R("weakpoint", "A weak point in the concept", Stage.Concept, (int)Stage.Verify, 1600, 9, "The prototype showed where the concept was always going to crack.", "It cracks in testing, right where the concept was weakest."),
            R("usability", "Users can't work it out", Stage.Prototype, AfterLaunch, 1800, 8, "User tests showed people holding it the wrong way.", "Reviews are full of people who can't work out how to use it."),
            R("fit", "Parts don't quite fit", Stage.Prototype, (int)Stage.Industrialise, 1400, 7, "The prototype's parts needed sanding to fit together.", "Production parts don't fit together: the tolerances were never checked."),
            R("drop", "It breaks when dropped", Stage.Verify, AfterLaunch, 2400, 10, "The drop test cracked the housing.", "Returns are coming in: it breaks when dropped."),
            R("heat", "It doesn't like the cold", Stage.Verify, AfterLaunch, 2000, 9, "The climate chamber showed the clips go brittle in the cold.", "Winter returns: the clips snap in the cold."),
            R("tooling", "The tool needs re-cutting", Stage.Industrialise, (int)Stage.Launch, 3000, 14, "First-off samples showed the tool needs changes before production.", "The production tool has to be re-cut: weeks of delay."),
            R("yield", "Low production yield", Stage.Industrialise, AfterLaunch, 1600, 6, "The pilot run showed one in five coming out wrong.", "One in five units is coming off the line faulty."),
            R("stock", "Too little stock", Stage.Launch, AfterLaunch, 1200, 5, "The forecast showed the first order wouldn't last a week.", "It sold out in days and won't be back for months."),
            R("support", "No one to answer customers", Stage.Launch, AfterLaunch, 900, 4, "A support plan was put together before launch.", "Customers' questions are going unanswered."),
        };
        static RiskDef R(string id, string name, Stage from, int surfaces, float cost, float days, string found, string surfaced) =>
            new RiskDef { Id = id, Name = name, From = from, Surfaces = surfaces, Cost = cost, Days = days, Found = found, Surfaced = surfaced };
        public static RiskDef Risk(string id) => Risks.Find(r => r.Id == id);
        public static SegmentDef Segment(string id) => Segments.Find(x => x.Id == id);

        /// The stat each hidden risk drags down while it's still in a product on sale.
        static readonly Dictionary<string, int> RiskHurts = new Dictionary<string, int>
        {
            { "demand", Stat.Desire }, { "oneidea", Stat.Desire }, { "cost", Stat.Make }, { "fit", Stat.Make }, { "tooling", Stat.Make }, { "yield", Stat.Make },
            { "standard", Stat.Reliability }, { "weakpoint", Stat.Function }, { "drop", Stat.Reliability }, { "heat", Stat.Reliability },
            { "usability", Stat.Usability }, { "stock", Stat.Brand }, { "support", Stat.Brand }, { "patent", Stat.Desire },
        };

        /// How much a segment likes a product with these stats (0..100): the stats, weighted by what they care about.
        public static float Appeal(SegmentDef seg, float[] stats)
        {
            float sum = 0, w = 0;
            for (int i = 0; i < Stat.Count; i++) { sum += seg.Wants[i] * stats[i]; w += seg.Wants[i]; }
            return w <= 0 ? 0 : sum / w;
        }

        /// The stats a segment cares about most, most first.
        public static int[] TopWants(SegmentDef seg, int n)
        {
            var idx = new List<int>(); for (int i = 0; i < Stat.Count; i++) idx.Add(i);
            idx.Sort((a, b) => seg.Wants[b].CompareTo(seg.Wants[a]));
            return idx.GetRange(0, n).ToArray();
        }

        public static readonly List<EngagementDef> Engagements = new List<EngagementDef>
        {
            new EngagementDef { Id = "review", Name = "Product review", Blurb = "A second view on their idea and their plan before they spend more.", From = Stage.Define, To = Stage.Define, FeePerDay = 420, MinRep = 0, Inherited = 1 },
            new EngagementDef { Id = "concept", Name = "Concept and prototype support", Blurb = "Concepts, CAD and prototypes, and what to test first.", From = Stage.Concept, To = Stage.Prototype, FeePerDay = 390, MinRep = 4, Inherited = 1 },
            new EngagementDef { Id = "dfm", Name = "Design-for-manufacture review", Blurb = "Their design, made makeable and cheaper before the tooling is cut.", From = Stage.Industrialise, To = Stage.Industrialise, FeePerDay = 450, MinRep = 8, Inherited = 2 },
            new EngagementDef { Id = "verify", Name = "Testing and design freeze", Blurb = "Prove it's ready: tests, fixes and a frozen design.", From = Stage.Verify, To = Stage.Verify, FeePerDay = 430, MinRep = 12, Inherited = 2 },
            new EngagementDef { Id = "own", Name = "Your own product", Blurb = "Your idea, your money, your margin.", From = Stage.Discover, To = Stage.Launch, FeePerDay = 0, MinRep = 9999, Inherited = 0 },
            new EngagementDef { Id = "full", Name = "Full development", Blurb = "Take their idea all the way from research to launch.", From = Stage.Discover, To = Stage.Launch, FeePerDay = 370, MinRep = 20, Inherited = 0 },
        };
        public static EngagementDef Engagement(string id) => Engagements.Find(e => e.Id == id) ?? Upgrades.Find(e => e.Id == id);

        // Andrew's lines here are drafts for his approval (DESIGN.md 13).
        public static readonly List<MiniGameDef> MiniGames = new List<MiniGameDef>
        {
            G("interviews", "Customer interviews", Stage.Discover, "Ask the open questions, skip the leading ones.", "Ask about what they did last time, not what they'd do. People are kind about ideas and honest about their week.", new[] { .6f, 0, .3f, 0, 0, 0, 0 }, "demand"),
            G("affinity", "Affinity mapping", Stage.Discover, "Sort what users said into needs, pains and nice-to-haves.", "A pain someone has paid to fix is worth ten wishes.", new[] { .4f, 0, .5f, 0, 0, .1f, 0 }, "demand"),
            G("costbudget", "Target cost", Stage.Define, "Choose the parts and materials that hit the target cost without losing the quality.", "Work back from the shelf price. If the numbers don't work on paper, they won't work in the factory.", new[] { 0, .1f, 0, .8f, .2f, 0, 0 }, "cost"),
            G("spec", "Write the spec", Stage.Define, "Pick out the requirements you can actually measure.", "\"Feels premium\" isn't a requirement. \"Survives a 1.2 m drop onto concrete\" is.", new[] { 0, .4f, 0, .2f, .4f, 0, 0 }, "standard"),
            G("sketch", "Sketch sprint", Stage.Concept, "Catch as many ideas as you can, especially the genuinely different ones.", "Quantity first. The good idea is usually the twentieth, not the first.", new[] { .7f, .1f, 0, 0, 0, .2f, 0 }, "oneidea"),
            G("select", "Concept selection", Stage.Concept, "Pick the concept that best fits what the market cares about.", "Choose with the evidence, not the one you drew best.", new[] { .5f, .4f, .1f, 0, 0, 0, 0 }, "weakpoint"),
            G("print", "3D print", Stage.Prototype, "Lay down each layer cleanly on the one below.", "A prototype answers a question. Know which question before you hit print.", new[] { 0, .6f, .2f, .2f, 0, 0, 0 }, "fit"),
            G("fit", "Fit check", Stage.Prototype, "Press the parts together when the clearance is just right.", "Too tight and it cracks, too loose and it rattles. Check the tolerances now, not on the production line.", new[] { 0, .4f, 0, .4f, .2f, 0, 0 }, "fit"),
            G("outlier", "Read the test data", Stage.Verify, "Spot the results that go over the limit.", "One failure in twelve isn't bad luck. It's a pattern you haven't found yet.", new[] { 0, .1f, 0, 0, .8f, 0, 0 }, "drop", "weakpoint", "standard"),
            G("chamber", "Climate chamber", Stage.Verify, "Hold the chamber in its temperature band while the test runs.", "Test it where it will really live: the car in August, the shed in January.", new[] { 0, .2f, 0, 0, .7f, 0, 0 }, "heat"),
            G("inspect", "First-off inspection", Stage.Industrialise, "Reject the faulty parts as they come off the line; let the good ones pass.", "Better to find it in the first-off samples than in the warehouse.", new[] { 0, 0, 0, .5f, .4f, 0, 0 }, "yield", "tooling"),
            G("line", "Line balancing", Stage.Industrialise, "Spread the assembly tasks so no station holds up the line.", "The slowest station sets the pace for everyone.", new[] { 0, 0, 0, .8f, .1f, 0, 0 }, "cost"),
            G("photo", "Photo shoot", Stage.Launch, "Take the shot when the product's centred in the frame.", "Good pictures sell products. Most people decide in the first second.", new[] { .2f, 0, 0, 0, 0, 0, .8f }),
            G("freight", "Plan the shipment", Stage.Launch, "Sea, rail or air for each order: on time, and on budget.", "Cash is tightest at launch. Air freight fixes a late order and empties the bank.", new[] { 0, 0, 0, .3f, 0, .2f, .3f }, "stock"),
        };
        static MiniGameDef G(string id, string name, Stage stage, string blurb, string andrew, float[] targets, params string[] finds) =>
            new MiniGameDef { Id = id, Name = name, Stage = stage, Blurb = blurb, Andrew = andrew, Targets = targets, Finds = finds };
        public static MiniGameDef MiniGame(string id) => MiniGames.Find(g => g.Id == id);

        /// Upgrades for a product already on sale (DESIGN.md 9a), for clients (as briefs) and for your own products.
        public static readonly List<EngagementDef> Upgrades = new List<EngagementDef>
        {
            Up("up-costdown", "Cost-down", "Make it cheaper to make without customers noticing.", Stage.Verify, Stage.Industrialise, 0.6f, 0.3f, new[] { 0, 0, 0, .9f, 0, 0, 0 }),
            Up("up-eco", "Sustainability redesign", "Recycled or bio-based material, fewer parts, less packaging, repairable.", Stage.Define, Stage.Industrialise, 0.5f, 0.5f, new[] { 0, 0, 0, 0, 0, .9f, 0 }),
            Up("up-features", "New features", "What the reviews ask for, before a competitor does it.", Stage.Discover, Stage.Industrialise, 0.5f, 0.6f, new[] { .6f, .6f, 0, 0, 0, 0, 0 }),
            Up("up-supplier", "Change supplier", "A better price, better parts or a shorter lead time.", Stage.Industrialise, Stage.Industrialise, 0.7f, 0.2f, new[] { 0, 0, 0, .6f, .3f, 0, 0 }),
            Up("up-reliability", "Reliability fix", "Fix what's coming back, and test that nothing else broke.", Stage.Prototype, Stage.Industrialise, 0.5f, 0.3f, new[] { 0, .2f, 0, 0, .9f, 0, 0 }),
            Up("up-brand", "Packaging and brand refresh", "A fresh look and shelf-ready packs.", Stage.Launch, Stage.Launch, 0.8f, 0.1f, new[] { .3f, 0, 0, 0, 0, .2f, .9f }),
        };
        static EngagementDef Up(string id, string name, string blurb, Stage from, Stage to, float scale, float tool, float[] targets) =>
            new EngagementDef { Id = id, Name = name, Blurb = blurb, From = from, To = to, FeePerDay = 440, MinRep = 9999, Inherited = 0, Upgrade = true, WorkScale = scale, ToolShare = tool, Targets = targets };

        static readonly string[] ClientFirst = { "Northlight", "Harbour", "Copperleaf", "Ridgeway", "Fernhill", "Bluestone", "Oakmere", "Lanternfly", "Saltmarsh", "Tidewell", "Greystone", "Brightwater" };
        static readonly string[] ClientLast = { "Outdoor", "Labs", "Home", "Instruments", "Kids", "Health", "Studio", "Supply Co.", "Devices", "Goods" };
        public static string ClientName(Rng r) => ClientFirst[r.Range(0, ClientFirst.Length)] + " " + ClientLast[r.Range(0, ClientLast.Length)];

        public static readonly string[] DayNames = Names.DayNames;

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            foreach (var r in Risks) if (RiskHurts.TryGetValue(r.Id, out var h)) r.Hurts = h;
            Catalog.CounterCategory = "Desks";
            Catalog.StationCategory = "Desks";
            Roles.Register();
            // The studio (the shared furniture library for now; the game's own models come with the view).
            Item("desk", "Desk and CAD workstation", "longtable", ItemFn.Station, 2, 1, 400, 0, 0, 0x8a5a33, 0x2b2b2b, "Somewhere for one person to work on projects.");
            Item("table", "Meeting table", "pubtable", ItemFn.Seat, 2, 2, 450, 4, 2, 0x6b4226, 0x2b2b2b, "Clients like to see the work in person.");
            Item("shelf", "Prototype shelf", "bookshelf", ItemFn.Decor, 1, 1, 180, 0, 1, 0x6b4226, 0xC9A26B, "Every print and model you've made, on show.");
            Item("plant", "Potted plant", "plant", ItemFn.Decor, 1, 1, 90, 0, 1, 0x6b4226, 0x3a7a3a, "A bit of green.");
            Item("frames", "Framed drawings", "frames", ItemFn.Decor, 1, 1, 150, 0, 1, 0x2b1d14, 0xC9A26B, "Your best sketches on the wall.");
            Item("sofa", "Sofa", "sofa", ItemFn.Seat, 2, 1, 600, 3, 6, 0x3a4a6a, 0x2a2a2a, "For thinking, and for clients who stay a while.");
            Item("lamp", "Desk lamps", "edison", ItemFn.Decor, 1, 1, 80, 0, 1, 0x222222, 0xffd27a, "Good light for drawing.", 0, false, true);
            // The investment ladder (DESIGN.md 6): kit that brings bought-in work in-house, speeds stages up and opens
            // up product families. What each does is in MakeGame.Kit.
            Kit("cad", "Render workstation", 1, 1, 1500, 0, 0x2b2f36, 0x6e96c4, "Faster computers and better CAD: Define, Concept and Industrialise go quicker.");
            Kit("printer", "Desktop 3D printer", 1, 1, 1200, 0, 0xe8e4dc, 0xe0703a, "Prototypes in days, not weeks: Prototype goes quicker and the print bureau bills halve.");
            Kit("resin", "Resin printer", 1, 1, 2800, 20, 0x3a3f48, 0xf0a030, "Fine detail you can put in people's hands: better prototypes, and fewer bureau bills.");
            Kit("workshop", "Workshop bench: CNC, laser cutter, sewing machine", 2, 1, 6500, 30, 0x8a6a48, 0x9aa3ad, "Works-like prototypes in-house (no bureau bills with a 3D printer too), and soft goods.");
            Kit("ebench", "Electronics bench", 2, 1, 4500, 40, 0x5a6470, 0x58c070, "Oscilloscope, soldering, power supplies: clients bring electromechanical and connected products.");
            Kit("testlab", "Test lab: drop tower and climate chamber", 2, 2, 9000, 50, 0xd8dce0, 0x3a6aa0, "Verify in-house: almost no test-house bills, and it finds hidden problems far sooner. Medical work too.");
            Kit("photo", "Photo corner", 2, 1, 2500, 30, 0xf4f4f4, 0xfff2c8, "Good pictures sell products: Launch goes quicker and builds a stronger brand.");
            Style(Catalog.Floors, "boards", "Painted boards", 0, 0xC8B89A, 0xBEAE90);
            Style(Catalog.Floors, "concrete", "Polished concrete", 600, 0x8c8c8c, 0x828282);
            Style(Catalog.Walls, "white", "White", 0, 0xF2F0EA, 0xE6E2D8);
            Style(Catalog.Walls, "slate", "Slate grey", 300, 0x5a6470, 0x4e5864);
        }

        static void Item(string id, string name, string model, ItemFn fn, int w, int h, int cost, int capacity, int comfort, uint c1, uint c2, string blurb, int unlockDay = 0, bool walkable = false, bool glow = false) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = model, Fn = fn, W = w, H = h, Cost = cost, Capacity = capacity, Comfort = comfort, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Walkable = walkable, Glow = glow, Vibe = new float[Axis.Count], Themes = new string[0] });
        static void Kit(string id, string name, int w, int h, int cost, int unlockDay, uint c1, uint c2, string blurb) =>
            Catalog.AddItem(new ItemDef { Id = id, Name = name, Model = id, Fn = ItemFn.Decor, Cat = "Kit", W = w, H = h, Cost = cost, Color = c1, Color2 = c2, Blurb = blurb, UnlockRep = unlockDay, Vibe = new float[Axis.Count], Themes = new string[0] });
        static void Style(List<StyleDef> list, string id, string name, int cost, uint c1, uint c2) =>
            list.Add(new StyleDef { Id = id, Name = name, Cost = cost, Color = c1, Color2 = c2, Vibe = new float[Axis.Count], Themes = new string[0] });
    }
}
