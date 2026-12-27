using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    // All mutable simulation state (DataSchemas.md section 2). Public fields only, so the
    // hasher and the save serializer cover every field by reflection. Fields marked
    // [NonSerialized] are derived caches that are rebuilt on load and are not hashed.

    public sealed class TowerState
    {
        public ClockState Clock = new ClockState();
        public RngState Rng = new RngState();
        /// <summary>Which goods rules the tower was last run under: 0 from before a second input shelf and a fleet existed (Formulas.md 84), 1 since. A save marked 0 has those shelves filled once when it is loaded.</summary>
        public int GoodsRules;
        public GridState Grid = new GridState();
        public int NextRoomId = 1;
        public int NextTransportId = 1;
        public int NextBatchId = 1;
        public int NextCommandId = 1;
        /// <summary>Sorted by Id.</summary>
        public List<RoomState> Rooms = new List<RoomState>();
        /// <summary>Global cell indices of cells with floor plate, sorted ascending. Plate lies under rooms, corridors and shafts.</summary>
        public List<int> FloorCells = new List<int>();
        /// <summary>Sorted by Id.</summary>
        public List<TransportState> Transports = new List<TransportState>();
        /// <summary>Sorted by Id.</summary>
        public List<BatchState> Batches = new List<BatchState>();
        public List<VisitState> Visits = new List<VisitState>();
        public VisitorState Visitors = new VisitorState();
        public EconomyState Economy = new EconomyState();
        public DemandState Demand = new DemandState();
        public List<Command> PendingCommands = new List<Command>();
        /// <summary>Unlocks granted so far (see <see cref="Unlocks"/>).</summary>
        public List<string> Unlocked = new List<string>();
        /// <summary>Research points (Formulas.md 53). An older save reads as none.</summary>
        public ResearchState Research = new ResearchState();
        /// <summary>The scenario being played (Formulas.md 66). An older save and a sandbox read as none.</summary>
        public ScenarioState Scenario = new ScenarioState();
        /// <summary>What the owner holds (Formulas.md 69). An older save holds nothing.</summary>
        public EstateState Estate = new EstateState();
    }

    /// <summary>The owner's holdings (Formulas.md 69): pieces bought with the tower's money, kept or sold again.</summary>
    public sealed class EstateState
    {
        /// <summary>Fixed when the tower is made. Prices wander and lots come up as a pure function of it and the day, so nothing else needs saving.</summary>
        public ulong Seed;
        /// <summary>In the order they were bought.</summary>
        public List<HeldPiece> Pieces = new List<HeldPiece>();
        /// <summary>Precious resources, by the unit (Formulas.md 71). One entry a resource held.</summary>
        public List<HeldStock> Stock = new List<HeldStock>();
        /// <summary>Seawall bonds held, at face value (Formulas.md 74). They trade at par and pay a coupon a day.</summary>
        public long Bonds;
        /// <summary>Pieces being made in the tower (Formulas.md 77), in the order they were asked for. A sector works on its first.</summary>
        public List<OpenOrder> Orders = new List<OpenOrder>();
        /// <summary>Racks of compute (Formulas.md 78): how many, and the sum of their health (1 each when new, less every day).</summary>
        public int Racks;
        public float RackHealth;
        /// <summary>As of the last daily run: racks' worth of compute made, the part the tower's own businesses used, and the share of their demand that covered.</summary>
        public float ComputeOutput;
        public float ComputeInside;
        public float ComputeCover;
        /// <summary>Training runs done (Formulas.md 79): each makes every rack a little more efficient, for good.</summary>
        public int TrainingRuns;
    }

    public sealed class FinanceState
    {
        /// <summary>Credit drawn and not yet repaid. It stays when a branch closes; only the limit falls.</summary>
        public long Credit;
        /// <summary>Sector funds (Formulas.md 75), by SectorKind with None for plain offices: the jobs the owner backs in each.</summary>
        public float[] Backed = new float[SectorKinds.Count];
        /// <summary>The share of each sector's jobs the owner wants to hold; the stake moves toward it a little each day.</summary>
        public float[] Target = new float[SectorKinds.Count];
        /// <summary>Each sector's profit a job a day, smoothed over one long cycle: what a fund is priced on.</summary>
        public float[] SmoothedPerJob = new float[SectorKinds.Count];
        /// <summary>True once the sector has had a business: its smoothing starts from that day's profit, not from nothing.</summary>
        public bool[] Seen = new bool[SectorKinds.Count];
        /// <summary>Days running that more jobs were backed than the cap allows.</summary>
        public int[] OverCapDays = new int[SectorKinds.Count];
    }

    public sealed class HeldStock
    {
        public string Id = "";
        public int Units;
        /// <summary>What the units still held cost, spread included. Selling some takes their share of it away.</summary>
        public long Paid;
    }

    /// <summary>A commission (Formulas.md 77): paid for in full when placed, and passed to the sector's businesses a day's share at a time.</summary>
    public sealed class OpenOrder
    {
        public string Id = "";
        public int OrderedDay;
        public int DaysLeft;
        public long Paid;
        /// <summary>What has reached the businesses so far. The rest comes back if the order is called off.</summary>
        public long Credited;
    }

    public sealed class HeldPiece
    {
        public string Id = "";
        public int BoughtDay;
        /// <summary>What was paid, spread included, so the window can show the gain or loss.</summary>
        public long Paid;
    }

    public enum ScenarioStatus
    {
        /// <summary>A sandbox: nothing to win and nothing to lose.</summary>
        None = 0,
        Running = 1,
        /// <summary>Every goal held at a day's close before the deadline. The game goes on as a sandbox.</summary>
        Won = 2,
        /// <summary>Lost. Nothing more can be built until the player chooses to play on.</summary>
        Lost = 3,
        /// <summary>Lost, and the player chose to keep the tower (Formulas.md 81). It goes on as a sandbox and is not judged again.</summary>
        PlayingOn = 4,
    }

    public enum ScenarioLoss
    {
        None = 0,
        /// <summary>The last day closed with a goal still unmet.</summary>
        OutOfTime = 1,
        /// <summary>A receivership term ran out with the loan unpaid (Formulas.md 52).</summary>
        Receivership = 2,
    }

    /// <summary>The scenario being played (Formulas.md 66), judged once a day after the books are settled.</summary>
    public sealed class ScenarioState
    {
        /// <summary>The scenario's id in the blueprints; empty in a sandbox.</summary>
        public string Id = "";
        public ScenarioStatus Status;
        public ScenarioLoss Loss;
        /// <summary>Days closed since the scenario began: it is judged at each close, and the last close is number DeadlineDays.</summary>
        public int DaysPlayed;
        /// <summary>Research points already earned when it began, so the goal counts only what was earned since.</summary>
        public float ResearchAtStart;
    }

    /// <summary>Research points (Formulas.md 53): earned by the day from staffed research rooms, spent on tech nodes.</summary>
    public sealed class ResearchState
    {
        public float Points;
        /// <summary>What was earned at the last daily run, and in all since the tower began.</summary>
        public float PerDay;
        public float Earned;
        /// <summary>Levels held of each standing programme (Formulas.md 68). A programme with no entry is at level 0.</summary>
        public List<ProgrammeLevel> Programmes = new List<ProgrammeLevel>();
    }

    public sealed class ProgrammeLevel
    {
        public string TechId = "";
        public int Level;
    }

    public sealed class ClockState
    {
        public long Tick;
    }

    public sealed class RngState
    {
        public ulong State;
    }

    public sealed class GridState
    {
        public int Columns;
        public int Rows;
        public int MinFloor;
        public int MaxFloor;
    }

    public struct FactorEntry
    {
        public FactorId Factor;
        public float Weight;
        public float Value;
    }

    public sealed class RoomState
    {
        public int Id;
        public string BlueprintId = "";
        public int Column;
        public int Row;
        public int Floor;
        public int Rotation;
        /// <summary>Flipped left to right so its door clears a shaft standing in front of the usual door cell. Chosen when the room is built.</summary>
        public bool Mirrored;
        /// <summary>Width in cells of a stretched room (a lobby); 0 means the blueprint's width.</summary>
        public int StretchWidth;
        /// <summary>The interior the current tenant brought: 1 to the blueprint's InteriorStyles, picked at move-in. 0 when the room has never been let or has no styles.</summary>
        public int Interior;
        /// <summary>How many ticks later (or, negative, earlier) than the schedule curves this tenant keeps its day. Picked at move-in.</summary>
        public int ScheduleOffset;
        public int BuiltOnDay;
        public OccupancyState Occupancy;
        public bool Reachable = true;
        public bool DemolishWhenVacant;

        // The cohort. Every person is in exactly one of: Present (in this room), Outside (left the
        // tower through an entrance), AtVisit (inside another room as a visitor) or a trip batch.
        public int OccupantCount;
        public int Present;
        public int Outside;
        public int AtVisit;
        /// <summary>Other cohorts' people currently visiting this room.</summary>
        public int Visitors;
        /// <summary>One per schedule curve of the archetype; carries fractions between ticks.</summary>
        public float[] TripAccumulators = new float[0];

        public float MoveInProgress;
        public int VacatedOnDay = -1;
        public float Grievance;
        public bool WarningActive;
        /// <summary>Jobs the room has hired: its job slots less those it has let go or not yet hired (Formulas.md 29).</summary>
        public float Headcount { get { return Def.JobSlots * (1f - Unhired); } }
        public float Satisfaction;
        public float Desirability;
        /// <summary>Tenant tier less one, so a new or old save reads as tier 1 (Formulas.md 7.5).</summary>
        /// <summary>0 as built, 1 worn out. Raises upkeep, and above WearNuisanceStart lowers the quiet score; maintenance coverage repairs it (Formulas.md 10).</summary>
        public float Wear;
        /// <summary>Repair work still to do on a fault, in technician days; 0 while the room works (Formulas.md 46).</summary>
        public float Fault;
        /// <summary>Days the current fault has lasted, and the work it started with.</summary>
        public float FaultDays;
        public float FaultWork;
        /// <summary>Derived: how the last daily run found the repair going, for the inspector. Not saved.</summary>
        [NonSerialized] public RepairDay Repair;
        /// <summary>Derived each day, not saved (Formulas.md 59). A home: the share of its working residents who have matching work within their reach. A workplace: skilled residents of its type living within their reach of it.</summary>
        [NonSerialized] public float NearWorkShare;
        [NonSerialized] public float LocalStaff;
        /// <summary>Education (Formulas.md 63), worked out each day: for a home, what a school and a university in reach add to its skilled shares; for a laboratory, what a university adds to its research.</summary>
        [NonSerialized] public float TaughtVocational;
        [NonSerialized] public float TaughtHigher;
        [NonSerialized] public float StudyGain;
        /// <summary>For a home: the rent premium its school and university earn it (Formulas.md 63), as a share of rent.</summary>
        [NonSerialized] public float TaughtRentPremium;
        /// <summary>For a room that teaches: the working residents (and for a university the laboratory staff) who look to it, against its capacity.</summary>
        [NonSerialized] public float Students;
        [NonSerialized] public float ResearchStaffTaught;
        public int TierIndex;
        /// <summary>Share of the room's job slots a business has not hired, 0 to 1 less MinHeadcountShare. Zero means every job is hired, so an older save reads as fully hired (Formulas.md 29).</summary>
        public float Unhired;
        /// <summary>A business's profit a day, smoothed over a few days so one dear delivery is not a bad week (Formulas.md 82). Zero for a new tenant and in an older save.</summary>
        public float ProfitTrend;
        /// <summary>Days of losses counted against a business, a full day for a loss the size of its rent (Formulas.md 82). It leaves at LossGraceDays.</summary>
        public float Losses;
        /// <summary>The last incident in the room (Formulas.md 83): which day (-1 for none), what it was, how well it was answered (0 to 1), by which room (-1 for the city's services) and what it cost the tower.</summary>
        public int IncidentDay = -1;
        public IncidentKind IncidentKind;
        public float IncidentCover;
        public int IncidentResponder = -1;
        public long IncidentCost;
        /// <summary>How shaken the tenant still is by a badly answered incident, 0 to 1; it fades over IncidentMemoryDays (Formulas.md 83).</summary>
        public float IncidentHurt;
        /// <summary>Goods on the shelves, in units, 0 to the blueprint's StockCapacity (Formulas.md 34). A shop from before goods existed starts full.</summary>
        public float Stock;
        /// <summary>Goods ordered and on their way with porters, in units.</summary>
        public float OnOrder;
        /// <summary>How well stocked the shelves look to a customer, 0 to 1; 1 for a room that sells no goods.</summary>
        public float StockFactor(BalanceDef balance)
        {
            if (!Def.UsesGoods) return 1f;
            if (Def.GoodsPerVisit > 0f && Stock < Def.GoodsPerVisit) return 0f;
            return SimMath.Smoothstep(0f, balance.LowStockShare, Stock / Def.StockCapacity);
        }
        /// <summary>A shared kitchen (Formulas.md 51): the staff meals it cooked at the last daily run. Sets how much food it uses by the hour.</summary>
        public float MealsYesterday;
        /// <summary>A maker's input shelf (Formulas.md 44): units of its InputKind held, and on their way with porters.</summary>
        public float InputStock;
        public float InputOnOrder;
        /// <summary>The second input shelf (Formulas.md 84), for a maker that needs two kinds.</summary>
        public float InputStock2;
        public float InputOnOrder2;
        public float InputStockOf(int slot) { return slot == 1 ? InputStock2 : InputStock; }
        public float InputOnOrderOf(int slot) { return slot == 1 ? InputOnOrder2 : InputOnOrder; }
        public void AddInputStock(int slot, float units) { if (slot == 1) InputStock2 += units; else InputStock += units; }
        public void AddInputOnOrder(int slot, float units)
        {
            if (slot == 1) InputOnOrder2 = Math.Max(0f, InputOnOrder2 + units); else InputOnOrder = Math.Max(0f, InputOnOrder + units);
        }
        /// <summary>A tenant maker: what it made, and what its staff could have made with room on the shelf, today and yesterday (Formulas.md 43).</summary>
        public float MadeToday;
        public float MadeYesterday;
        public float CouldMakeToday;
        public float CouldMakeYesterday;
        /// <summary>
        /// A maker earns by what it makes (Formulas.md 43). Unsold goods build up on its shelf, production slows as the shelf fills and
        /// halts when it is full, and revenue falls with it: 1 when it made all it could yesterday, down to HaltedRevenueShare when it made nothing.
        /// </summary>
        public float OutputFactor(BalanceDef balance)
        {
            if (!Def.IsProducer || Def.RevenuePerStaff <= 0 || CouldMakeYesterday <= 0f) return 1f;
            return SimMath.Lerp(balance.HaltedRevenueShare, 1f, SimMath.Clamp01(MadeYesterday / CouldMakeYesterday));
        }
        /// <summary>How fast a tenant maker works for the room left on its shelf: full speed until FullShelfStartShare, slowing smoothly to a halt when full.</summary>
        public float ShelfRoomFactor(BalanceDef balance)
        {
            if (Def.StockCapacity <= 0f) return 1f;
            return 1f - SimMath.Smoothstep(balance.FullShelfStartShare, 1f, Stock / Def.StockCapacity);
        }
        /// <summary>The part of Stock that was made in the tower (Formulas.md 37). It moves with the goods.</summary>
        public float StockInside;
        /// <summary>Waste waiting to be carted out, in units (Formulas.md 37).</summary>
        public float Waste;
        /// <summary>Of that waste, what collection carts already on their way will take (Formulas.md 42).</summary>
        public float WasteOnCall;
        /// <summary>What the shop paid for goods delivered today and yesterday.</summary>
        public long GoodsCostToday;
        public long GoodsCostYesterday;
        /// <summary>A maker: units it sent out of the tower today and yesterday (Formulas.md 43).</summary>
        public float ExportedToday;
        public float ExportedYesterday;
        /// <summary>How clean the room looks to a customer: 1 until waste passes DirtyStartShare of its capacity, down to 1 less DirtyMaxPenalty.</summary>
        public float CleanFactor(BalanceDef balance)
        {
            if (Def.WasteCapacity <= 0f || Def.GoodsPerVisit <= 0f) return 1f;
            return 1f - balance.DirtyMaxPenalty * SimMath.Smoothstep(balance.DirtyStartShare, balance.DirtyFullShare, Waste / Def.WasteCapacity);
        }
        /// <summary>Takes goods off the shelves, the tower-made part in proportion.</summary>
        public void TakeStock(float units)
        {
            if (units <= 0f || Stock <= 0f) return;
            if (units > Stock) units = Stock;
            StockInside = Math.Max(0f, StockInside - units * (StockInside / Stock));
            Stock -= units;
            if (StockInside > Stock) StockInside = Stock;
        }
        /// <summary>Derived, for the inspector and the levy: the business's day as worked out at the last daily run (Formulas.md 29).</summary>
        [NonSerialized] public BusinessDay Business;
        /// <summary>Derived, for the inspector (Formulas.md 89). A relay: the links it carried at the last daily run, what it could carry, and the part of that its systems operations staff added.</summary>
        [NonSerialized] public float LinksYesterday;
        [NonSerialized] public float LinkCapacityYesterday;
        [NonSerialized] public float OpsLinksYesterday;
        /// <summary>Days toward the next tier up (positive) or down (negative). The tier changes at the dwell.</summary>
        public int TierProgressDays;
        /// <summary>Kept after a move-out so the player can see why.</summary>
        public List<FactorEntry> LastBreakdown = new List<FactorEntry>();
        public FactorId TopFactor;

        // Trip statistics: sums for the current period, and the smoothed values.
        public long TripTicksSum;
        public int TripsCompleted;
        public int TripsFailed;
        public bool HasTripStats;
        public float AvgTripTicks;
        public float FailedTripShare;

        public int PeakPresentToday;
        public float Attendance = 1f;
        public int VisitsToday;
        public int VisitsYesterday;
        public bool HasVisitStats;

        /// <summary>Derived, for the inspector: each nuisance kind averaged over the room's cells, 0 to 1 (Formulas.md 4). Refreshed whenever the layout changes.</summary>
        [NonSerialized] public float[] Nuisance = new float[NuisanceKinds.Count];
        /// <summary>Derived: sensitivity-weighted mean of <see cref="Nuisance"/>. 0 for a room nothing bothers.</summary>
        [NonSerialized] public float NuisanceLoad;
        /// <summary>Derived (Formulas.md 85): the load from what is heard by day and from what is heard at night, before how much the tenant minds each.</summary>
        [NonSerialized] public float NuisanceLoadDay;
        [NonSerialized] public float NuisanceLoadNight;
        /// <summary>Derived, for the inspector: the component scores and the target the desirability is approaching (Formulas.md 5). Set when the hourly update has run.</summary>
        /// <summary>Derived: coverage of each service kind, 0 to 1, and whether that kind counts for this room (it needs it and some facility of that kind exists).</summary>
        [NonSerialized] public float[] Coverage = new float[ServiceKinds.Count];
        [NonSerialized] public bool[] CoverageCounts = new bool[ServiceKinds.Count];
        /// <summary>
        /// The room's service and amenity scores as of the top of the hour, and whether each counts (Formulas.md 21, 23).
        /// Saved (format 9): rooms take their desirability step at different ticks of the hour, and a tower loaded
        /// mid-hour must step the rest with the same scores.
        /// </summary>
        public float ServiceScore;
        public float AmenityScore;
        public bool HasAmenityScore;
        public bool HasServiceScore;
        [NonSerialized] public float HeightScore;
        [NonSerialized] public float AccessScore;
        [NonSerialized] public float QuietScore = 1f;
        [NonSerialized] public float DesirabilityTarget;
        [NonSerialized] public RoomDef Def;
        [NonSerialized] public CohortArchetypeDef Cohort;
        [NonSerialized] public int Width;
        [NonSerialized] public int Depth;
        [NonSerialized] public bool HasAccess;
        [NonSerialized] public int AccessColumn;
        [NonSerialized] public int AccessRow;
        /// <summary>Entrances: people who may still pass this tick.</summary>
        [NonSerialized] public int ThroughputLeft;
        /// <summary>Entrances: people who have come in through this one today. The parking fee is charged on them at the end of the day (Formulas.md 49).</summary>
        public int PassedToday;

        public int Tier { get { return TierIndex + 1; } }

        /// <summary>True while this room can take visitors: an occupied shop, or an amenity such as a garden, which never has a tenant.</summary>
        public bool TakesVisitors { get { return Def.VisitorCapacity > 0 && (Occupancy == OccupancyState.Occupied || Def.Category == RoomCategory.Structure) && Fault <= 0f; } }

        public CellRect Rect { get { return new CellRect(Column, Row, Floor, Width, Depth); } }

        /// <summary>Build cost or upkeep of the blueprint scaled to this room's width.</summary>
        public long Scaled(long blueprintAmount)
        {
            return StretchWidth > 0 && Def.Width > 0 ? blueprintAmount * StretchWidth / Def.Width : blueprintAmount;
        }
    }

    public struct QueueEntry
    {
        public int BatchId;
        public long EnqueuedTick;
    }

    public sealed class QueueState
    {
        public int Floor;
        /// <summary>+1 up, -1 down.</summary>
        public int Direction;
        public List<QueueEntry> Entries = new List<QueueEntry>();
        public int People;
        public float WaitEma;
        public long LastEmaTick;
        public long LastBoardTick;
        /// <summary>Whole-tick snapshot of the wait that routing uses, refreshed every RouteRefreshTicks.</summary>
        public int RoutingWait;
        /// <summary>Index of the car that has taken this call, or -1.</summary>
        public int ClaimCar = -1;
        public bool Overflowing;
    }

    /// <summary>Ids of the unlocks research grants (Formulas.md 53), and of the tech nodes that grant them. A debug command grants them too.</summary>
    public static class Unlocks
    {
        public const string DestinationControl = "unlock.destination_control";
        public const string ExpressElevator = "unlock.express_elevator";
        public const string TechDestinationControl = "tech.destination_control";
        public const string TechExpressElevator = "tech.express_elevator";
    }

    /// <summary>How a scheduled car answers calls in an hour (OD-18). Selective collective is what Automatic does.</summary>
    public enum DispatchType
    {
        /// <summary>Stops for every call in its direction of travel, then reverses.</summary>
        SelectiveCollective = 0,
        /// <summary>Serves calls in the order they were made: the oldest first, and on the way only calls made no later than the one it serves.</summary>
        Collective = 1,
        /// <summary>Takes one call, carries those riders, and takes the next only when empty. Passes everyone else.</summary>
        PushButton = 2,
        /// <summary>Riders give their floor at a kiosk and the group puts riders for the same or neighbouring floors in one car. Needs the destination control unlock.</summary>
        Destination = 3,
    }

    /// <summary>What a scheduled car gives priority to in an hour (OD-18). Cars of one shaft in the same mode work as a group.</summary>
    public enum TrafficMode
    {
        /// <summary>Nearest free car takes the nearest call in either direction. What Automatic does.</summary>
        TwoWay = 0,
        /// <summary>Empty cars return to the entry floor and leave it well filled.</summary>
        UpPeak = 1,
        /// <summary>Empty cars go to the farthest call towards the entry floor and collect on the way back.</summary>
        DownPeak = 2,
        /// <summary>Idle cars spread out, each parking in its own stretch of the shaft.</summary>
        Random = 3,
    }

    public sealed class CarState
    {
        public float Position;
        public int Direction;
        public float StopTicksLeft;
        public bool HasTarget;
        public int TargetFloor;
        public int TargetDirection;
        public List<int> Riders = new List<int>();
        public int RiderCount;
        /// <summary>Off Automatic: the player has given this car a schedule of its own (OD-18).</summary>
        public bool Scheduled;
        /// <summary>False means the car stays where it last stopped.</summary>
        public bool HasWaitingFloor;
        /// <summary>Where a scheduled car with no call goes to wait. Only read when <see cref="HasWaitingFloor"/> is set.</summary>
        public int WaitingFloor;
        /// <summary>A <see cref="TrafficMode"/> for each hour of a work day. Only read while <see cref="Scheduled"/>.</summary>
        public int[] WorkDayPlan = new int[24];
        /// <summary>The same for a rest day.</summary>
        public int[] RestDayPlan = new int[24];
        /// <summary>A <see cref="DispatchType"/> for each hour of a work day. Only read while <see cref="Scheduled"/>.</summary>
        public int[] WorkDayDispatch = new int[24];
        /// <summary>The same for a rest day.</summary>
        public int[] RestDayDispatch = new int[24];
        /// <summary>Collective: when the call this car is serving was first made. Calls made later are not picked up on the way.</summary>
        public long ServedCallTick;
        /// <summary>Up-peak: the tick until which this car holds its doors at the entry floor for more riders.</summary>
        public long DwellUntilTick;
        /// <summary>0 as built, 1 worn out. Raises the chance of a breakdown; a maintenance bay in reach of the shaft repairs it (Formulas.md 48).</summary>
        public float Wear;
        /// <summary>Repair work still to do on a fault, in technician days; 0 while the car runs. A broken car crawls at FaultSpeedShare of its speed.</summary>
        public float Fault;
        public float FaultDays;
        public float FaultWork;
        /// <summary>Derived: yesterday's repair work on this car, for the inspector. Not saved.</summary>
        [NonSerialized] public RepairDay Repair;
    }

    public struct ClimbState
    {
        public int BatchId;
        public float TicksLeft;
    }

    public sealed class TransportState
    {
        public int Id;
        public string BlueprintId = "";
        public int Column;
        public int Row;
        public int BottomFloor;
        public int TopFloor;
        public int CarCount;
        public bool Closing;
        public List<CarState> Cars = new List<CarState>();
        /// <summary>Elevators: two per floor, index (floor - BottomFloor) * 2 + (up ? 1 : 0). Stairs: index 0 down, 1 up.</summary>
        public List<QueueState> Queues = new List<QueueState>();
        public List<ClimbState> Climbers = new List<ClimbState>();
        /// <summary>Elevators: riders boarded in each hour of <see cref="StatsDay"/>, leaving the entry floor, going to it, and between other floors.</summary>
        public int[] RidersFromEntry = new int[24];
        public int[] RidersToEntry = new int[24];
        public int[] RidersBetween = new int[24];
        /// <summary>The same three for the day before.</summary>
        public int[] RidersFromEntryYesterday = new int[24];
        public int[] RidersToEntryYesterday = new int[24];
        public int[] RidersBetweenYesterday = new int[24];
        public int StatsDay;
        /// <summary>Elevators: floors the shaft passes without a door, so cars never stop there. Never the bottom, the top or the entry floor.</summary>
        public List<int> SkippedFloors = new List<int>();

        /// <summary>False for a floor the shaft passes without stopping.</summary>
        public bool Serves(int floor)
        {
            if (Def != null && Def.StopEvery > 0 && floor != BottomFloor && floor != TopFloor && floor != EntryFloor)
                return floor % Def.StopEvery == 0 || Def.ExtraStops.Contains(floor);
            return SkippedFloors.Count == 0 || !SkippedFloors.Contains(floor);
        }

        /// <summary>The floor a shaft's riders mostly arrive at: the ground floor if it stops there, otherwise the end nearest the ground.</summary>
        public int EntryFloor { get { return BottomFloor <= 0 && TopFloor >= 0 ? 0 : (BottomFloor > 0 ? BottomFloor : TopFloor); } }

        [NonSerialized] public TransportDef Def;
        [NonSerialized] public int FlowLeftUp;
        [NonSerialized] public int FlowLeftDown;

        public QueueState QueueAt(int floor, int direction)
        {
            if (Def.Kind == TransportKind.Stairs) return Queues[direction > 0 ? 1 : 0];
            return Queues[(floor - BottomFloor) * 2 + (direction > 0 ? 1 : 0)];
        }

        /// <summary>True if the shaft has a cell at this column, row and floor.</summary>
        public bool Covers(int column, int row, int floor)
        {
            return row == Row && floor >= BottomFloor && floor <= TopFloor && column >= Column && column < Column + Def.Width;
        }
    }

    public enum LegKind
    {
        Walk = 0,
        Ride = 1,
    }

    public struct RouteLeg
    {
        public LegKind Kind;
        public int TransportId;
        public int FromFloor;
        public int ToFloor;
        /// <summary>Cell the leg ends on (on ToFloor).</summary>
        public int ToColumn;
        public int ToRow;
        /// <summary>Walk legs: whole ticks the walk takes.</summary>
        public int Ticks;
    }

    public enum BatchPhase
    {
        Walking = 0,
        Queued = 1,
        Riding = 2,
        /// <summary>No route from where it stands. Retries on the routing cadence.</summary>
        Stranded = 3,
    }

    public sealed class BatchState
    {
        public int Id;
        public int Count;
        public int CohortRoomId;
        public int OriginRoomId;
        public int DestinationRoomId;
        public TripPurpose Purpose;
        /// <summary>Gave up and is going back to OriginRoomId.</summary>
        public bool Returning;
        public List<RouteLeg> Legs = new List<RouteLeg>();
        public int LegIndex;
        public int LegProgressTicks;
        public BatchPhase Phase;
        public int Column;
        public int Row;
        public int Floor;
        public long StartedTick;
        public long QueueEnterTick;
        public bool TriedReroute;
        public bool NeedsReplan;
        /// <summary>Porters only: waste they are carting out, in units, and the share of their load that was made in the tower (Formulas.md 37).</summary>
        public float Waste;
        public float InsideShare;
        /// <summary>Porters from a sanitation room, out to fetch waste: they carry no goods (Formulas.md 42).</summary>
        public bool Collecting;
        /// <summary>Porters taking a maker's surplus to a dock or the lobby, to leave the tower (Formulas.md 43).</summary>
        public bool Exporting;
        /// <summary>Porters bringing a maker its input, for the input shelf and not the shelf of what it makes (Formulas.md 44).</summary>
        public bool ForInput;
        /// <summary>Which input shelf the load is for: 0 the first, 1 the second (Formulas.md 84).</summary>
        public int InputSlot;
    }

    /// <summary>
    /// People from outside who come in to eat or shop and leave again (Formulas.md section 16).
    /// They belong to no room: their batches and visits carry <see cref="OutsideCohort"/> as the cohort.
    /// </summary>
    public sealed class VisitorState
    {
        /// <summary>The cohort id of a batch or visit made by outside visitors.</summary>
        public const int OutsideCohort = 0;
        /// <summary>The cohort id of a batch of porters carrying goods (Formulas.md 34). They belong to no room either.</summary>
        public const int FreightCohort = -1;

        /// <summary>Fraction of a visitor carried over between ticks.</summary>
        public float Accumulator;
        /// <summary>The day the daily counts below belong to.</summary>
        public int Day;
        /// <summary>Visitors in the tower now: walking, riding, queueing or in a shop.</summary>
        public int Inside;
        /// <summary>The size of today's pool, as last worked out, and the parts it was made from.</summary>
        public float PoolToday;
        public int Residents;
        public int Workers;
        public int ShopKinds;
        public int Connections;
        public int EnteredToday;
        public int EnteredYesterday;
        /// <summary>Visitors who turned back because the shop was full or shut, or the wait too long.</summary>
        public int TurnedBackToday;
        public int TurnedBackYesterday;
    }

    public struct VisitState
    {
        public int RoomId;
        public int CohortRoomId;
        public int Count;
        public long LeaveTick;
    }

    public enum LedgerCategory
    {
        Rent = 0,
        Upkeep = 1,
        TransportUpkeep = 2,
        StructuralUpkeep = 3,
        CharterFee = 4,
        Construction = 5,
        Interest = 6,
        /// <summary>The extra upkeep for elevator cars that are off Automatic.</summary>
        ScheduleSurcharge = 7,
        /// <summary>Cash added or taken through the debug console. Its own line, so a tested tower's books still add up and show it.</summary>
        Debug = 8,
        /// <summary>The tower's share of tenant businesses' revenue and shops' sales (Formulas.md 29).</summary>
        BusinessLevy = 9,
        /// <summary>What shops pay the tower for goods made in the tower (Formulas.md 37).</summary>
        GoodsSales = 10,
        /// <summary>What the tower pays to have waste taken away through a dock or the lobby (Formulas.md 42).</summary>
        WasteDisposal = 11,
        /// <summary>What the tower earns for handling goods its tenants export through a dock or the lobby (Formulas.md 43).</summary>
        ExportFees = 12,
        /// <summary>What the tower pays for goods its own facilities use: a clinic's devices (Formulas.md 43).</summary>
        FacilitySupplies = 13,
        /// <summary>The maintenance fee tenants pay for the upkeep service they get (Formulas.md 45).</summary>
        MaintenanceFee = 14,
        /// <summary>The security fee tenants pay for the guard cover they get (Formulas.md 45).</summary>
        SecurityFee = 15,
        /// <summary>What repair businesses and outside crews charged the tower for repairs (Formulas.md 46).</summary>
        Repairs = 16,
        /// <summary>The parking fee people pay to come in through a garage (Formulas.md 49).</summary>
        ParkingFee = 17,
        /// <summary>The receivership loan (Formulas.md 52): money lent to the tower (positive) and repaid (negative). Not income.</summary>
        Loan = 18,
        /// <summary>What the policies that are switched on cost (Formulas.md 55). Rent control is not here: it shows as lower rent.</summary>
        Policies = 19,
        /// <summary>Fares kept from people who come in through a transit station (Formulas.md 57).</summary>
        TransitFares = 20,
        /// <summary>What the owner's holdings cost to insure and keep (Formulas.md 69).</summary>
        Carrying = 21,
        /// <summary>Money spent on holdings (negative) and got back by selling them (positive) (Formulas.md 69). Capital changing form, not income or cost.</summary>
        Holdings = 22,
        /// <summary>What small incidents cost the tower: a medical call, a small fire, a theft (Formulas.md 83).</summary>
        Incidents = 23,
        /// <summary>Bank credit (Formulas.md 73): money drawn (positive) and repaid (negative). Capital, not income.</summary>
        Credit = 24,
        /// <summary>What the owner's investments pay (Formulas.md 74): bond coupons, and the dividends of sector funds after duty (Formulas.md 75).</summary>
        Investments = 25,
        /// <summary>Compute from the owner's racks, sold to the tower's businesses and outside (Formulas.md 78).</summary>
        ComputeSales = 26,
        Count = 27,
    }

    public sealed class LedgerDay
    {
        public int Day;
        public long StartBalance;
        public long[] Amounts = new long[(int)LedgerCategory.Count];
    }

    public sealed class EconomyState
    {
        public long Balance;
        /// <summary>Indexed by RoomCategory.</summary>
        public float[] RentSliders = new float[4];
        /// <summary>Levy rate per <see cref="LevyKind"/> (Formulas.md 29). An older save starts every rate at the default.</summary>
        public float[] LevyRates = new float[4];
        /// <summary>Whether each <see cref="FeeKind"/> is charged. All off in a new tower and in a save from before fees (Formulas.md 45).</summary>
        public bool[] FeesOn = new bool[FeeKinds.Count];
        /// <summary>Sector focus (Formulas.md 56). None in a new tower and in an older save.</summary>
        public FocusState Focus = new FocusState();
        /// <summary>Whether each <see cref="PolicyKind"/> is on (Formulas.md 55). All off in a new tower and in an older save.</summary>
        public bool[] PoliciesOn = new bool[PolicyKinds.Count];
        /// <summary>What each policy cost at the last daily run: paid on the Policies ledger line, or for rent control the rent not taken.</summary>
        public long[] PolicyCost = new long[PolicyKinds.Count];
        public List<LedgerDay> LedgerDays = new List<LedgerDay>();
        /// <summary>Where in its long and short wave the outside economy started, 0 to 1, fixed by the world seed (Formulas.md 31). An older save reads 0 for both.</summary>
        public float CyclePhaseLong;
        public float CyclePhaseShort;
        /// <summary>Running totals of goods and waste, in units, since the tower began (Formulas.md 37). They let the books be checked: nothing appears or vanishes.</summary>
        public GoodsLedger Goods = new GoodsLedger();
        /// <summary>Power and water (Formulas.md 39).</summary>
        public UtilityState Utilities = new UtilityState();
        /// <summary>Solvency (Formulas.md 52). An older save reads as solvent with no loan.</summary>
        public SolvencyState Solvency = new SolvencyState();
        /// <summary>What the owner has drawn on the bank's credit line (Formulas.md 73).</summary>
        public FinanceState Finance = new FinanceState();
        /// <summary>How hard the outside cycle swings in this game (Formulas.md 31, 66): 1 as tuned, chosen at the start of a sandbox. A save from before the choice reads 0, which means 1.</summary>
        public float CycleScale;
        /// <summary>Derived, for the player to read: today's outside economy, its forecast and how much the tower leans on it. Refreshed daily.</summary>
        [NonSerialized] public OutsideEconomy Outside = new OutsideEconomy();
    }

    /// <summary>The sector the tower leads with (Formulas.md 56) and how long it has stayed with it.</summary>
    public sealed class FocusState
    {
        public SectorKind Sector;
        /// <summary>Days the focus has been kept while a business of that sector was at work. Back to zero on any change.</summary>
        public int Days;
    }

    public enum SolvencyStatus
    {
        Solvent = 0,
        /// <summary>The balance is below zero. Nothing is restricted; debt costs interest.</summary>
        Warning = 1,
        /// <summary>A forced loan covers the debt, building is limited to a daily allowance, and what the tower earns above a small cushion repays the loan.</summary>
        Receivership = 2,
        /// <summary>A receivership term ran out in a game where that ends it (a scenario). Nothing more can be built.</summary>
        Failed = 3,
    }

    /// <summary>Solvency (Formulas.md 52), settled once a day after the ledger.</summary>
    public sealed class SolvencyState
    {
        public SolvencyStatus Status;
        /// <summary>Days counted toward receivership while the debt is past the limit; it falls by one on a day inside the limit.</summary>
        public int DaysOverLimit;
        /// <summary>What is still owed on the receivership loan.</summary>
        public long Loan;
        /// <summary>Days into the current receivership term, and how many terms ran out without the loan repaid.</summary>
        public int TermDay;
        public int FailedTerms;
        /// <summary>What was spent on building today, against the receivership allowance.</summary>
        public long SpentToday;
        /// <summary>
        /// What a failed term does. False (a sandbox, the default): the term starts again and the loan costs more. True (set by a
        /// scenario): the tower is closed. The owner ruled on 25 December 2026 that a game is lost only in scenarios.
        /// </summary>
        public bool FailureEnds;
        /// <summary>Set each day for the player to read: how far below zero the balance may go before the grace days start counting.</summary>
        public long DebtLimit;
    }

    /// <summary>Bought + Made = Used + Spoiled + on shelves + with porters. WasteMade = WasteHauled + waste in rooms + waste with porters.</summary>
    public sealed class GoodsLedger
    {
        /// <summary>Brought in from outside: through docks and lobbies, and by tenants moving in with full shelves. Goods taken back out are subtracted.</summary>
        public double Bought;
        public double Made;
        public double Used;
        /// <summary>Spoiled, written off because they did not fit, or lost when a room was removed.</summary>
        public double Spoiled;
        public double WasteMade;
        public double WasteHauled;
        /// <summary>Made in the tower and sent out through a dock or the lobby (Formulas.md 43).</summary>
        public double Exported;
    }

    public enum UtilityKind
    {
        Power = 0,
        Water = 1,
    }

    /// <summary>Tower-wide power and water (Formulas.md 39). Indexed by <see cref="UtilityKind"/>.</summary>
    public sealed class UtilityState
    {
        public const int Count = 2;
        /// <summary>What is stored, in unit-hours. It fills while supply is above demand and drains in a shortfall.</summary>
        public float[] Buffer = new float[Count];
        /// <summary>Share of demand being met, 0 to 1: 1 while anything is stored.</summary>
        public float[] Ratio = { 1f, 1f };
        /// <summary>A connection sized to a tower that stood before utilities existed (an older save, a sample tower). Never grows.</summary>
        public float[] Grant = new float[Count];
        /// <summary>As of the last hourly run, for the player to read.</summary>
        [NonSerialized] public float[] Supply = new float[Count];
        [NonSerialized] public float[] Demand = new float[Count];
        [NonSerialized] public float[] FromPlants = new float[Count];

        /// <summary>Floor bands (Formulas.md 40): how well each floor is reached, 0 to 1, by the mains and plant rooms. Index is the floor less FirstFloor. Empty until the first hourly run: every floor reads as reached.</summary>
        public float[] CoverPower = new float[0];
        public float[] CoverWater = new float[0];
        public int FirstFloor;
        /// <summary>Floors that stood before floor bands existed (an older save, a sample tower) stay fully reached.</summary>
        public bool HasLegacyFloors;
        public int LegacyBottomFloor;
        public int LegacyTopFloor;

        public float Cover(int kind, int floor)
        {
            float[] cover = kind == 0 ? CoverPower : CoverWater;
            int i = floor - FirstFloor;
            return i >= 0 && i < cover.Length ? cover[i] : 1f;
        }

        /// <summary>Share of what a room on this floor draws of one utility that it gets: the tower's share met, less for a floor outside every band.</summary>
        public float Met(int kind, int floor, BalanceDef balance)
        {
            return Ratio[kind] * SimMath.Lerp(balance.OutOfBandShare, 1f, Cover(kind, floor));
        }

        /// <summary>The lower of the utilities a room draws.</summary>
        public float RatioFor(RoomDef def, int floor, BalanceDef balance)
        {
            float r = 1f;
            if (def.PowerDemand > 0f) r = Math.Min(r, Met(0, floor, balance));
            if (def.WaterDemand > 0f) r = Math.Min(r, Met(1, floor, balance));
            return r;
        }
    }

    public enum CyclePhase
    {
        /// <summary>Above the long-run level and still rising.</summary>
        Expansion = 0,
        /// <summary>Above the long-run level and falling.</summary>
        Peak = 1,
        /// <summary>Below the long-run level and still falling.</summary>
        Contraction = 2,
        /// <summary>Below the long-run level and rising.</summary>
        Trough = 3,
    }

    /// <summary>The outside economy as the player sees it (Formulas.md 31). All derived from the saved phases and the day.</summary>
    public sealed class OutsideEconomy
    {
        public bool Valid;
        /// <summary>The day these figures are for.</summary>
        public int Day;
        /// <summary>-1 deep slump to 1 high boom; 0 is the long-run level.</summary>
        public float Cycle;
        public CyclePhase Phase;
        /// <summary>The forecast for tomorrow onward and how far off each may be, one entry per day ahead.</summary>
        public float[] Forecast = new float[0];
        public float[] ForecastBand = new float[0];
        /// <summary>Days until the forecast crosses the long-run level, 0 if it does not within the forecast, and whether it crosses downward (Formulas.md 42).</summary>
        public int TurnInDays;
        public bool TurnIsDown;
        /// <summary>Exposure, each 0 to 1: tower jobs done by outside workers, working residents employed outside, and input money spent outside.</summary>
        public float JobsFilledFromOutside;
        public float ResidentsWorkingOutside;
        public float InputsBoughtOutside;
        /// <summary>The share of revenue that moves with the cycle: the revenue-weighted mean CycleSensitivity of the tower's businesses.</summary>
        public float RevenueSensitivity;
    }

    public sealed class DemandState
    {
        public float Residential;
        public float Commercial;
        public float Workplace;
        /// <summary>Derived, for the player to read: what made each demand what it is, by category index 0 residential, 1 commercial, 2 workplace. Refreshed daily.</summary>
        [NonSerialized] public DemandTerms[] Terms = new DemandTerms[3];
        /// <summary>Derived, for the player to read: who fills the jobs and who works outside (Formulas.md 28). Refreshed daily with <see cref="Terms"/>.</summary>
        [NonSerialized] public LabourMarket Labour;
        /// <summary>The labour market by worker type (Formulas.md 50), indexed by <see cref="WorkerType"/>. Derived each day, not saved; null until the first daily run.</summary>
        [NonSerialized] public SkillMarket[] Skills;
        /// <summary>Derived, for the player to read: by <see cref="ShopKind"/>, what people want to spend, what the tower's shops can take, and what leaves the tower (Formulas.md 32). Refreshed daily.</summary>
        [NonSerialized] public ShopKindDay[] Shops = new ShopKindDay[ShopKinds.Count];
    }

    public struct ShopKindDay
    {
        /// <summary>Money a day people in the tower want to spend on this kind.</summary>
        public float Wanted;
        /// <summary>Money a day the tower's open shops of this kind can take.</summary>
        public float Capacity;
        /// <summary>Wanted spending the tower cannot take, which is spent outside.</summary>
        public float Leakage;
        public int Shops;
        /// <summary>Signed -1 to 1: positive when people want more than the shops can take.</summary>
        public float Balance;
    }

    /// <summary>
    /// The day's labour market (Formulas.md 28). Residents fill the tower's jobs first, outside workers fill what is left up to
    /// what the entrances can carry and the outside can supply, and residents with no tower job take outside jobs up to the same limits.
    /// All are people, not shares.
    /// </summary>
    public struct LabourMarket
    {
        /// <summary>Jobs in occupied workplace, commercial and civic rooms.</summary>
        public float Jobs;
        /// <summary>Working people living in the tower: occupants times their cohort's workers per occupant.</summary>
        public float ResidentWorkers;
        public float FilledByResidents;
        public float FilledByOutside;
        public float Vacant;
        public float WorkOutside;
        public float Unemployed;
        /// <summary>People outside who would take a job here, summed over entrances.</summary>
        public float OutsideSupply;
        /// <summary>Outside jobs open to residents, summed over entrances.</summary>
        public float OutsideJobs;
        /// <summary>People the entrances can carry in a day in one direction at the commute peak.</summary>
        public float CommuteCapacity;
        /// <summary>Outside workers who could still come and take a job here: the part of the inbound limit not yet used.</summary>
        public float SpareInbound;
        /// <summary>Signed -1 to 1, workers available against vacant jobs. Feeds workplace demand.</summary>
        public float WorkerBalance;
        /// <summary>Signed -1 to 1, open jobs for residents against residents without one. Feeds residential demand.</summary>
        public float JobsBalance;
    }

    /// <summary>One day of a tenant business (Formulas.md 29): what it earned and paid, and who was there to do the work.</summary>
    /// <summary>One worker type's side of the labour market for a day (Formulas.md 50). People, not shares, except Output.</summary>
    public struct SkillMarket
    {
        /// <summary>Hired jobs in occupied rooms that need this type.</summary>
        public float Jobs;
        /// <summary>Working residents with this skill.</summary>
        public float Residents;
        /// <summary>People with this skill who can come in from outside today.</summary>
        public float Outside;
        /// <summary>Jobs done by someone with the skill.</summary>
        public float Matched;
        /// <summary>What a job of this type earns against a job done by the right person: 1 with enough skilled people, down to UnskilledOutput with none.</summary>
        public float Output;
    }

    public struct BusinessDay
    {
        /// <summary>False until the daily run has worked the room out, and after a load.</summary>
        public bool Valid;
        public float Staffed;
        public long Revenue;
        /// <summary>The part of Revenue that was repair fees paid by the tower (Formulas.md 46).</summary>
        public long Repairs;
        /// <summary>Its share of the day's work on a piece the owner commissioned (Formulas.md 77); part of Revenue.</summary>
        public long Commission;
        public long Wages;
        public long Supplies;
        public long Rent;
        /// <summary>What the tower takes under the room's levy rate, paid out of the revenue.</summary>
        public long Levy;
        public long Profit;
        /// <summary>Profit over revenue; -1 when nothing was earned.</summary>
        public float Margin;
        /// <summary>What the margin would be with every job slot hired and filled as today's labour market fills them. Hiring and workplace demand read this, so a business that has shrunk is not trapped by a rent it can no longer carry (Formulas.md 29).</summary>
        public float FullMargin;
        /// <summary>Sector input (Formulas.md 30): the share of the business's input that came from a supplier inside the tower, what the input cost, and the supplier's room id (-1 for none).</summary>
        public float InsideShare;
        public long InputCost;
        public int Supplier;
        /// <summary>Revenue multiplier gained from linked staff nearby, 0 to ClusterBonus.</summary>
        public float Cluster;
        /// <summary>Linked staff within reach that earned the cluster bonus.</summary>
        public float LinkedStaff;
        /// <summary>Revenue multiplier from how many of its jobs were done by people with the skill they need (Formulas.md 50), UnskilledOutput to 1.</summary>
        public float SkillOutput;
        /// <summary>Revenue gained from the tower's sector focus (Formulas.md 56), up to FocusBonusMax; below zero for a sector outside the focus.</summary>
        public float Focus;
        /// <summary>Research gained from a university within reach (Formulas.md 63), up to its ResearchGain.</summary>
        public float Study;
        /// <summary>Revenue gained from staff who live nearby (Formulas.md 59), up to LocalStaffBonus, and how many of them there are.</summary>
        public float Local;
        public float LocalStaff;
        /// <summary>Research points the room earned today (Formulas.md 53).</summary>
        public float Research;
        /// <summary>Staff meals (Formulas.md 51): the share of the business's staff fed by a shared kitchen in the tower, what that saved it, and the kitchen's room id (-1: none).</summary>
        public float Catered;
        public long CateringSaved;
        public int Kitchen;
        /// <summary>Data links (Formulas.md 89): the share of the business's links carried by a relay in the tower, what that saved it, and the relay's room id (-1: none).</summary>
        public float Linked;
        public long DataSaved;
        public int Relay;
        /// <summary>How far a bank branch in reach covers this business with working capital, 0 to 1 (Formulas.md 73).</summary>
        public float BankCover;
    }

    /// <summary>The small incidents of Formulas.md 83.</summary>
    public enum IncidentKind
    {
        Medical = 0,
        Fire = 1,
        Theft = 2,
    }

    /// <summary>One day of repair work on a broken room (Formulas.md 46), worked out by the daily run.</summary>
    public struct RepairDay
    {
        public float FromBay, FromTech, FromOutside;
        /// <summary>How well the best working maintenance bay reaches the room, 0 to 1, and that bay's room id (-1 for none).</summary>
        public float BayReach;
        public int Bay;
        public long Fee;
        /// <summary>For a repair business: what the tower paid it today for repairs (Formulas.md 46). Part of its revenue.</summary>
        public long Earned;
        /// <summary>The repair business doing the work, by room id; -1 for none.</summary>
        public int Technician;
        /// <summary>True when an outside crew has been called.</summary>
        public bool Called;
    }

    /// <summary>The parts of one category's raw demand (Formulas.md 8); Raw is their sum before the tanh.</summary>
    public struct DemandTerms
    {
        /// <summary>Jobs against labour for homes and workplaces, spending against shop capacity for shops, signed so positive pulls tenants in.</summary>
        public float Balance;
        public float Satisfaction;
        public float RentPressure;
        public float OutsidePull;
        /// <summary>Workplace demand only: how well the tower's offices are doing against the neutral margin (Formulas.md 29).</summary>
        public float Profit;
        /// <summary>Commercial demand only: the pressure of the levy on sales (Formulas.md 8, 29). Zero or negative.</summary>
        public float Levy;
        public float Raw;
    }
}
