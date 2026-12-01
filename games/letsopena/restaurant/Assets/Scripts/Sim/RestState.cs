using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Rest.Sim
{
    [Serializable]
    public class MenuDish
    {
        public string id;
        public bool on = true;
        public float price;
        public int soldToday;
        public float soldAvg;   // a running average of a day's sales (menu engineering, task R4)
    }

    [Serializable]
    public class ServiceRecord
    {
        public int day;
        public int parties, covers, walkouts, turnedAway, courses;
        public float takings, cogs, wages, rent, profit, satisfaction, foodScore;
        public string weather;
        public List<int> crowdCounts = new List<int>();
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public string best, worst;
    }

    /// The restaurant's save (series task R1): the shared premises fields come from the engine.
    [Serializable]
    public class RestState : PremisesState
    {
        public int version = 1;
        public string restName = "Marlowe's";
        public List<MenuDish> menu = new List<MenuDish>();
        public List<ServiceRecord> history = new List<ServiceRecord>();
        public float[] awareness = new float[6];
        public int produce = 1;          // 0 basic, 1 local, 2 premium ingredients
        public int music;                // 0 none, 1 jazz, 2 upbeat
        public float cleanliness = 85;
        public int coversTotal, bestCovers;
        public float takingsTotal;
        public int guideStars;           // the (fictional) city food guide: 0 to 3

        public MenuDish Menu(string id) => menu.Find(m => m.id == id);
    }
}
