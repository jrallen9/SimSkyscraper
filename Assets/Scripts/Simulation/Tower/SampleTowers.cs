using System;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Population;

namespace Game.Simulation.Tower
{
    public enum SampleTower
    {
        Small = 0,
        Large = 1,
        /// <summary>The performance benchmark (OpenDecisions OD-08): 61 floors across the whole plot, about 1,600 rooms.</summary>
        Benchmark = 2,
    }

    /// <summary>
    /// Ready-made towers to load while trying out a build: built with the same commands a player
    /// uses, so they obey every building rule, then let to tenants. Like a new game they start on the first morning.
    /// They are made from code rather than kept as save files so that a change to the save format
    /// cannot leave them behind.
    /// </summary>
    public static class SampleTowers
    {
        public const string Lobby = "room.lobby";
        public const string Office = "room.office_small";
        public const string Apartment = "room.apartment_small";
        public const string FoodCounter = "room.food_counter";
        public const string Stairs = "transport.stairs";
        public const string Elevator = "transport.elevator_standard";
        public const string SkyLobby = "room.sky_lobby";
        private const int SkyLobbyWidth = 8;

        /// <summary>Top floor of the small tower: six levels, the ground floor included.</summary>
        public const int SmallTopFloor = 5;
        /// <summary>Top floor of the large tower: thirty-five levels, the ground floor included.</summary>
        public const int LargeTopFloor = 34;
        /// <summary>Lowest floor the upper elevator of the large tower serves. Riders change shafts between here and <see cref="LargeLowerTop"/>.</summary>
        public const int LargeUpperBottom = 15;
        public const int LargeLowerTop = 20;

        public static string DisplayName(SampleTower kind)
        {
            return kind == SampleTower.Small ? Loc.T("sample.small_test_tower") : kind == SampleTower.Large ? Loc.T("sample.large_test_tower") : Loc.T("sample.benchmark_tower");
        }

        public static TowerSim Build(SampleTower kind, BlueprintDatabase blueprints, ulong seed)
        {
            var sim = new TowerSim(blueprints, SimSettings.Default(seed));
            // Construction is paid from a float that is taken back afterwards, so the tower starts
            // with the same balance as a new game and nothing on its ledger.
            sim.State.Economy.Balance = long.MaxValue / 4;
            if (kind == SampleTower.Small) BuildSmall(sim); else if (kind == SampleTower.Large) BuildLarge(sim); else BuildBenchmark(sim);
            foreach (RoomState room in sim.State.Rooms)
                if (room.Occupancy == OccupancyState.Vacant && room.Def.BaseRent > 0) OccupancySystem.MoveIn(sim, room);
            sim.State.Economy.Balance = sim.Balance.StartingBalance;
            sim.State.Economy.LedgerDays.Clear();
            // The sample towers come with a power and water connection sized to them (Formulas.md 39).
            Game.Simulation.Economy.UtilitySystem.GrantForExistingTower(sim);
            return sim;
        }

        /// <summary>
        /// Six floors, thirty cells wide. The elevator and the stairwell stand in the lobby at the
        /// left; each upper floor has four offices and four apartments, the ground floor three food
        /// counters, two offices and an apartment.
        /// </summary>
        private static void BuildSmall(TowerSim sim)
        {
            const int width = 30;
            Do(sim, Command.PlaceFloor(0, 0, 0, width, 1));
            Do(sim, Command.PlaceRoom(Lobby, 0, 0, 0, 0, 8));
            Row(sim, FoodCounter, 8, 3, 0);
            Row(sim, Office, 17, 2, 0);
            Row(sim, Apartment, 25, 1, 0);
            for (int f = 1; f <= SmallTopFloor; f++)
            {
                Do(sim, Command.PlaceFloor(0, 0, f, width, 1));
                Row(sim, Office, 2, 4, f);
                Row(sim, Apartment, 18, 4, f);
            }
            Do(sim, Command.PlaceTransport(Elevator, 0, 0, 0, SmallTopFloor, 2));
            Stairwell(sim, 1, 0, SmallTopFloor);
        }

        /// <summary>
        /// Thirty-five floors, forty-one cells wide, with two elevator shafts: one from the ground
        /// to floor 20 and one from floor 15 to the top, so the upper floors change shafts on the
        /// way. Offices fill the lower half, apartments the upper half, and food counters stand at
        /// ground level and on both ends of the stretch where the shafts overlap.
        /// </summary>
        private static void BuildLarge(TowerSim sim)
        {
            const int width = 41;
            Do(sim, Command.PlaceFloor(0, 0, 0, width, 1));
            Do(sim, Command.PlaceRoom(Lobby, 0, 0, 0, 0, 12));
            Row(sim, FoodCounter, 12, 4, 0);
            Row(sim, Office, 24, 4, 0);
            // Where the height gate is on, the top floor of each block gives its last apartments up for the sky lobby that opens the next block.
            int every = sim.Balance.SkyLobbyEveryFloors;
            for (int f = 1; f <= LargeTopFloor; f++)
            {
                Do(sim, Command.PlaceFloor(0, 0, f, width, 1));
                bool skyLobby = every > 0 && f % every == 0 && f < LargeTopFloor;
                if (f == LargeUpperBottom || f == LargeLowerTop)
                {
                    Row(sim, FoodCounter, 4, 4, f);
                    Row(sim, Office, 16, 4, f);
                    if (skyLobby) Do(sim, Command.PlaceRoom(SkyLobby, 32, 0, f, 0, SkyLobbyWidth));
                    else Row(sim, Apartment, 32, 3, f);
                }
                else if (f < LargeUpperBottom)
                {
                    Row(sim, Office, 4, 7, f);
                    if (skyLobby) Do(sim, Command.PlaceRoom(SkyLobby, 32, 0, f, 0, SkyLobbyWidth));
                    else Row(sim, Apartment, 32, 3, f);
                }
                else
                {
                    Row(sim, Office, 4, 2, f);
                    Row(sim, Apartment, 12, skyLobby ? 6 : 9, f);
                    if (skyLobby) Do(sim, Command.PlaceRoom(SkyLobby, 30, 0, f, 0, SkyLobbyWidth));
                }
            }
            Do(sim, Command.PlaceTransport(Elevator, 0, 0, 0, LargeLowerTop, 5));
            Do(sim, Command.PlaceTransport(Elevator, 1, 0, LargeUpperBottom, LargeTopFloor, 5));
            Stairwell(sim, 2, 0, LargeTopFloor);
        }

        /// <summary>Top floor of the benchmark tower: sixty-one levels, the ground floor included.</summary>
        public const int BenchmarkTopFloor = 60;
        /// <summary>The floor where benchmark riders change from the low shafts to the high ones.</summary>
        public const int BenchmarkTransferFloor = 30;

        /// <summary>
        /// The performance benchmark: sixty-one floors across the whole ninety-six cell plot. Three shafts of five
        /// cars serve the ground to floor 30 and three more floor 30 to the top, so the upper half changes shafts.
        /// Each floor has ten offices and sixteen apartments; every tenth floor trades offices for food counters.
        /// It is built for load, not for balance: nobody would lay a tower out this way.
        /// </summary>
        private static void BuildBenchmark(TowerSim sim)
        {
            const int width = 96;
            const int rooms = 8;
            Do(sim, Command.PlaceFloor(0, 0, 0, width, 1));
            Do(sim, Command.PlaceRoom(Lobby, 0, 0, 0, 0, 16));
            Row(sim, FoodCounter, 16, 8, 0);
            Row(sim, Office, 40, 14, 0);
            int every = sim.Balance.SkyLobbyEveryFloors;
            for (int f = 1; f <= BenchmarkTopFloor; f++)
            {
                Do(sim, Command.PlaceFloor(0, 0, f, width, 1));
                bool skyLobby = every > 0 && f % every == 0 && f < BenchmarkTopFloor;
                if (f % 10 == 0)
                {
                    Row(sim, FoodCounter, rooms, 5, f);
                    Row(sim, Office, rooms + 16, 6, f);
                }
                else Row(sim, Office, rooms, 10, f);
                Row(sim, Apartment, rooms + 40, skyLobby ? 13 : 16, f);
                if (skyLobby) Do(sim, Command.PlaceRoom(SkyLobby, width - SkyLobbyWidth, 0, f, 0, SkyLobbyWidth));
            }
            for (int shaft = 0; shaft < 3; shaft++)
            {
                Do(sim, Command.PlaceTransport(Elevator, shaft, 0, 0, BenchmarkTransferFloor, 5));
                Do(sim, Command.PlaceTransport(Elevator, 3 + shaft, 0, BenchmarkTransferFloor, BenchmarkTopFloor, 5));
            }
            Stairwell(sim, 6, 0, BenchmarkTopFloor);
        }

        private static void Row(TowerSim sim, string blueprintId, int column, int count, int floor)
        {
            RoomDef def;
            if (!sim.Blueprints.TryGetRoom(blueprintId, out def)) throw new InvalidOperationException("The sample tower needs the blueprint " + blueprintId + ".");
            for (int i = 0; i < count; i++) Do(sim, Command.PlaceRoom(blueprintId, column + i * def.Width, 0, floor));
        }

        private static void Stairwell(TowerSim sim, int column, int bottomFloor, int topFloor)
        {
            for (int f = bottomFloor; f < topFloor; f++) Do(sim, Command.PlaceTransport(Stairs, column, 0, f, f + 1));
        }

        private static void Do(TowerSim sim, Command command)
        {
            RejectReason reason = sim.Validate(command);
            if (reason != RejectReason.None)
                throw new InvalidOperationException("The sample tower could not be built: " + command.Kind + " " + command.BlueprintId + " at column " + command.Column + ", floor " + command.Floor + " was refused (" + reason + ").");
            sim.Enqueue(command);
            sim.ApplyPendingCommands();
        }
    }
}
