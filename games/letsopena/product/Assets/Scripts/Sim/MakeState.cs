using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Make.Sim
{
    /// A hidden risk in a product (DESIGN.md 5). Hidden until found (cheap to fix) or until it surfaces (dear).
    [Serializable]
    public class RiskCard
    {
        public string id;
        public int made;            // the stage it was left in
        public bool found;          // found and fixed before it surfaced
        public bool surfaced;       // turned up by itself
        public bool inherited;      // the client's own earlier work left it there (missing it costs you less)
    }

    /// A product moving through the stages. In this first version every project is a client's.
    [Serializable]
    public class Project
    {
        public int id;
        public string engagement, client, product, family, segment;
        public int from, to;            // the stages this job covers
        public int stage;               // the stage it's in now
        public float work, need;        // person-days done and needed in this stage (need grows when risks are fixed)
        public float quality = 55;      // 0..100: how good the work has been
        public float fee, paid;
        public int startDay, dueDay;
        public bool atGate;             // the stage's work is done: waiting for the player to move on
        public bool done;
        public List<int> team = new List<int>();
        public List<RiskCard> risks = new List<RiskCard>();
        public int found, surfaced;
        public float[] stats = new float[Stat.Count];   // what the product is like (0..100 each)
        public bool own;                // the studio's own product (no fee; the studio pays for everything and keeps the margin)
        public int upgradeOf;           // an upgrade: the project whose product is on sale (0 for a new product)
        public float scale = 1f;        // how much of each stage's usual work it needs (upgrades carry over most of the evidence)
        public int handsOnDay = -1;     // the last day you did a hands-on activity on it (one a day)
        public float Evidence => need <= 0 ? 1f : Math.Min(1f, work / need);
        public int Hidden => risks.FindAll(r => !r.found && !r.surfaced).Count;
    }

    /// A product on sale (DESIGN.md 9): for now, a client's, after you've handed it over. It sells for twelve weeks;
    /// how well depends on how much its segment likes it, and anything still hidden in it shows in returns and reviews.
    [Serializable]
    public class Sale
    {
        public int project, launchDay, weeks;
        public string client, product, family, segment;
        public float appeal, forecast, units, returns, revenue, share;   // share: how much of the product was the studio's work (0..1)
        public float returnRate;
        public bool demandFlaw, ended;
        // The studio's own products (build step P4): stock, cost and profit. They sell for as long as people buy them.
        public bool own, reorder = true;
        public float stock, incoming, unitCost, profit, lost;
        public string verdict;          // "hit", "flop" or "" once it's ended
        public int upgrades;            // upgrades put in as running changes
        public List<float> weekly = new List<float>();
    }

    /// A client brief on offer this week.
    [Serializable]
    public class Brief
    {
        public string engagement, client, product, family, segment;
        public float fee;
        public int days;                // how long they'll give you
        public int upgradeOf;           // an upgrade to a product you worked on before (a repeat client)
    }

    /// Something a client finds out later, after you've handed over (a risk you didn't find).
    [Serializable]
    public class Callback
    {
        public int day;
        public string client, product, risk;
        public bool inherited, own;
    }

    [Serializable]
    public class DayRecord
    {
        public int day;
        public float fees, boughtIn, fixes, wages, rent, profit;
        public float sales, stock;      // own products: takings, and what went on tooling and stock
        public string weather;
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public List<Review> customers = new List<Review>();     // what buyers are saying about the products on sale
    }

    [Serializable]
    public class MakeState : PremisesState
    {
        public int version = 1;
        public List<Project> projects = new List<Project>();
        public List<Brief> offers = new List<Brief>();
        public List<Callback> callbacks = new List<Callback>();
        public List<DayRecord> history = new List<DayRecord>();
        public List<Sale> sales = new List<Sale>();
        public int hits, ownHits, launched;
        public int handsOn;                                 // hands-on activities played
        public List<string> played = new List<string>();   // which of them (ids)
        public float salesTotal;
        public int nextProject = 1, delivered, deliveredClean;
        public float feesTotal;
        public string studioName = "Your studio";
        public int premises;            // 0 the spare room (room for 3); bigger premises come with the investment ladder (step P4)
    }
}
