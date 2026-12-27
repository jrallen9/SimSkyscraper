using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    public enum CommandKind
    {
        PlaceRoom = 0,
        // 1 was PlaceCorridor (retired with the deep-floor model, 16 December 2026).
        PlaceTransport = 2,
        Demolish = 3,
        SetRentSlider = 4,
        PlaceFloor = 5,
        ExtendTransport = 6,
        AddTransportCars = 7,
        SetCarSchedule = 8,
        SetCarPlan = 9,
        CopyCarSchedule = 10,
        SetCarDispatch = 11,
        SetServedFloor = 12,
        Unlock = 13,
        DebugAddCash = 14,
        SetLevyRate = 15,
        SetFee = 16,
        Research = 17,
        SetPolicy = 18,
        SetFocus = 19,
        PlayOn = 20,
        // 20 to 29 are left for other work in milestone 5; the estate and finance commands are 30 to 49.
        BuyLot = 30,
        SellHolding = 31,
        /// <summary>Buys or sells units of a precious resource (Formulas.md 71). BlueprintId is the resource, Amount the units.</summary>
        BuyPrecious = 32,
        SellPrecious = 33,
        /// <summary>Draws on, or repays, the bank's credit line (Formulas.md 73). Amount is the money.</summary>
        Borrow = 34,
        Repay = 35,
        /// <summary>Buys or sells Seawall bonds at par (Formulas.md 74). Amount is the face value.</summary>
        BuyBonds = 36,
        SellBonds = 37,
        /// <summary>Sets the share of a sector's fund the owner wants to hold (Formulas.md 75). Sector and Value.</summary>
        SetFundTarget = 38,
        /// <summary>Orders a piece from the tower's own businesses (Formulas.md 77).</summary>
        Commission = 39,
        CancelCommission = 40,
        /// <summary>Racks of compute for the data halls, bought new and sold used (Formulas.md 78).</summary>
        BuyRacks = 41,
        SellRacks = 42,
        /// <summary>Spends research points on a training run that makes the racks more efficient (Formulas.md 79).</summary>
        TrainingRun = 43,
    }

    /// <summary>
    /// The only way presentation changes the simulation (ADR007). Plain data, one flat class so
    /// pending commands serialize without type tags. Build with the static factories.
    /// </summary>
    public sealed class Command
    {
        public int Id;
        public CommandKind Kind;
        public string BlueprintId;
        public int Column;
        public int Row;
        public int Floor;
        public int Width;
        public int Depth;
        public int Rotation;
        public int TopFloor;
        public int Cars;
        public RoomCategory Category;
        /// <summary>Which levy, for SetLevyRate.</summary>
        public LevyKind Levy;
        /// <summary>Which fee, for SetFee. Scheduled says whether it is on.</summary>
        public FeeKind Fee;
        public PolicyKind Policy;
        public SectorKind Sector;
        public float Value;
        /// <summary>Money, for the debug cash command. Negative takes cash away.</summary>
        public long Amount;
        /// <summary>Room or transport the command acts on, for commands that change something already built.</summary>
        public int TargetId;
        /// <summary>Which car of the target elevator, counted from 0.</summary>
        public int CarIndex;
        public bool Scheduled;
        public bool HasWaitingFloor;
        /// <summary>Plan commands: the rest-day plan rather than the work-day plan.</summary>
        public bool RestDay;
        public int FromHour;
        public int ToHour;
        public TrafficMode Mode;
        public DispatchType Dispatch;
        public int SourceCarIndex;

        /// <summary>width is for rooms that can be stretched (a lobby); 0 builds the blueprint's own width.</summary>
        public static Command PlaceRoom(string blueprintId, int column, int row, int floor, int rotation = 0, int width = 0)
        {
            return new Command { Kind = CommandKind.PlaceRoom, BlueprintId = blueprintId, Column = column, Row = row, Floor = floor, Rotation = rotation, Width = width };
        }

        /// <summary>Lays bare floor plate over a rectangle on one floor. Cells that already have plate are skipped.</summary>
        public static Command PlaceFloor(int column, int row, int floor, int width, int depth)
        {
            return new Command { Kind = CommandKind.PlaceFloor, Column = column, Row = row, Floor = floor, Width = width, Depth = depth };
        }

        public static Command PlaceTransport(string blueprintId, int column, int row, int bottomFloor, int topFloor, int cars = 1)
        {
            return new Command { Kind = CommandKind.PlaceTransport, BlueprintId = blueprintId, Column = column, Row = row, Floor = bottomFloor, TopFloor = topFloor, Cars = cars };
        }

        /// <summary>
        /// Extends a transport that is already built to the given floor: upward if it is above the
        /// top, downward if it is below the bottom. Floor plate is laid under the shaft where it is missing.
        /// </summary>
        public static Command ExtendTransport(int transportId, int toFloor)
        {
            return new Command { Kind = CommandKind.ExtendTransport, TargetId = transportId, TopFloor = toFloor };
        }

        /// <summary>Adds cars to an elevator that is already built.</summary>
        public static Command AddTransportCars(int transportId, int cars = 1)
        {
            return new Command { Kind = CommandKind.AddTransportCars, TargetId = transportId, Cars = cars };
        }

        /// <summary>Puts one car of an elevator back on Automatic. It forgets its waiting floor.</summary>
        public static Command SetCarAutomatic(int transportId, int carIndex)
        {
            return new Command { Kind = CommandKind.SetCarSchedule, TargetId = transportId, CarIndex = carIndex };
        }

        /// <summary>
        /// Takes one car of an elevator off Automatic. With a waiting floor, the car goes there and
        /// parks whenever it has no call; without one it stays where it last stopped.
        /// </summary>
        public static Command SetCarSchedule(int transportId, int carIndex, int? waitingFloor)
        {
            return new Command { Kind = CommandKind.SetCarSchedule, TargetId = transportId, CarIndex = carIndex, Scheduled = true, HasWaitingFloor = waitingFloor.HasValue, Floor = waitingFloor ?? 0 };
        }

        /// <summary>
        /// Sets the traffic mode of one car for the hours fromHour to toHour inclusive, on work days
        /// or on rest days. The car is taken off Automatic if it was on it.
        /// </summary>
        public static Command SetCarPlan(int transportId, int carIndex, bool restDay, int fromHour, int toHour, TrafficMode mode)
        {
            return new Command { Kind = CommandKind.SetCarPlan, TargetId = transportId, CarIndex = carIndex, RestDay = restDay, FromHour = fromHour, ToHour = toHour, Mode = mode };
        }

        /// <summary>Sets how one car answers calls for the hours fromHour to toHour inclusive. The car is taken off Automatic if it was on it.</summary>
        public static Command SetCarDispatch(int transportId, int carIndex, bool restDay, int fromHour, int toHour, DispatchType dispatch)
        {
            return new Command { Kind = CommandKind.SetCarDispatch, TargetId = transportId, CarIndex = carIndex, RestDay = restDay, FromHour = fromHour, ToHour = toHour, Dispatch = dispatch };
        }

        /// <summary>Makes an elevator stop at a floor it passes (served true) or pass it without a door (served false). The ends and the entry floor always stop.</summary>
        public static Command SetServedFloor(int transportId, int floor, bool served)
        {
            return new Command { Kind = CommandKind.SetServedFloor, TargetId = transportId, Floor = floor, Scheduled = served };
        }

        /// <summary>Largest amount one debug cash command may move, either way.</summary>
        public const long DebugCashLimit = 1000000000000L;

        /// <summary>Debug console only: adds cash (or takes it away, if negative) through the ledger's Debug line.</summary>
        public static Command DebugAddCash(long amount)
        {
            return new Command { Kind = CommandKind.DebugAddCash, Amount = amount };
        }

        /// <summary>Buys a tech node with research points (Formulas.md 53).</summary>
        public static Command Research(string techId)
        {
            return new Command { Kind = CommandKind.Research, BlueprintId = techId };
        }

        /// <summary>Grants an unlock (<see cref="Unlocks"/>). The research milestones will issue it; until then a debug menu does.</summary>
        public static Command Unlock(string unlockId)
        {
            return new Command { Kind = CommandKind.Unlock, BlueprintId = unlockId };
        }

        /// <summary>Copies one car's whole schedule (waiting floor and both plans) to another car of the same elevator.</summary>
        public static Command CopyCarSchedule(int transportId, int fromCarIndex, int toCarIndex)
        {
            return new Command { Kind = CommandKind.CopyCarSchedule, TargetId = transportId, SourceCarIndex = fromCarIndex, CarIndex = toCarIndex };
        }

        /// <summary>
        /// A rectangle wider than one cell removes every room and transport that has a cell in it.
        /// A single cell removes what is in front there: the stairs or elevator if there is one,
        /// otherwise the room. Floor plate stays; a rectangle that holds nothing but bare plate removes the plate.
        /// </summary>
        public static Command Demolish(int column, int row, int floor, int width = 1, int depth = 1)
        {
            return new Command { Kind = CommandKind.Demolish, Column = column, Row = row, Floor = floor, Width = width, Depth = depth };
        }

        /// <summary>Buys one of today's lots from the dealer (Formulas.md 69).</summary>
        public static Command BuyLot(string holdingId)
        {
            return new Command { Kind = CommandKind.BuyLot, BlueprintId = holdingId };
        }

        /// <summary>Buys units of a precious resource at today's price plus the spread; they need room in a vault (Formulas.md 71).</summary>
        public static Command BuyPrecious(string holdingId, int units)
        {
            return new Command { Kind = CommandKind.BuyPrecious, BlueprintId = holdingId, Amount = units };
        }

        /// <summary>Sells units of a precious resource the owner holds (Formulas.md 71).</summary>
        public static Command SellPrecious(string holdingId, int units)
        {
            return new Command { Kind = CommandKind.SellPrecious, BlueprintId = holdingId, Amount = units };
        }

        /// <summary>Draws money on the credit line the tower's bank branches open (Formulas.md 73).</summary>
        public static Command Borrow(long amount) { return new Command { Kind = CommandKind.Borrow, Amount = amount }; }

        /// <summary>Repays credit drawn (Formulas.md 73).</summary>
        public static Command Repay(long amount) { return new Command { Kind = CommandKind.Repay, Amount = amount }; }

        /// <summary>Buys Seawall bonds at par through a staffed brokerage (Formulas.md 74).</summary>
        public static Command BuyBonds(long amount) { return new Command { Kind = CommandKind.BuyBonds, Amount = amount }; }

        /// <summary>Sells Seawall bonds at par (Formulas.md 74).</summary>
        public static Command SellBonds(long amount) { return new Command { Kind = CommandKind.SellBonds, Amount = amount }; }

        /// <summary>Sets the share of a sector's jobs the owner wants to back, 0 to 1 (Formulas.md 75). The stake moves toward it day by day.</summary>
        public static Command Commission(string holdingId) { return new Command { Kind = CommandKind.Commission, BlueprintId = holdingId }; }
        public static Command CancelCommission(string holdingId) { return new Command { Kind = CommandKind.CancelCommission, BlueprintId = holdingId }; }
        public static Command BuyRacks(int racks) { return new Command { Kind = CommandKind.BuyRacks, Amount = racks }; }
        public static Command SellRacks(int racks) { return new Command { Kind = CommandKind.SellRacks, Amount = racks }; }
        public static Command TrainingRun() { return new Command { Kind = CommandKind.TrainingRun }; }
        public static Command SetFundTarget(SectorKind sector, float share) { return new Command { Kind = CommandKind.SetFundTarget, Sector = sector, Value = share }; }

        /// <summary>Sells a piece the owner holds, at today's price less the dealer's spread (Formulas.md 69).</summary>
        public static Command SellHolding(string holdingId)
        {
            return new Command { Kind = CommandKind.SellHolding, BlueprintId = holdingId };
        }

        public static Command SetLevyRate(LevyKind kind, float rate)
        {
            return new Command { Kind = CommandKind.SetLevyRate, Levy = kind, Value = rate };
        }

        /// <summary>Chooses the sector the tower leads with, or None (Formulas.md 56). Any change starts the bonus again from nothing.</summary>
        /// <summary>Keeps the tower of a lost scenario and plays on as a sandbox (Formulas.md 81).</summary>
        public static Command PlayOn()
        {
            return new Command { Kind = CommandKind.PlayOn };
        }

        public static Command SetFocus(SectorKind sector)
        {
            return new Command { Kind = CommandKind.SetFocus, Sector = sector };
        }

        /// <summary>Switches a policy on or off (Formulas.md 55).</summary>
        public static Command SetPolicy(PolicyKind policy, bool on)
        {
            return new Command { Kind = CommandKind.SetPolicy, Policy = policy, Scheduled = on };
        }

        public static Command SetFee(FeeKind fee, bool on)
        {
            return new Command { Kind = CommandKind.SetFee, Fee = fee, Scheduled = on };
        }

        public static Command SetRentSlider(RoomCategory category, float value)
        {
            return new Command { Kind = CommandKind.SetRentSlider, Category = category, Value = value };
        }
    }
}
