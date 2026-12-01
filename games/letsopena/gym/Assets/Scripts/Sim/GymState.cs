using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Gym.Sim
{
    [Serializable]
    public class GymRecord
    {
        public int day;
        public int visits, waited, gaveUp, classes, classPlaces, joined, left, pt;
        public float fees, ptIncome, bar, barCost, upkeep, wages, rent, profit, satisfaction;
        public int members;
        public string weather;
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public string busiest, worst;
    }

    /// The gym's save (series task Y1): the shared premises fields come from the engine. Members are counted by
    /// kind (fractions carry over), and each kind has its own mood, which drives who cancels.
    [Serializable]
    public class GymState : PremisesState
    {
        public int version = 1;
        public string gymName = "Ironworks Gym";
        public float fee = 32f;                     // a month
        public float[] members = new float[6];
        public float[] mood = new float[6];         // recent satisfaction by kind, 0..100
        public float[] awareness = new float[6];
        public List<GymRecord> history = new List<GymRecord>();
        public float cleanliness = 80;
        public int music = 1;                       // 0 none, 1 radio, 2 workout mixes
        public bool[] classTimes = { true, false, true, true };   // 07:00, 12:30, 18:00, 19:30
        public int bestMembers;
        public int MembersTotal() { float t = 0; foreach (var m in members) t += m; return (int)Math.Round(t); }
    }
}
