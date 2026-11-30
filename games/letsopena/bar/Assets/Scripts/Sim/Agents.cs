using System.Collections.Generic;
using Orion.LetsOpenA;

namespace Loab.Sim
{
    public enum CState { Entering, ToBar, Queue, Ordering, ToSeat, Seated, Standing, ToToilet, ToiletQueue, InToilet, ToGame, Playing, Leaving, Gone }

    public enum Note
    {
        WaitedLong, GaveUpQueue, LovedDrink, BadDrink, OutOfStock, Pricey, Bargain, Dirty, NoSeat, ComfySeat,
        LovedVibe, HatedVibe, LovedEvent, EventBombed, ToiletQueue, NoToilet, FriendlyStaff, GrumpyStaff,
        RowdyNearby, Slipped, Dog, Games, Screens, LovedMusic, HatedMusic, HappyHour, ShownDoor, Crowded, Regular,
        Refused, LovedFood, BadFood, FoodSlow, NoTableToEat, Count,
    }

    public sealed class Customer
    {
        public int id;
        public Seg seg;
        public SegmentDef def;
        public Regular regular;
        public string name;
        public uint shirt, skin, hair;
        public bool tall;

        public float x, y;                 // position in cell units (cell centre = integer coords)
        public List<Cell> path;
        public int pathIdx;
        public CState state;
        public float timer;                // generic countdown in game minutes
        public float arrivedAt, maxStay;

        public float budget, spent;
        public int drinks, alcoholic;
        public float mood = 60, moodSum, moodSamples;
        public float thirst = 0.8f, bladder, fun = 0.5f;
        public float patience;

        public int barPoint = -1;          // index into Service.BarPoints when queueing
        public int seatItem, seatSlot = -1;
        // Outdoor seating (owner request: garden and rooftop customers walk there). outLeg: walking from the back
        // door to the outdoor seat; backLeg: walking from outside back to the door before going elsewhere.
        public int outdoorSeat = -1;
        public float elev;                 // height above the bar floor (the rooftop is up on next door's roof)
        public bool outLeg, backLeg;
        public Cell pendingTarget;
        public Cell standCell;
        public int gameItem, toiletItem;
        public DrinkDef drink;             // what they're holding / ordered
        public float drinkLeft;            // minutes left on current drink
        public float queueStart;
        public bool rowdy, watching, paidTicket, refused;
        public float grime;                // how much dirt they've put up with this visit (see Service.MinuteTick)
        public float slowWait;             // minutes of waiting beyond what they'd call reasonable, this visit
        public float crushed;              // minutes spent in a packed room this visit
        public float rowdyFor;
        // Food (Phase 8, F3): 0 not eating, 1 waiting for a hot dish, 2 eating.
        public int foodState;
        public DishDef dish;
        public float foodLeft, foodOrderedAt, foodQuality;
        public int courses;                // hot dishes eaten tonight (a dessert can follow a main)
        public bool diner;                 // a supper-club guest: set menu, paid by ticket (F6)

        public readonly bool[] notes = new bool[(int)Note.Count];
        public string thought;
        public float thoughtTime;

        public bool Inside => state != CState.Entering && state != CState.Gone;
        public bool Has(Note n) => notes[(int)n];
        public void Mark(Note n) => notes[(int)n] = true;
        public float Satisfaction => moodSamples > 0 ? moodSum / moodSamples : mood;
    }

    public sealed class StaffAgent
    {
        public StaffMember m;
        public float x, y;
        public bool present;
        public float arriveAt;
        public int barPoint = -1;          // bartender: which service point they're at
        public Customer serving;
        public float workLeft;
        public string activity = "Waiting";
        public int served;
        public float busyMinutes;
        // Floor staff
        public List<Cell> path;
        public int pathIdx;
        public Incident task;
        public readonly List<Incident> carry = new List<Incident>(); // more plates in hand (Phase 8): delivered one after another
        public float taskTimer;
        public bool IsOwner;
        /// Tonight's job: -1 = their usual role, 0 = behind the bar, 1 = on the floor (task L3).
        public int duty = -1;
        public int Duty => duty >= 0 ? duty : (m != null ? m.role : 0);
    }

    public enum IncidentKind { Spill, Glasses, Toilet, Rowdy, Plate }

    public sealed class Incident
    {
        public int id;
        public IncidentKind kind;
        public Cell cell;
        public float time;
        public int count;          // glasses on this spot
        public int itemUid;        // toilet / table
        public Customer customer;  // rowdy
        public bool claimed, resolved;
        public float retryAt;      // staff back off from incidents they couldn't reach
    }

    public sealed class ServiceMessage
    {
        public float time;
        public string text;
        public int kind; // 0 info, 1 good, 2 bad, 3 event, 4 mentor
        public bool hasCell;
        public Cell cell;
    }
}
