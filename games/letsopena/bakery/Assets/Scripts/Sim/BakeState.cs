using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Bake.Sim
{
    /// One line of the bake plan (series task B3): how many to bake tomorrow, at what price, and how today went.
    [Serializable]
    public class BakeLine
    {
        public string id;
        public int plan;                  // items to bake
        public float price;
        public int baked, sold, wholesale, left;
    }

    [Serializable]
    public class BakeRecord
    {
        public int day;
        public int customers, served, walkouts, disappointed, baked, sold, wasted;
        public float takings, wholesale, cogs, wages, rent, profit, satisfaction, quality;
        public string weather;
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public string best, soldOut;
    }

    /// The bakery's save (series task B1): the shared premises fields come from the engine.
    [Serializable]
    public class BakeState : PremisesState
    {
        public int version = 1;
        public string bakeryName = "Hollins & Daughter";
        public List<BakeLine> lines = new List<BakeLine>();
        public List<BakeRecord> history = new List<BakeRecord>();
        public float[] awareness = new float[5];
        public bool markdown = true;               // half price on what's left after 13:00
        public List<string> wholesale = new List<string>();   // standing orders taken on
        public List<string> wholesaleLost = new List<string>(); // orders that walked after too many short deliveries
        public List<int> wholesaleMisses = new List<int>();     // short deliveries per order, same order as `wholesale`
        public int customersTotal, bestDay;
        public float takingsTotal;

        public BakeLine Line(string id) => lines.Find(l => l.id == id);
    }
}
