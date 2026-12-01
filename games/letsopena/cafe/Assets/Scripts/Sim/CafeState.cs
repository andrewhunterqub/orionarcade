using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Cafe.Sim
{
    [Serializable]
    public class MenuItem
    {
        public string id;
        public bool on = true;
        public float price;
        public int soldToday;
    }

    [Serializable]
    public class DayRecord
    {
        public int day;
        public int customers, served, walkouts, noSeat, pours, perfectPours, freeCoffees;
        public float takings, cogs, wages, rent, profit, satisfaction;
        public string weather;
        public List<int> segCounts = new List<int>();
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public string best, worst; // the top seller and the biggest complaint
    }

    /// The café's save (series task C1): the shared premises fields come from the engine.
    [Serializable]
    public class CafeState : PremisesState
    {
        public int version = 1;
        public string cafeName = "The Corner Café";
        public List<MenuItem> menu = new List<MenuItem>();
        public List<DayRecord> history = new List<DayRecord>();
        public float[] awareness = new float[6];  // per segment, 0..1: how many of them know you're here
        public int laptopPolicy;                   // 0 laptops welcome, 1 no laptops 12-2, 2 minimum spend for laptops
        public float cleanliness = 80;
        public int music;                          // 0 none, 1 acoustic, 2 upbeat
        public bool wifi;                          // free Wi-Fi (task C4): more remote workers, and laptops stay longer
        public bool loyalty;                       // stamp cards: every tenth coffee free, people come back more
        public int customersTotal, bestDay;
        public float takingsTotal;
        public bool tutorialDone;

        public MenuItem Menu(string id) => menu.Find(m => m.id == id);
    }
}
