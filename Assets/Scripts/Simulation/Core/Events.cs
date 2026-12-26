using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    /// <summary>A box of cells on one floor.</summary>
    public struct CellRect
    {
        public int Column;
        public int Row;
        public int Floor;
        public int Width;
        public int Depth;

        public CellRect(int column, int row, int floor, int width, int depth)
        {
            Column = column; Row = row; Floor = floor; Width = width; Depth = depth;
        }

        public bool Contains(int column, int row, int floor)
        {
            return floor == Floor && column >= Column && column < Column + Width && row >= Row && row < Row + Depth;
        }
    }

    /// <summary>Why a command was refused. Each value maps to player-readable text in presentation.</summary>
    public enum RejectReason
    {
        None = 0,
        UnknownBlueprint,
        OutOfBounds,
        CellsOccupied,
        Unsupported,
        WrongFloor,
        InsufficientFunds,
        NothingToDemolish,
        WouldRemoveSupport,
        CellsInUse,
        InvalidSpan,
        InvalidCarCount,
        InvalidRotation,
        /// <summary>Rooms, corridors and shafts need floor plate under every cell.</summary>
        NoFloor,
        /// <summary>The command names a room or transport that does not exist or is being removed.</summary>
        UnknownTarget,
        InvalidValue,
        /// <summary>Stairs or an elevator would stand in front of a room's door.</summary>
        BlocksDoor,
        /// <summary>Floor plate above a block of floors that has no sky lobby on its top floor.</summary>
        NeedsSkyLobby,
        /// <summary>The building or setting is held for a research milestone that has not been reached.</summary>
        Locked,
        /// <summary>The tower is in receivership and this would go over the day's spending allowance (Formulas.md 52).</summary>
        Receivership,
        /// <summary>The tower failed its receivership in a game where that ends it (Formulas.md 52).</summary>
        TowerClosed,
        /// <summary>Not enough research points for this tech node (Formulas.md 53).</summary>
        NotEnoughResearch,
        /// <summary>The tower has not yet reached what this tech node asks of it (Formulas.md 54).</summary>
        ConditionNotMet,
        /// <summary>The piece is not among today's lots (Formulas.md 69).</summary>
        NotOffered,
        /// <summary>Precious resources need room in a vault (Formulas.md 71).</summary>
        VaultFull,
        /// <summary>More credit than the staffed bank branches allow (Formulas.md 73).</summary>
        CreditLimit,
        /// <summary>More bonds than the staffed brokerages can place (Formulas.md 74).</summary>
        BondLimit,
        /// <summary>Racks need a place in a data hall (Formulas.md 78).</summary>
        NoRackSpace,
        /// <summary>The room must stand at an end of its floor, with no floor beyond it on one side (Formulas.md 80).</summary>
        NeedsOutsideEdge,
        /// <summary>The floor would wall in a room that must stay at the end of its floor (Formulas.md 80).</summary>
        ClosesOutsideEdge,
        /// <summary>The tower already holds as many of this room as it may (Formulas.md 80).</summary>
        TooMany,
        /// <summary>There is no lost scenario to play on from (Formulas.md 81).</summary>
        NothingToPlayOn,
    }

    public enum TripFailReason
    {
        None = 0,
        NoRoute,
        QueueTimeout,
        DestinationFull,
        DestinationClosed,
    }

    public enum OccupancyState
    {
        Vacant = 0,
        Occupied = 1,
        MovingOut = 2,
    }

    /// <summary>Satisfaction factors (Formulas.md 7.1). Also used as the reason code for a move-out.</summary>
    public enum FactorId
    {
        None = 0,
        Trip,
        Rent,
        Staff,
        Customer,
        Evicted,
        Quiet,
        /// <summary>How many kinds of shop the tower has for its people (Formulas.md 32).</summary>
        Variety,
        /// <summary>Power and water reaching the room (Formulas.md 39).</summary>
        Utility,
        /// <summary>The service fees the tenant pays (Formulas.md 45).</summary>
        Fee,
        /// <summary>The room is out of order (Formulas.md 46).</summary>
        Fault,
        /// <summary>The business lost money for too long and gave up the room (Formulas.md 82). Not a part of satisfaction.</summary>
        Losses,
        /// <summary>A badly answered incident the tenant still remembers (Formulas.md 83).</summary>
        Incident,
    }

    public struct CommandAccepted { public int CommandId; }
    public struct CommandRejected { public int CommandId; public RejectReason Reason; }

    public struct RoomPlaced { public int RoomId; public string BlueprintId; public CellRect Rect; public int Rotation; }
    public struct RoomRemoved { public int RoomId; public string BlueprintId; public CellRect Rect; }
    /// <summary>Floor plate was laid in, or bare plate removed from, cells of the rectangle.</summary>
    public struct FloorChanged { public CellRect Rect; public bool Added; }
    public struct TransportPlaced { public int TransportId; public string BlueprintId; public int Column; public int Row; public int BottomFloor; public int TopFloor; }
    public struct TransportRemoved { public int TransportId; public string BlueprintId; public int Column; public int Row; public int BottomFloor; public int TopFloor; }
    /// <summary>A built transport was extended or got more cars. The fields are its new extent.</summary>
    /// <summary>A car was put on a schedule of its own, given another waiting floor, or put back on Automatic.</summary>
    public struct TransportScheduleChanged { public int TransportId; public int CarIndex; public bool Scheduled; public bool HasWaitingFloor; public int WaitingFloor; }
    /// <summary>An elevator started or stopped serving a floor it passes.</summary>
    public struct TransportServedFloorsChanged { public int TransportId; public int Floor; public bool Served; }
    public struct TransportChanged { public int TransportId; public int BottomFloor; public int TopFloor; public int CarCount; }
    /// <summary>The transport stopped taking passengers and will be removed once it is empty.</summary>
    public struct TransportClosing { public int TransportId; }

    public struct TopologyChanged { public int Floor; }
    public struct RoomReachabilityChanged { public int RoomId; public bool Reachable; }

    public struct HourChanged { public long Tick; public int Day; public int Hour; }
    public struct DayChanged { public int Day; public DayType DayType; }

    public struct RoomOccupancyChanged { public int RoomId; public OccupancyState Old; public OccupancyState New; public FactorId Reason; }
    /// <summary>A room's tenants moved up or down a tier (Formulas.md 7.5).</summary>
    public struct RoomTierChanged { public int RoomId; public int OldTier; public int NewTier; }
    public struct RoomWarningRaised { public int RoomId; public FactorId TopFactor; }
    public struct RoomWarningCleared { public int RoomId; }

    public struct TripFailed { public int OriginRoomId; public int DestinationRoomId; public int Count; public TripFailReason Reason; }
    public struct QueueOverflow { public int TransportId; public int Floor; public int QueueLength; }

    /// <summary>A room broke down, or was repaired (Formulas.md 46).</summary>
    /// <summary>A small incident happened in a room (Formulas.md 83). Cover is how well it was answered, 0 to 1; Responder is the room that answered, -1 for the city's services.</summary>
    public struct IncidentHappened { public int RoomId; public IncidentKind Kind; public float Cover; public int Responder; public long Cost; }
    public struct RoomFaultChanged { public int RoomId; public bool Broken; public float Work; }
    /// <summary>An elevator car broke down, or was repaired (Formulas.md 48).</summary>
    public struct CarFaultChanged { public int TransportId; public int CarIndex; public bool Broken; public float Work; }
    /// <summary>The tower's solvency changed (Formulas.md 52): a warning, receivership, a failed term, or back to solvent.</summary>
    public struct SolvencyChanged { public SolvencyStatus From; public SolvencyStatus To; public long Loan; public int FailedTerms; }
    /// <summary>A tech node was researched (Formulas.md 53).</summary>
    public struct TechResearched { public string TechId; public int Cost; }
    /// <summary>The scenario was won or lost (Formulas.md 66).</summary>
    public struct ScenarioEnded { public string ScenarioId; public ScenarioStatus Status; public ScenarioLoss Loss; public int DaysPlayed; }
    /// <summary>The owner bought a piece, or sold one (Formulas.md 69). Paid is what it cost when bought.</summary>
    /// <summary>A commissioned piece is finished and joins the holdings (Formulas.md 77).</summary>
    public struct CommissionDelivered { public string HoldingId; public long Paid; }
    public struct HoldingBought { public string HoldingId; public long Price; public int Units; }
    public struct HoldingSold { public string HoldingId; public long Price; public long Paid; public int Units; }
    /// <summary>The owner drew on the bank's credit line (positive) or repaid it (negative) (Formulas.md 73).</summary>
    public struct CreditChanged { public long Amount; public long Credit; }
    public struct DaySettled { public int Day; public long Income; public long Expense; public long Balance; }
    public struct DemandChanged { public float Residential; public float Commercial; public float Workplace; }
    public struct LevyRateChanged { public LevyKind Kind; public float Value; }
    public struct RentSliderChanged { public RoomCategory Category; public float Value; }
}
