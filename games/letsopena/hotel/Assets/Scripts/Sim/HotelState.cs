using System;
using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Hotel.Sim
{
    /// A booking that's checked in (series task H3): which room, how many nights are left, how it's going.
    [Serializable]
    public class Stay
    {
        public int id, room, crowd, party, nightsLeft, nights;
        public float rate, sat = 72;
        public bool breakfast;
        public string name;
    }

    [Serializable]
    public class RoomStatus
    {
        public int uid;
        public bool dirty;
    }

    [Serializable]
    public class HotelRecord
    {
        public int day;
        public int arrivals, departures, turnedAway, roomsSold, rooms, breakfasts, waited;
        public float rooms_, roomTakings, breakfastTakings, cleaning, wages, rent, profit, satisfaction;
        public string weather;
        public List<string> moments = new List<string>();
        public List<Review> reviews = new List<Review>();
        public string worst;
        public float Occupancy => rooms > 0 ? roomsSold / (float)rooms : 0;
    }

    /// The hotel's save (series task H1): the shared premises fields come from the engine.
    [Serializable]
    public class HotelState : PremisesState
    {
        public int version = 1;
        public string hotelName = "The Albany";
        public float[] rates = { 85, 130, 175, 280 };
        public List<Stay> stays = new List<Stay>();
        public List<RoomStatus> roomStatus = new List<RoomStatus>();
        public List<HotelRecord> history = new List<HotelRecord>();
        public float[] awareness = new float[5];
        public bool breakfast = true;
        public float breakfastPrice = 14f;
        public int nextStay = 1, guestsTotal;
        public float takingsTotal;

        public RoomStatus Room(int uid) { var r = roomStatus.Find(x => x.uid == uid); if (r == null) { r = new RoomStatus { uid = uid }; roomStatus.Add(r); } return r; }
    }
}
