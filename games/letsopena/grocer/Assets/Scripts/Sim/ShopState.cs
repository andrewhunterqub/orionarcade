using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Shop.Sim
{
    /// One range of stock (series task G2): what's on the shelves, what's ordered for tomorrow, the markup.
    [Serializable]
    public class StockLine
    {
        public string id;
        public int stock;          // units out in the shop
        public int order;          // units arriving tomorrow morning
        public float markup = 0.6f;
        public int soldToday, missedToday, spoiledLast, deliveredLast;
    }

    [Serializable]
    public class ShopRecord
    {
        public int day;
        public int customers, served, walkouts, units, missed, spoiled, stolen;
        public float takings, stockCost, wages, rent, profit, satisfaction;
        public string weather;
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public string best, gap;
    }

    /// The shop's save (series task G1): the shared premises fields come from the engine.
    [Serializable]
    public class ShopState : PremisesState
    {
        public int version = 1;
        public string shopName = "Patel's Corner Shop";
        public List<StockLine> stock = new List<StockLine>();
        public string offer = "";   // the range on special offer (task G4): a quarter off, and people come in for it
        public List<ShopRecord> history = new List<ShopRecord>();
        public float[] awareness = new float[6];
        public int customersTotal, bestDay;
        public float takingsTotal;

        public StockLine Line(string id) => stock.Find(l => l.id == id);
    }
}
