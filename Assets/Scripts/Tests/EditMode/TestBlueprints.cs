using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Tests
{
    /// <summary>
    /// The milestone 1 blueprint set, built in code. It must stay equal to the assets under
    /// Assets/Data (BlueprintTests checks that in the editor); the assets are generated from this
    /// by Tools/Headless/AssetGen until the CSV importer exists.
    /// All numbers are untested starting values (Formulas.md).
    /// </summary>
    public static class TestBlueprints
    {
        public const string Lobby = "room.lobby";
        public const string Office = "room.office_small";
        public const string Construction = "room.office_construction";
        public const string CivilEngineering = "room.office_civil_engineering";
        public const string SoftwareSystems = "room.office_software";
        public const string Marketing = "room.office_marketing";
        /// <summary>The finance sector (Formulas.md 72).</summary>
        public const string BankBranch = "room.bank_branch", Brokerage = "room.brokerage", InvestmentHouse = "room.investment_house";
        public const string RepairTechnicians = "room.office_repair";
        public const string Laboratory = "room.lab";
        public const string MedicalDevices = "room.office_medical_devices";
        public const string Automotive = "room.office_automotive";
        public const string Apartment = "room.apartment_small";
        public const string CrewQuarters = "room.crew_quarters";
        public const string Studio = "room.technician_studio";
        public const string Suite = "room.professional_suite";
        public const string Residence = "room.research_residence";
        public const string FoodCounter = "room.food_counter";
        public const string SecurityPost = "room.security_post";
        public const string Clinic = "room.clinic";
        public const string Kitchen = "room.kitchen";
        public const string MaintenanceBay = "room.maintenance_bay";
        public const string Garden = "room.garden";
        public const string LoadingDock = "room.loading_dock";
        public const string Storage = "room.storage";
        public const string Hydroponics = "room.hydroponics";
        public const string Fabricator = "room.fabricator";
        public const string Sanitation = "room.sanitation";
        public const string Pharmacy = "room.shop_pharmacy";
        public const string FreightElevator = "transport.elevator_freight";
        public const string PowerPlant = "room.power_plant";
        public const string WaterPlant = "room.water_plant";
        public const string Provisions = "room.shop_provisions";
        public const string Lounge = "room.lounge";
        /// <summary>Evening venues (Formulas.md 87): a place to dine, to dance, to train and to see a show.</summary>
        /// <summary>More shops (Formulas.md 88): a large food market, a shop for clothes and gear, and a bookshop.</summary>
        public const string MarketHall = "room.market_hall", Outfitter = "room.shop_outfitter", Bookshop = "room.shop_books";
        /// <summary>Data links (Formulas.md 89): the tower's relay, and the tenant whose staff run it.</summary>
        public const string DataRelay = "room.data_relay", SystemsOps = "room.office_systems_ops";
        public const string Restaurant = "room.restaurant", Club = "room.club", Gym = "room.gym", Theatre = "room.theatre";
        public const string SkyLobby = "room.sky_lobby";
        public const string ParkingGarage = "room.parking_garage";
        public const string TransitStation = "room.transit_station";
        public const string DockingPort = "room.docking_port";
        public const string School = "room.school";
        public const string University = "room.university";
        /// <summary>The owner's rooms (Formulas.md 70): where what the owner buys is shown.</summary>
        public const string OwnersResidence = "room.owners_residence", Gallery = "room.gallery";
        /// <summary>Where precious resources are kept (Formulas.md 71): below ground, and it wants a security post in reach.</summary>
        public const string Vault = "room.vault";
        public const string DataHall = "room.data_hall";
        public const string ElevatedRail = "room.elevated_rail_station";
        public const string AirTaxiDeck = "room.air_taxi_deck";
        public const string Skybridge = "room.skybridge";
        public const string Stairs = "transport.stairs";
        public const string Escalator = "transport.escalator";
        public const string Elevator = "transport.elevator_standard";
        public const string ExpressElevator = "transport.elevator_express";
        public const string ServiceElevator = "transport.elevator_service";
        public const string Resident = "cohort.resident";
        public const string OfficeWorker = "cohort.office_worker";

        public static BlueprintDatabase Build()
        {
            return new BlueprintDatabase(Rooms(), Transports(), Cohorts(), Balance(), Tech(), Scenarios(), Holdings());
        }

        /// <summary>The same set with enough money that tests can build freely.</summary>
        public static BlueprintDatabase BuildRich()
        {
            BalanceDef balance = Balance();
            balance.StartingBalance = 100000000000L;
            balance.SkyLobbyEveryFloors = 0; // most tests build tall towers without sky lobbies
            return new BlueprintDatabase(Rooms(), Transports(), Cohorts(), balance, Tech(), Scenarios(), Holdings());
        }

        /// <summary>The rich set with the height gate on, as shipped.</summary>
        public static BlueprintDatabase BuildGated()
        {
            BalanceDef balance = Balance();
            balance.StartingBalance = 100000000000L;
            return new BlueprintDatabase(Rooms(), Transports(), Cohorts(), balance, Tech(), Scenarios(), Holdings());
        }

        /// <summary>
        /// The rich set with the movement numbers the hand-computed routing cases were worked
        /// with (walking 8 cells a tick, elevator 1 floor a tick, 1 tick a stop, 16 to a car), so
        /// retuning the shipped numbers does not mean redoing that arithmetic.
        /// </summary>
        public static BlueprintDatabase BuildReference()
        {
            BalanceDef balance = Balance();
            balance.StartingBalance = 100000000000L;
            balance.WalkCellsPerTick = 8f;
            balance.SkyLobbyEveryFloors = 0;
            List<TransportDef> transports = Transports();
            foreach (TransportDef t in transports)
                if (t.Id == Elevator) { t.FloorsPerTick = 1f; t.StopTicks = 1f; t.CarCapacity = 16; }
            return new BlueprintDatabase(Rooms(), transports, Cohorts(), balance, Tech(), Scenarios(), Holdings());
        }

        /// <summary>Repair technicians (Formulas.md 46): a sector office that also sells repairs to the tower, paid by the unit of work.</summary>
        private static RoomDef RepairOffice()
        {
            RoomDef def = SectorOffice(RepairTechnicians, "room.office_repair", SectorKind.Repair, SectorKind.None, 10000, 4500, 800, 0, 0, 0f, 0.1f);
            def.RepairWorkPerStaff = 0.25f;
            return def;
        }

        /// <summary>A sector office that makes a physical good (Formulas.md 43): so many units an hour at full staff, onto its own shelf, with carts to send them out.</summary>
        private static RoomDef Maker(RoomDef office, GoodsKind kind, float perHour, float shelf, int cartsPerHour, float partsPerUnit, float partsShelf, float exportFeeMult = 1f)
        {
            office.StockKind = kind; office.ProducePerHour = perHour; office.StockCapacity = shelf; office.FreightPerHour = cartsPerHour; office.ExportsSurplus = true;
            // Parts come in from outside by freight (Formulas.md 44): no parts, nothing made.
            office.InputKind = GoodsKind.Parts; office.InputPerUnit = partsPerUnit; office.InputCapacity = partsShelf; office.ExportFeeMult = exportFeeMult;
            return office;
        }

        /// <summary>A maker that needs a second kind of goods for every unit it makes (Formulas.md 84).</summary>
        private static RoomDef SecondInput(RoomDef maker, GoodsKind kind, float perUnit, float shelf)
        {
            maker.Input2Kind = kind; maker.Input2PerUnit = perUnit; maker.Input2Capacity = shelf;
            return maker;
        }

        /// <summary>The worker type a sector's jobs need (Formulas.md 50).</summary>
        private static WorkerType WorkerTypeOf(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return WorkerType.Trades;
                case SectorKind.MedicalDevices:
                case SectorKind.Automotive:
                case SectorKind.Repair: return WorkerType.Technical;
                case SectorKind.CivilEngineering:
                case SectorKind.Software:
                case SectorKind.Marketing:
                case SectorKind.Finance: return WorkerType.Professional;
                case SectorKind.Laboratory: return WorkerType.Research;
                default: return WorkerType.General;
            }
        }

        /// <summary>A room whose staff also earn research points (Formulas.md 53).</summary>
        private static RoomDef Researching(RoomDef def, float perStaff) { def.ResearchPerStaff = perStaff; return def; }

        public const string UnlockLeisure = "unlock.leisure", UnlockVenues = "unlock.venues", UnlockRetail = "unlock.retail", UnlockDataLinks = "unlock.data_links", UnlockHealth = "unlock.health", UnlockGrowing = "unlock.growing", UnlockKitchen = "unlock.kitchen",
            UnlockParking = "unlock.parking", UnlockTransit = "unlock.transit", UnlockDockingPort = "unlock.docking_port", UnlockElevatedRail = "unlock.elevated_rail", UnlockAirTaxi = "unlock.air_taxi", UnlockSkybridge = "unlock.skybridge", UnlockSchool = "unlock.school", UnlockUniversity = "unlock.university", UnlockFreightElevator = "unlock.freight_elevator", UnlockRepairServices = "unlock.repair_services",
            UnlockMarketing = "unlock.marketing", UnlockMedicalDevices = "unlock.medical_devices", UnlockVehicles = "unlock.vehicles", UnlockEstate = "unlock.estate", UnlockVault = "unlock.vault", UnlockDataHall = "unlock.data_hall",
            UnlockBanking = "unlock.banking", UnlockBrokerage = "unlock.brokerage", UnlockInvestmentHouse = "unlock.investment_house";

        /// <summary>
        /// What is earned through research (Formulas.md 54; the owner's ruling of 25 December 2026). Anything not named here a
        /// new tower can build from its first day: lobby, sky lobby, stairs, escalator, elevator, service elevator, plain office,
        /// construction, civil engineering and software offices, laboratory, apartment, food counter, provisions shop, loading
        /// dock, storage, sanitation, maintenance bay, security post, power and water plants.
        /// </summary>
        private static readonly Dictionary<string, string> GatedBy = new Dictionary<string, string>
        {
            { Lounge, UnlockLeisure }, { Garden, UnlockLeisure },
            { MarketHall, UnlockRetail }, { Outfitter, UnlockRetail }, { Bookshop, UnlockRetail },
            { DataRelay, UnlockDataLinks }, { SystemsOps, UnlockDataLinks },
            { Restaurant, UnlockVenues }, { Club, UnlockVenues }, { Gym, UnlockVenues }, { Theatre, UnlockVenues },
            { Clinic, UnlockHealth }, { Pharmacy, UnlockHealth },
            { Hydroponics, UnlockGrowing },
            { Kitchen, UnlockKitchen },
            { ParkingGarage, UnlockParking },
            { TransitStation, UnlockTransit },
            { DockingPort, UnlockDockingPort },
            { School, UnlockSchool },
            { University, UnlockUniversity },
            { ElevatedRail, UnlockElevatedRail },
            { AirTaxiDeck, UnlockAirTaxi },
            { Skybridge, UnlockSkybridge },
            { FreightElevator, UnlockFreightElevator },
            { RepairTechnicians, UnlockRepairServices },
            { Marketing, UnlockMarketing },
            { MedicalDevices, UnlockMedicalDevices }, { Fabricator, UnlockMedicalDevices },
            { Automotive, UnlockVehicles },
            { OwnersResidence, UnlockEstate }, { Gallery, UnlockEstate }, { Vault, UnlockVault }, { DataHall, UnlockDataHall },
            { BankBranch, UnlockBanking }, { Brokerage, UnlockBrokerage }, { InvestmentHouse, UnlockInvestmentHouse },
        };

        private static TechNodeDef Node(string id, int cost, string unlock, params string[] needs)
        {
            return new TechNodeDef
            {
                Id = id, DisplayNameKey = id + ".name", ResearchCost = cost,
                Unlocks = new List<string> { unlock }, Prerequisites = new List<string>(needs),
            };
        }

        /// <summary>A standing programme (Formulas.md 68): researched again and again, each level dearer than the last.</summary>
        private static TechNodeDef Programme(string id, ProgrammeKind kind, float step, int cost, params string[] needs)
        {
            return new TechNodeDef
            {
                Id = id, DisplayNameKey = id + ".name", ResearchCost = cost,
                Prerequisites = new List<string>(needs), Programme = kind, ProgrammeStep = step, MaxLevel = 10, CostGrowth = 1.5f,
            };
        }

        public const string ProgrammeMaterials = "tech.programme_materials", ProgrammeMethods = "tech.programme_methods", ProgrammeMarkets = "tech.programme_markets";

        private static TechNodeDef When(TechNodeDef node, TechMetric metric, int value, SectorKind sector = SectorKind.None)
        {
            node.Conditions.Add(new TechConditionDef { Metric = metric, Sector = sector, Value = value });
            return node;
        }

        public const string FirstCharter = "scenario.first_charter", OutOfTheRed = "scenario.out_of_the_red", ResearchCampus = "scenario.research_campus", TradesQuarter = "scenario.trades_quarter", SkyLink = "scenario.sky_link", Collector = "scenario.collector";

        /// <summary>
        /// The first scenarios (Formulas.md 66). Which scenarios the game has is not the owner's ruling: these four are the
        /// build's picks, one for each thing milestone 4 added (a way back from debt, research, clusters, a way into the middle
        /// of the tower). Each is one row of Scenarios.csv.
        /// </summary>
        public static List<ScenarioDef> Scenarios()
        {
            return new List<ScenarioDef>
            {
                // The only scenario from an empty plot (Formulas.md 81), and the base for a guided first tower. Eight floors of homes over a lobby
                // floor with three shops take nearly all the starting money on the first day and earn the balance goal back on day 12 of 15; the goals and the days are first guesses.
                Goal(Goal(Goal(Scenario(FirstCharter,
                    ScenarioStart.EmptyPlot, 0, 15, researchStart: true),
                    ScenarioMetric.Residents, 180), ScenarioMetric.Shops, 3), ScenarioMetric.Balance, 20000000),
                // Left alone the tower pays back about 60 million in the thirty days of the term; with rents raised by a fifth it clears the 66 million on day 27.
                Goal(Goal(Scenario(OutOfTheRed,
                    ScenarioStart.SmallTower, 500000, 30, loan: 66000000),
                    ScenarioMetric.DebtCleared, 1), ScenarioMetric.Residents, 60),
                Goal(Goal(Goal(Scenario(ResearchCampus,
                    ScenarioStart.SmallTower, 30000000, 20),
                    ScenarioMetric.RoomsBuilt, 1, target: University), ScenarioMetric.SectorStaff, 80, sector: SectorKind.Laboratory), ScenarioMetric.ResearchEarned, 1500),
                Goal(Goal(Goal(Scenario(TradesQuarter,
                    ScenarioStart.SmallTower, 12000000, 15),
                    ScenarioMetric.ResidentsOfType, 72, type: WorkerType.Trades), ScenarioMetric.SectorStaff, 60, sector: SectorKind.Construction), ScenarioMetric.Balance, 30000000),
                Goal(Goal(Goal(Scenario(SkyLink,
                    ScenarioStart.SmallTower, 16000000, 15),
                    ScenarioMetric.RoomsBuilt, 1, target: ElevatedRail), ScenarioMetric.TopFloor, 10), ScenarioMetric.Residents, 150),
                // The owner's wealth as a goal (Formulas.md 79). Five floors and the residence take about half the money; the rest buys standing from the
                // dealer's lots a day at a time, about one point of standing for each million (the scripted owner gets there on day 16 to 18), and the last goal keeps the owner from spending the tower's working money on it.
                Goal(Goal(Goal(Scenario(Collector,
                    ScenarioStart.SmallTower, 90000000, 20),
                    ScenarioMetric.RoomsBuilt, 1, target: OwnersResidence), ScenarioMetric.Standing, 50), ScenarioMetric.Balance, 10000000),
            };
        }

        /// <summary>The pieces the owner can buy (Formulas.md 69): art and luxury goods from two million to three hundred million.</summary>
        public static List<HoldingDef> Holdings()
        {
            return new List<HoldingDef>
            {
                Holding("holding.tideline_study", HoldingClass.Art, 2000000),
                Holding("holding.salt_on_glass", HoldingClass.Art, 3000000),
                Holding("holding.ferry_queue", HoldingClass.Art, 4000000),
                Holding("holding.pilings_low_water", HoldingClass.Art, 5000000),
                Holding("holding.lantern_quarter_rain", HoldingClass.Art, 7000000),
                Holding("holding.three_cranes", HoldingClass.Art, 9000000),
                Holding("holding.delta_from_the_air", HoldingClass.Art, 12000000),
                Holding("holding.wall_builders", HoldingClass.Art, 16000000),
                Holding("holding.storm_gate_closed", HoldingClass.Art, 22000000),
                Holding("holding.brackwater_nocturne", HoldingClass.Art, 30000000),
                Holding("holding.drowned_orchard", HoldingClass.Art, 40000000),
                Holding("holding.first_light_seawall", HoldingClass.Art, 55000000),
                Holding("holding.charter_clerk", HoldingClass.Art, 75000000),
                Holding("holding.old_shoreline", HoldingClass.Art, 100000000),
                Holding("holding.orbit_morning_side", HoldingClass.Art, 135000000),
                Holding("holding.last_dry_street", HoldingClass.Art, 180000000),
                Holding("holding.shuttle_rising", HoldingClass.Art, 240000000),
                Holding("holding.commission_in_session", HoldingClass.Art, 300000000),
                // Precious resources (Formulas.md 71): bought by the unit and kept in a vault. A unit's standing is half its price in millions.
                Precious("holding.bullion", 2000000),
                Precious("holding.rare_earths", 4000000),
                Precious("holding.orbital_platinum", 8000000),
                Precious("holding.helium3", 16000000),
                Holding("holding.reed_tea_service", HoldingClass.Luxury, 2000000),
                Holding("holding.tide_clock", HoldingClass.Luxury, 3000000),
                Holding("holding.basalt_chess_set", HoldingClass.Luxury, 4000000),
                Holding("holding.racing_skiff", HoldingClass.Luxury, 6000000),
                Holding("holding.concert_piano", HoldingClass.Luxury, 8000000),
                Holding("holding.pressure_suit", HoldingClass.Luxury, 11000000),
                Holding("holding.chart_table", HoldingClass.Luxury, 15000000),
                Holding("holding.kinetic_chandelier", HoldingClass.Luxury, 20000000),
                Holding("holding.pre_flood_cellar", HoldingClass.Luxury, 28000000),
                Holding("holding.hydrofoil_runabout", HoldingClass.Luxury, 38000000),
                Holding("holding.observatory_dome", HoldingClass.Luxury, 52000000),
                Holding("holding.hand_built_ground_car", HoldingClass.Luxury, 70000000),
                Holding("holding.orbital_dinner_service", HoldingClass.Luxury, 95000000),
                Holding("holding.air_yacht", HoldingClass.Luxury, 130000000),
                // Made to order by the tower's own sectors (Formulas.md 77). The dealer never has them.
                Made(Holding("holding.household_system", HoldingClass.Luxury, 10000000), SectorKind.Software, 5),
                Made(Holding("holding.tidal_model", HoldingClass.Art, 14000000), SectorKind.CivilEngineering, 8),
                Made(Holding("holding.private_medical_suite", HoldingClass.Luxury, 18000000), SectorKind.MedicalDevices, 10),
                Made(Holding("holding.first_prototype", HoldingClass.Art, 20000000), SectorKind.Laboratory, 15),
                Made(Holding("holding.coachbuilt_car", HoldingClass.Luxury, 24000000), SectorKind.Automotive, 12),
                Made(Holding("holding.roof_pavilion", HoldingClass.Luxury, 32000000), SectorKind.Construction, 20),
                Holding("holding.zero_g_pearls", HoldingClass.Luxury, 175000000),
                Holding("holding.suborbital_racer", HoldingClass.Luxury, 230000000),
            };
        }

        private static HoldingDef Holding(string id, HoldingClass kind, long price)
        {
            // Prestige is the base price in millions: what a piece adds to standing is what it is worth, not what the market does to it.
            return new HoldingDef { Id = id, DisplayNameKey = id + ".name", Class = kind, BasePrice = price, Prestige = (int)(price / 1000000) };
        }

        /// <summary>A piece the tower's own businesses make to order (Formulas.md 77).</summary>
        private static HoldingDef Made(HoldingDef def, SectorKind sector, int days) { def.MadeBy = sector; def.MakeDays = days; return def; }

        private static HoldingDef Precious(string id, long price)
        {
            return new HoldingDef { Id = id, DisplayNameKey = id + ".name", Class = HoldingClass.Precious, BasePrice = price, Prestige = (int)(price / 2000000) };
        }

        private static ScenarioDef Scenario(string id, ScenarioStart start, long balance, int days, long loan = 0, bool researchStart = false)
        {
            var s = new ScenarioDef { Id = id, DisplayNameKey = id + ".name", Start = start, StartingBalance = balance, DeadlineDays = days, StartingLoan = loan, ResearchStart = researchStart };
            for (int i = 0; i < ScenarioDef.GoalSlots; i++) s.GoalTarget[i] = "";
            return s;
        }

        /// <summary>Fills the scenario's next empty goal slot.</summary>
        private static ScenarioDef Goal(ScenarioDef s, ScenarioMetric metric, long value, SectorKind sector = SectorKind.None, WorkerType type = WorkerType.General, string target = "")
        {
            int i = System.Array.IndexOf(s.GoalMetric, ScenarioMetric.None);
            s.GoalMetric[i] = metric; s.GoalValue[i] = value; s.GoalSector[i] = sector; s.GoalType[i] = type; s.GoalTarget[i] = target;
            return s;
        }

        /// <summary>
        /// The research tree (Formulas.md 53 and 54). The cheap first nodes come within the first ten days of a tower with one
        /// laboratory; the sector offices at the end want a working sector as well as points.
        /// </summary>
        public static List<TechNodeDef> Tech()
        {
            return new List<TechNodeDef>
            {
                Node("tech.leisure", 30, UnlockLeisure),
                Node("tech.repair_services", 40, UnlockRepairServices),
                When(Node("tech.data_links", 200, UnlockDataLinks), TechMetric.SectorStaff, 24, SectorKind.Software),
                When(Node("tech.retail", 70, UnlockRetail), TechMetric.Shops, 4),
                When(Node("tech.venues", 90, UnlockVenues, "tech.leisure"), TechMetric.Residents, 60),
                When(Node("tech.health", 60, UnlockHealth), TechMetric.Residents, 60),
                When(Node("tech.growing", 60, UnlockGrowing), TechMetric.Shops, 4),
                When(Node("tech.transit", 150, UnlockTransit), TechMetric.Residents, 90),
                When(Node("tech.parking", 60, UnlockParking), TechMetric.Residents, 90),
                Node("tech.kitchen", 80, UnlockKitchen, "tech.growing"),
                Node("tech.freight_elevator", 100, UnlockFreightElevator),
                When(Node("tech.marketing", 80, UnlockMarketing), TechMetric.SectorStaff, 12, SectorKind.Software),
                When(Node("tech.medical_devices", 150, UnlockMedicalDevices, "tech.health"), TechMetric.SectorStaff, 12, SectorKind.Laboratory),
                When(Node("tech.estate", 120, UnlockEstate), TechMetric.Residents, 90),
                Node("tech.vault", 200, UnlockVault, "tech.estate"),
                When(Node("tech.data_hall", 300, UnlockDataHall, "tech.estate"), TechMetric.SectorStaff, 24, SectorKind.Software),
                Node("tech.banking", 150, UnlockBanking),
                Node("tech.brokerage", 250, UnlockBrokerage, "tech.banking"),
                When(Node("tech.investment_house", 350, UnlockInvestmentHouse, "tech.brokerage"), TechMetric.SectorStaff, 24, SectorKind.Software),
                When(Node("tech.school", 80, UnlockSchool), TechMetric.Residents, 60),
                When(Node("tech.university", 250, UnlockUniversity, "tech.school"), TechMetric.SectorStaff, 24, SectorKind.Laboratory),
                Node("tech.elevated_rail", 250, UnlockElevatedRail, "tech.transit"),
                Node("tech.air_taxi", 300, UnlockAirTaxi, "tech.transit"),
                Node("tech.skybridge", 350, UnlockSkybridge, "tech.elevated_rail"),
                Node("tech.docking_port", 400, UnlockDockingPort, "tech.transit", "tech.freight_elevator"),
                When(Node("tech.vehicles", 200, UnlockVehicles, "tech.marketing", "tech.freight_elevator"), TechMetric.SectorStaff, 12, SectorKind.Marketing),
                Node(Game.Simulation.Core.Unlocks.TechDestinationControl, 80, Game.Simulation.Core.Unlocks.DestinationControl),
                Node(Game.Simulation.Core.Unlocks.TechExpressElevator, 300, Game.Simulation.Core.Unlocks.ExpressElevator, Game.Simulation.Core.Unlocks.TechDestinationControl),
                Programme(ProgrammeMaterials, ProgrammeKind.Materials, 0.05f, 300, "tech.repair_services"),
                Programme(ProgrammeMethods, ProgrammeKind.Methods, 0.05f, 300, "tech.university"),
                Programme(ProgrammeMarkets, ProgrammeKind.Markets, 0.01f, 300, "tech.marketing"),
            };
        }

        private static RoomDef SectorOffice(string id, string key, SectorKind sector, SectorKind input, long revenue, long wage, long supplies, long inside, long outside, float supplyPerStaff, float cycle, LevyKind levy = LevyKind.Services)
        {
            return new RoomDef
            {
                WorkerType = WorkerTypeOf(sector),
                Id = id, DisplayNameKey = key + ".name", Category = RoomCategory.Workplace,
                Width = 4, Depth = 1, Doors = new List<DoorDef> { new DoorDef { Column = 1, Row = 0, Facing = Facing.South } },
                BuildCost = 630000, BaseUpkeep = 15000, BaseRent = 60000,
                CohortArchetypeId = OfficeWorker, OccupantCapacity = 12, JobSlots = 12, InteriorStyles = 6,
                RevenuePerStaff = revenue, WagePerStaff = wage, SuppliesPerStaff = supplies, LevyKind = levy,
                PowerDemand = 4f, WaterDemand = 1f,
                Sector = sector, InputSector = input, InputInsidePerStaff = inside, InputOutsidePerStaff = outside, SupplyPerStaff = supplyPerStaff, CycleSensitivity = cycle,
                Sensitivity = Sens(0.5f, 0f, 0.3f, 0f), AccessWeight = 2f, QuietWeight = 1f, HeightWeight = 0.5f, MaxTenantTier = 3,
                ServiceNeed = Needs(1f, 0f, 1f), ServiceWeight = 1f, AmenityWeight = 0.3f,
            };
        }

        private static RoomDef Finance(string id, string key, int jobs, long rent, long cost, long revenue, long wage, long supplies, float cycle)
        {
            RoomDef def = SectorOffice(id, key, SectorKind.Finance, SectorKind.Software, revenue, wage, supplies, 600, 1700, 0f, cycle);
            def.JobSlots = jobs; def.OccupantCapacity = jobs; def.BaseRent = rent; def.BuildCost = cost;
            def.InteriorStyles = 2;
            return def;
        }

        /// <summary>A bank branch opens a credit line and keeps businesses in reach in working capital (Formulas.md 73).</summary>
        private static RoomDef Bank(RoomDef def, long creditLine, float clients) { def.CreditLine = creditLine; def.BankClients = clients; return def; }

        /// <summary>A brokerage narrows the owner's spread, adds lots to the day's sale and places Seawall bonds (Formulas.md 74).</summary>
        private static RoomDef Broker(RoomDef def, float spread, int lots, long bondCap) { def.BrokerSpread = spread; def.BrokerLots = lots; def.BondCap = bondCap; return def; }

        /// <summary>An investment house manages sector funds for the owner (Formulas.md 76).</summary>
        private static RoomDef Manager(RoomDef def, int sectors) { def.ManagedSectors = sectors; return def; }

        /// <summary>A business whose staff use data links (Formulas.md 89): so many a staffed job a day.</summary>
        private static RoomDef UsesData(RoomDef def, float perStaff) { def.DataPerStaff = perStaff; return def; }

        /// <summary>
        /// Systems operations (Formulas.md 89): a software-sector tenant staffed by technicians. It supplies twice the clients a
        /// software firm does for less revenue, and its staff add links to a relay whose floors they work on.
        /// </summary>
        private static RoomDef SystemsOperations()
        {
            RoomDef def = SectorOffice(SystemsOps, "room.office_systems_ops", SectorKind.Software, SectorKind.None, 13000, 4500, 1200, 0, 0, 3f, 0.05f, LevyKind.Subscriptions);
            def.WorkerType = WorkerType.Technical; def.InteriorStyles = 2;
            def.OpsLinksPerStaff = 15f; def.DataPerStaff = 1f;
            return def;
        }

        private static float[] Needs(float security, float medical, float maintenance) { return new[] { security, medical, maintenance }; }

        private static float[] Sens(float noise, float odour, float vibration, float crowd) { return new[] { noise, odour, vibration, crowd }; }

        public static List<RoomDef> Rooms()
        {
            // One room deep: the door is the cell people step in from, on the floor in front of the room.
            var south = new List<DoorDef> { new DoorDef { Column = 1, Row = 0, Facing = Facing.South } };
            var rooms = new List<RoomDef>
            {
                new RoomDef
                {
                    Id = Lobby, DisplayNameKey = "room.lobby.name", Category = RoomCategory.Entrance,
                    Width = 8, Depth = 1, MinWidth = 2, MaxWidth = 96, PlacementRules = PlacementRules.GroundOnly,
                    BuildCost = 500000, BaseUpkeep = 5000, UpkeepIsFixed = true,
                    ThroughputPerTick = 20, OutsideWorkerPool = 1500, OutsideJobPool = 500, FreightPerHour = 2,
                },
                new RoomDef
                {
                    // A second door into the tower for people who drive (Formulas.md 49): more outside workers and more throughput than a lobby alone, a fixed upkeep and a little noise.
                    // Everyone who comes in through it pays FeePerUse when the parking fee is on.
                    Id = ParkingGarage, DisplayNameKey = "room.parking_garage.name", Category = RoomCategory.Entrance,
                    Width = 10, Depth = 1, MinWidth = 6, MaxWidth = 40, PlacementRules = PlacementRules.GroundOnly,
                    BuildCost = 1200000, BaseUpkeep = 15000, UpkeepIsFixed = true, PowerDemand = 2f,
                    ThroughputPerTick = 12, OutsideWorkerPool = 600, FeePerUse = 250,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.4f, Radius = 6f, Hours = NuisanceHours.Day } },
                },
                new RoomDef
                {
                    // A rail stop (Formulas.md 57): a much wider reach than a lobby and a fare on everyone who rides in, but people arrive a train at a time
                    // and its upkeep is high whatever its use, so it is a debt trap for a tower too small to fill it.
                    Id = TransitStation, DisplayNameKey = "room.transit_station.name", Category = RoomCategory.Entrance,
                    // On the ground floor, or on any basement level as a subway stop.
                    Width = 16, Depth = 1, MinWidth = 12, MaxWidth = 40, PlacementRules = PlacementRules.MaxFloor, MaxFloor = 0,
                    BuildCost = 6000000, BaseUpkeep = 70000, UpkeepIsFixed = true, PowerDemand = 6f,
                    ThroughputPerTick = 24, ArrivalEveryTicks = 10, OutsideWorkerPool = 3000, OutsideJobPool = 1500, FarePerUse = 40,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.6f, Radius = 8f } },
                },
                new RoomDef
                {
                    // A shuttle dock high in the tower (Formulas.md 62): a second entrance at the far end from the lobby, where people arrive a shuttle at a
                    // time and pay a landing fee, and a dock for goods whose exports earn more. Very high fixed upkeep: the late-game debt trap.
                    Id = DockingPort, DisplayNameKey = "room.docking_port.name", Category = RoomCategory.Entrance,
                    Width = 12, Depth = 1, MinWidth = 10, MaxWidth = 30, PlacementRules = PlacementRules.MinFloor, MinFloor = 10,
                    BuildCost = 15000000, BaseUpkeep = 150000, UpkeepIsFixed = true, PowerDemand = 10f,
                    ThroughputPerTick = 4, ArrivalEveryTicks = 30, OutsideWorkerPool = 600, OutsideJobPool = 600, FarePerUse = 150,
                    FreightPerHour = 20, ExportFeeBonus = 1f,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.8f, Radius = 10f } },
                },
                new RoomDef
                {
                    // A maglev stop part way up the tower (Formulas.md 64): the transit station lifted onto an elevated line. A second lobby for
                    // the middle floors that carries many people for a low fare. Dearer than the ground station because the line has to be held up.
                    Id = ElevatedRail, DisplayNameKey = "room.elevated_rail_station.name", Category = RoomCategory.Entrance,
                    Width = 14, Depth = 1, MinWidth = 12, MaxWidth = 40, PlacementRules = PlacementRules.MinFloor | PlacementRules.MaxFloor, MinFloor = 5, MaxFloor = 30,
                    BuildCost = 9000000, BaseUpkeep = 100000, UpkeepIsFixed = true, PowerDemand = 8f,
                    ThroughputPerTick = 20, ArrivalEveryTicks = 10, OutsideWorkerPool = 2500, OutsideJobPool = 1200, FarePerUse = 40,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.7f, Radius = 9f } },
                },
                new RoomDef
                {
                    // A landing bay for flying cars (Formulas.md 64): few people, a high fare, and far more professionals and researchers among them
                    // than come in by any other door. Small and cheap beside a station, so a neighbourhood of labs high up can have one of its own.
                    Id = AirTaxiDeck, DisplayNameKey = "room.air_taxi_deck.name", Category = RoomCategory.Entrance,
                    Width = 6, Depth = 1, MinWidth = 6, MaxWidth = 12, PlacementRules = PlacementRules.MinFloor, MinFloor = 20,
                    BuildCost = 4000000, BaseUpkeep = 60000, UpkeepIsFixed = true, PowerDemand = 4f,
                    ThroughputPerTick = 1, ArrivalEveryTicks = 8, ArrivalSize = 4, OutsideWorkerPool = 200, OutsideJobPool = 100, FarePerUse = 400,
                    // Its taxis wear out (Formulas.md 84): it uses vehicles by the hour, from a maker in the tower or from outside, and flies fewer without.
                    StockKind = GoodsKind.Vehicles, StockCapacity = 40f, GoodsPerHour = 0.2f,
                    ArrivalSkillShare = new[] { 0f, 0f, 0f, 0.5f, 0.3f },
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.5f, Radius = 6f, Hours = NuisanceHours.Day } },
                },
                new RoomDef
                {
                    // An enclosed walkway to a neighbouring tower (Formulas.md 65): a door people walk through at any moment, with no fare. It brings
                    // that tower's workers and, above all, its shoppers to this floor, and gives residents its jobs. Small, so a shopping floor can have one.
                    Id = Skybridge, DisplayNameKey = "room.skybridge.name", Category = RoomCategory.Entrance,
                    Width = 4, Depth = 1, MinWidth = 4, MaxWidth = 8, PlacementRules = PlacementRules.MinFloor | PlacementRules.MaxFloor | PlacementRules.OutsideEdge, MinFloor = 15, MaxFloor = 60, MaxCount = 4,
                    BuildCost = 5000000, BaseUpkeep = 50000, UpkeepIsFixed = true, PowerDemand = 2f,
                    ThroughputPerTick = 6, OutsideWorkerPool = 400, OutsideJobPool = 400, VisitorDraw = 3f,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Crowd, Strength = 0.4f, Radius = 5f } },
                },
                new RoomDef
                {
                    // Opens the next block of floors; no tenant, no rent, a high fixed upkeep (a maintenance debt trap if built early).
                    Id = SkyLobby, DisplayNameKey = "room.sky_lobby.name", Category = RoomCategory.Structure, IsSkyLobby = true,
                    Width = 16, Depth = 1, MinWidth = 8, MaxWidth = 96,
                    BuildCost = 4000000, BaseUpkeep = 60000, UpkeepIsFixed = true,
                },
                // An amenity: a garden anyone in the tower may walk to for a while, mostly on rest days. No tenant, no rent.
                new RoomDef
                {
                    Id = Garden, PowerDemand = 1f, WaterDemand = 4f, DisplayNameKey = "room.garden.name", Category = RoomCategory.Structure,
                    Width = 6, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 2000000, BaseUpkeep = 12000, UpkeepIsFixed = true,
                    VisitorCapacity = 20, VisitPurpose = TripPurpose.ToLeisure,
                    AmenityValue = 0.6f, AmenityRadius = 60f,
                },
                new RoomDef
                {
                    // Where goods come in. No tenant, no rent, upkeep whether used or not; sends many more carts an hour than a lobby can.
                    Id = LoadingDock, PowerDemand = 3f, DisplayNameKey = "room.loading_dock.name", Category = RoomCategory.Structure,
                    Width = 5, Depth = 1, Doors = new List<DoorDef>(south), PlacementRules = PlacementRules.GroundOnly,
                    BuildCost = 1500000, BaseUpkeep = 20000, UpkeepIsFixed = true, FreightPerHour = 30,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.7f, Radius = 8f, Hours = NuisanceHours.Day } },
                },
                new RoomDef
                {
                    // Holds goods inside the tower (Formulas.md 36). Fills from the docks with the carts shops leave over; shops nearby order from it.
                    Id = Storage, PowerDemand = 2f, DisplayNameKey = "room.storage.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 900000, BaseUpkeep = 9000, UpkeepIsFixed = true, StockCapacity = 600f, FreightPerHour = 12, SpoilPerDay = 0.02f, StockKind = GoodsKind.Food,
                },
                new RoomDef
                {
                    // Fetches waste from shops and storage rooms and deals with it in the tower (Formulas.md 42): no disposal fee, cleaner shops, a fixed upkeep and a smell.
                    Id = Sanitation, PowerDemand = 4f, WaterDemand = 3f, DisplayNameKey = "room.sanitation.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 800000, BaseUpkeep = 9000, UpkeepIsFixed = true, WasteCartsPerHour = 8,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.5f, Radius = 5f } },
                },
                new RoomDef
                {
                    // Makes goods in the tower (Formulas.md 37): shops that buy them pay the tower, not the outside. High fixed upkeep whether the goods sell or not.
                    Id = Hydroponics, PowerDemand = 8f, WaterDemand = 10f, DisplayNameKey = "room.hydroponics.name", Category = RoomCategory.Structure,
                    Width = 5, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1000000, BaseUpkeep = 12000, UpkeepIsFixed = true,
                    StockCapacity = 300f, FreightPerHour = 10, ProducePerHour = 15f, SpoilPerDay = 0.05f, StockKind = GoodsKind.Food,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.4f, Radius = 6f } },
                },
                new RoomDef
                {
                    // Makes parts in the tower (Formulas.md 84): makers that take them pay the tower, not the outside. Fixed upkeep whether the parts are wanted or not.
                    Id = Fabricator, PowerDemand = 10f, WaterDemand = 2f, DisplayNameKey = "room.fabricator.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1500000, BaseUpkeep = 9000, UpkeepIsFixed = true,
                    StockCapacity = 240f, FreightPerHour = 8, ProducePerHour = 12f, StockKind = GoodsKind.Parts,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.4f, Radius = 6f, Hours = NuisanceHours.Day } },
                },
                // Plant rooms (Formulas.md 39): supply beyond what the site's mains give. No tenant, fixed upkeep, and neighbours hear them.
                new RoomDef
                {
                    Id = PowerPlant, DisplayNameKey = "room.power_plant.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 2000000, BaseUpkeep = 60000, UpkeepIsFixed = true, PowerSupply = 300f, WaterDemand = 2f, UtilityReachFloors = 15,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.6f, Radius = 7f }, new EmitterDef { Kind = NuisanceKind.Vibration, Strength = 0.5f, Radius = 5f } },
                },
                new RoomDef
                {
                    Id = WaterPlant, DisplayNameKey = "room.water_plant.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1500000, BaseUpkeep = 40000, UpkeepIsFixed = true, WaterSupply = 220f, PowerDemand = 6f, UtilityReachFloors = 15,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.5f, Radius = 6f } },
                },
                // Service facilities: no tenant, no rent, upkeep whether used or not (Formulas.md 6 and 21).
                new RoomDef
                {
                    Id = SecurityPost, PowerDemand = 2f, DisplayNameKey = "room.security_post.name", Category = RoomCategory.Structure,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1500000, BaseUpkeep = 20000, UpkeepIsFixed = true,
                    ProvidesService = true, Service = ServiceKind.Security, ReachTicks = 70f, ServiceCapacity = 30f,
                },
                new RoomDef
                {
                    // The shared kitchen (Formulas.md 51): cooks the staff meals of businesses within reach from food on its shelf. The tower's own, with fixed upkeep.
                    Id = Kitchen, PowerDemand = 5f, WaterDemand = 5f, DisplayNameKey = "room.kitchen.name", Category = RoomCategory.Structure,
                    Width = 5, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1200000, BaseUpkeep = 20000, UpkeepIsFixed = true,
                    MealsPerDay = 400, StockKind = GoodsKind.Food, StockCapacity = 120f, GoodsPerHour = 4f, SpoilPerDay = 0.05f,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.3f, Radius = 4f } },
                },
                new RoomDef
                {
                    Id = Clinic, PowerDemand = 3f, WaterDemand = 2f, DisplayNameKey = "room.clinic.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 3000000, BaseUpkeep = 40000, UpkeepIsFixed = true,
                    ProvidesService = true, Service = ServiceKind.Medical, ReachTicks = 90f, ServiceCapacity = 24f,
                    // Uses devices in care (Formulas.md 43): half a unit an hour. Without them it serves fewer people.
                    StockKind = GoodsKind.Devices, StockCapacity = 40f, GoodsPerHour = 0.5f,
                },
                // The owner's rooms (Formulas.md 70): no tenant and no rent, a fixed upkeep, and places where the owner's pieces are shown.
                new RoomDef
                {
                    Id = OwnersResidence, PowerDemand = 4f, WaterDemand = 3f, DisplayNameKey = "room.owners_residence.name", Category = RoomCategory.Structure,
                    Width = 8, Depth = 1, Doors = new List<DoorDef>(south), PlacementRules = PlacementRules.MinFloor, MinFloor = 10, MaxCount = 1,
                    BuildCost = 20000000, BaseUpkeep = 60000, UpkeepIsFixed = true,
                    LuxurySlots = 8, ArtSlots = 2,
                },
                new RoomDef
                {
                    Id = Gallery, PowerDemand = 3f, WaterDemand = 1f, DisplayNameKey = "room.gallery.name", Category = RoomCategory.Structure,
                    Width = 6, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 12000000, BaseUpkeep = 40000, UpkeepIsFixed = true,
                    ArtSlots = 6,
                },
                // The vault (Formulas.md 71): below ground, holds precious resources by the unit, and needs a security post's cover.
                new RoomDef
                {
                    Id = Vault, PowerDemand = 2f, WaterDemand = 0f, DisplayNameKey = "room.vault.name", Category = RoomCategory.Structure,
                    Width = 5, Depth = 1, Doors = new List<DoorDef>(south), PlacementRules = PlacementRules.BelowGroundOnly,
                    BuildCost = 15000000, BaseUpkeep = 50000, UpkeepIsFixed = true,
                    VaultUnits = 40, ServiceNeed = Needs(1f, 0f, 0f),
                },
                // The data hall (Formulas.md 78): racks of compute the owner buys. The largest single draw of power and water in the tower, and loud.
                new RoomDef
                {
                    Id = DataHall, PowerDemand = 60f, WaterDemand = 24f, DisplayNameKey = "room.data_hall.name", Category = RoomCategory.Structure,
                    Width = 6, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 25000000, BaseUpkeep = 80000, UpkeepIsFixed = true,
                    RackSlots = 40, ServiceNeed = Needs(0f, 0f, 1f),
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.6f, Radius = 8f } },
                },
                // The data relay (Formulas.md 89): carries the data links of businesses on the floors around it, who pay the tower in place of a
                // carrier outside. High up, power hungry, and a fixed upkeep whether or not anyone is in reach to use it.
                new RoomDef
                {
                    Id = DataRelay, PowerDemand = 30f, WaterDemand = 2f, DisplayNameKey = "room.data_relay.name", Category = RoomCategory.Structure,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south), PlacementRules = PlacementRules.MinFloor, MinFloor = 10,
                    BuildCost = 4000000, BaseUpkeep = 45000, UpkeepIsFixed = true,
                    LinkCapacity = 400, UtilityReachFloors = 12, ServiceNeed = Needs(0f, 0f, 1f),
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.3f, Radius = 4f } },
                },
                // Education (Formulas.md 63): rooms the tower runs, costly whatever their use, that raise the skills of residents who live within reach.
                new RoomDef
                {
                    Id = School, PowerDemand = 3f, WaterDemand = 2f, DisplayNameKey = "room.school.name", Category = RoomCategory.Structure,
                    Width = 6, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 4000000, BaseUpkeep = 60000, UpkeepIsFixed = true,
                    Teaches = TeachLevel.Vocational, TeachGain = 0.5f, StudentCapacity = 60f, ReachTicks = 36f, TeachRentPremium = 0.15f,
                },
                new RoomDef
                {
                    Id = University, PowerDemand = 8f, WaterDemand = 4f, DisplayNameKey = "room.university.name", Category = RoomCategory.Structure,
                    Width = 12, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 14000000, BaseUpkeep = 150000, UpkeepIsFixed = true,
                    Teaches = TeachLevel.Higher, TeachGain = 0.6f, StudentCapacity = 120f, ReachTicks = 30f, TeachRentPremium = 0.2f,
                    ResearchGain = 0.6f, ResearchStaffServed = 120f,
                },
                new RoomDef
                {
                    Id = MaintenanceBay, PowerDemand = 2f, WaterDemand = 1f, DisplayNameKey = "room.maintenance_bay.name", Category = RoomCategory.Structure,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1200000, BaseUpkeep = 15000, UpkeepIsFixed = true,
                    ProvidesService = true, Service = ServiceKind.Maintenance, ReachTicks = 70f, ServiceCapacity = 40f,
                },
                new RoomDef
                {
                    Id = Office, PowerDemand = 4f, WaterDemand = 1f, DisplayNameKey = "room.office_small.name", Category = RoomCategory.Workplace,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 560000, BaseUpkeep = 14000, BaseRent = 60000,
                    CohortArchetypeId = OfficeWorker, OccupantCapacity = 12, JobSlots = 12, InteriorStyles = 6,
                    RevenuePerStaff = 13000, WagePerStaff = 4000, SuppliesPerStaff = 1500, LevyKind = LevyKind.Services, CycleSensitivity = 0.1f,
                    Sensitivity = Sens(0.5f, 0f, 0.3f, 0f), AccessWeight = 2f, QuietWeight = 1f, HeightWeight = 0.5f, MaxTenantTier = 3,
                    ServiceNeed = Needs(1f, 0f, 1f), ServiceWeight = 1f, AmenityWeight = 0.3f,
                },
                new RoomDef
                {
                    Id = Provisions, PowerDemand = 3f, WaterDemand = 1f, DisplayNameKey = "room.shop_provisions.name", Category = RoomCategory.Commercial,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 380000, BaseUpkeep = 9000, BaseRent = 40000,
                    JobSlots = 3, VisitorCapacity = 10, SpendPerVisit = 900, ExpectedVisitsPerDay = 40,
                    VisitPurpose = TripPurpose.ToShop, ShopKind = ShopKind.Provisions, InteriorStyles = 4, OpenHour = 7, CloseHour = 23,
                    GoodsPerVisit = 2f, StockCapacity = 240f, SpoilPerDay = 0.04f, WasteCapacity = 120f, StockKind = GoodsKind.Food,
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.5f,
                },
                new RoomDef
                {
                    // Sells devices to residents for everyday health (Formulas.md 43). Its shelf fills from a medical devices office in the tower, or from outside at a higher price.
                    Id = Pharmacy, PowerDemand = 3f, WaterDemand = 1f, DisplayNameKey = "room.shop_pharmacy.name", Category = RoomCategory.Commercial,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 420000, BaseUpkeep = 10000, BaseRent = 45000,
                    JobSlots = 3, VisitorCapacity = 8, SpendPerVisit = 1400, ExpectedVisitsPerDay = 30,
                    VisitPurpose = TripPurpose.ToShop, ShopKind = ShopKind.Health, InteriorStyles = 4, OpenHour = 8, CloseHour = 22,
                    StockKind = GoodsKind.Devices, GoodsPerVisit = 0.5f, StockCapacity = 60f, WasteCapacity = 30f,
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.5f,
                },
                new RoomDef
                {
                    Id = Lounge, PowerDemand = 3f, WaterDemand = 2f, DisplayNameKey = "room.lounge.name", Category = RoomCategory.Commercial,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 630000, BaseUpkeep = 14000, BaseRent = 50000,
                    JobSlots = 4, VisitorCapacity = 16, SpendPerVisit = 1500, ExpectedVisitsPerDay = 30,
                    VisitPurpose = TripPurpose.ToLeisure, ShopKind = ShopKind.Leisure, InteriorStyles = 4, OpenHour = 12, CloseHour = 24,
                    GoodsPerVisit = 0.5f, StockCapacity = 60f, SpoilPerDay = 0.02f, WasteCapacity = 30f,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.9f, Radius = 8f, Hours = NuisanceHours.Night } },
                    ServiceNeed = Needs(1f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.3f,
                },
                // More shops (Formulas.md 88). The market hall is the provisions shop grown large. The outfitter and the bookshop sell
                // general goods, which do not spoil and which no room in the tower grows, so their shelves always fill through the docks.
                new RoomDef
                {
                    Id = MarketHall, PowerDemand = 6f, WaterDemand = 3f, DisplayNameKey = "room.market_hall.name", Category = RoomCategory.Commercial,
                    Width = 8, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1100000, BaseUpkeep = 24000, BaseRent = 100000,
                    JobSlots = 8, VisitorCapacity = 30, SpendPerVisit = 1000, ExpectedVisitsPerDay = 110,
                    VisitPurpose = TripPurpose.ToShop, ShopKind = ShopKind.Provisions, OpenHour = 7, CloseHour = 21,
                    GoodsPerVisit = 2f, StockCapacity = 600f, SpoilPerDay = 0.04f, WasteCapacity = 300f, StockKind = GoodsKind.Food,
                    Emitters = new List<EmitterDef>
                    {
                        new EmitterDef { Kind = NuisanceKind.Crowd, Strength = 0.5f, Radius = 6f, Hours = NuisanceHours.Day },
                        new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.3f, Radius = 4f },
                    },
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 3f, QuietWeight = 0.3f,
                },
                new RoomDef
                {
                    // Everyday goods that are not food: few customers, each spending much more than at the provisions shop.
                    Id = Outfitter, PowerDemand = 3f, WaterDemand = 1f, DisplayNameKey = "room.shop_outfitter.name", Category = RoomCategory.Commercial,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 520000, BaseUpkeep = 12000, BaseRent = 54000,
                    JobSlots = 3, VisitorCapacity = 10, SpendPerVisit = 2400, ExpectedVisitsPerDay = 22,
                    VisitPurpose = TripPurpose.ToShop, ShopKind = ShopKind.Provisions, OpenHour = 9, CloseHour = 21,
                    GoodsPerVisit = 1f, StockCapacity = 80f, WasteCapacity = 40f, StockKind = GoodsKind.General,
                    ServiceNeed = Needs(1f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.5f,
                },
                new RoomDef
                {
                    // Leisure spending in a room people shop at: quiet enough to sit among homes, and outside visitors come to it too.
                    Id = Bookshop, PowerDemand = 2f, WaterDemand = 1f, DisplayNameKey = "room.shop_books.name", Category = RoomCategory.Commercial,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 400000, BaseUpkeep = 9000, BaseRent = 40000,
                    JobSlots = 2, VisitorCapacity = 8, SpendPerVisit = 1300, ExpectedVisitsPerDay = 30,
                    VisitPurpose = TripPurpose.ToShop, ShopKind = ShopKind.Leisure, OpenHour = 9, CloseHour = 21,
                    GoodsPerVisit = 0.5f, StockCapacity = 60f, WasteCapacity = 30f, StockKind = GoodsKind.General,
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 1.5f, QuietWeight = 1f,
                },
                // Evening venues (Formulas.md 87): larger rooms of the kinds the food counter and the lounge already are. They take the
                // spending a growing tower's small shops cannot, and each has its own hours and its own trouble for the neighbours.
                new RoomDef
                {
                    Id = Restaurant, PowerDemand = 5f, WaterDemand = 5f, DisplayNameKey = "room.restaurant.name", Category = RoomCategory.Commercial,
                    Width = 6, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 900000, BaseUpkeep = 22000, BaseRent = 90000,
                    JobSlots = 8, VisitorCapacity = 28, SpendPerVisit = 2400, ExpectedVisitsPerDay = 45,
                    VisitPurpose = TripPurpose.ToFood, ShopKind = ShopKind.Meals, OpenHour = 11, CloseHour = 23,
                    GoodsPerVisit = 1.5f, StockCapacity = 200f, SpoilPerDay = 0.1f, WasteCapacity = 100f, StockKind = GoodsKind.Food,
                    Emitters = new List<EmitterDef>
                    {
                        new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.5f, Radius = 6f },
                        new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.4f, Radius = 5f },
                    },
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.5f,
                },
                new RoomDef
                {
                    // Open from the evening until two in the morning, and the loudest tenant there is at night.
                    Id = Club, PowerDemand = 8f, WaterDemand = 3f, DisplayNameKey = "room.club.name", Category = RoomCategory.Commercial,
                    Width = 8, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 1400000, BaseUpkeep = 30000, BaseRent = 110000,
                    JobSlots = 8, VisitorCapacity = 48, SpendPerVisit = 2000, ExpectedVisitsPerDay = 65,
                    VisitPurpose = TripPurpose.ToLeisure, ShopKind = ShopKind.Leisure, OpenHour = 18, CloseHour = 2,
                    GoodsPerVisit = 0.5f, StockCapacity = 120f, SpoilPerDay = 0.02f, WasteCapacity = 60f,
                    Emitters = new List<EmitterDef>
                    {
                        new EmitterDef { Kind = NuisanceKind.Noise, Strength = 1f, Radius = 10f, Hours = NuisanceHours.Night },
                        new EmitterDef { Kind = NuisanceKind.Vibration, Strength = 0.5f, Radius = 5f, Hours = NuisanceHours.Night },
                    },
                    ServiceNeed = Needs(1f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.2f,
                },
                new RoomDef
                {
                    // Open early and all day, sells nothing off a shelf, and the floor shakes a little under the weights.
                    Id = Gym, PowerDemand = 4f, WaterDemand = 4f, DisplayNameKey = "room.gym.name", Category = RoomCategory.Commercial,
                    Width = 5, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 700000, BaseUpkeep = 15000, BaseRent = 62000,
                    JobSlots = 3, VisitorCapacity = 20, SpendPerVisit = 1100, ExpectedVisitsPerDay = 45,
                    VisitPurpose = TripPurpose.ToLeisure, ShopKind = ShopKind.Leisure, OpenHour = 6, CloseHour = 22,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Vibration, Strength = 0.4f, Radius = 4f, Hours = NuisanceHours.Day } },
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.5f,
                },
                new RoomDef
                {
                    // The largest tenant room: a hall that fills for a show and empties all at once, so it wants an elevator close by.
                    Id = Theatre, PowerDemand = 8f, WaterDemand = 2f, DisplayNameKey = "room.theatre.name", Category = RoomCategory.Commercial,
                    Width = 10, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 2400000, BaseUpkeep = 35000, BaseRent = 130000,
                    JobSlots = 6, VisitorCapacity = 60, SpendPerVisit = 2200, ExpectedVisitsPerDay = 75,
                    VisitPurpose = TripPurpose.ToLeisure, ShopKind = ShopKind.Leisure, OpenHour = 13, CloseHour = 24,
                    Emitters = new List<EmitterDef> { new EmitterDef { Kind = NuisanceKind.Crowd, Strength = 0.6f, Radius = 6f } },
                    ServiceNeed = Needs(1f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 3f, QuietWeight = 0.3f,
                },
                SectorOffice(Construction, "room.office_construction", SectorKind.Construction, SectorKind.CivilEngineering, 14000, 4500, 500, 700, 1900, 0f, 0.4f),
                SectorOffice(CivilEngineering, "room.office_civil_engineering", SectorKind.CivilEngineering, SectorKind.Software, 14500, 5000, 500, 600, 1700, 1.5f, 0.15f),
                UsesData(SectorOffice(SoftwareSystems, "room.office_software", SectorKind.Software, SectorKind.None, 15000, 5500, 1500, 0, 0, 1.5f, 0.08f, LevyKind.Subscriptions), 1f),
                SystemsOperations(),
                RepairOffice(),
                // Finance (Formulas.md 72): three tenants that buy software and sell nothing to other tenants. Fewer jobs than an office, each worth more.
                Bank(UsesData(Finance(BankBranch, "room.bank_branch", 10, 60000, 900000, 18000, 6500, 2000, 0.2f), 1f), 30000000, 20f),
                Broker(UsesData(Finance(Brokerage, "room.brokerage", 8, 70000, 1000000, 26000, 9000, 3000, 0.4f), 1f), 0.07f, 3, 100000000),
                Manager(UsesData(Finance(InvestmentHouse, "room.investment_house", 6, 80000, 1200000, 40000, 14000, 4000, 0.35f), 1f), 3),
                UsesData(SectorOffice(Marketing, "room.office_marketing", SectorKind.Marketing, SectorKind.Software, 13500, 4500, 800, 500, 1500, 1.5f, 0.45f), 0.5f),
                UsesData(Researching(SectorOffice(Laboratory, "room.lab", SectorKind.Laboratory, SectorKind.Software, 16500, 6000, 1500, 600, 1700, 1.5f, 0.1f), 1f), 0.5f),
                Maker(SectorOffice(MedicalDevices, "room.office_medical_devices", SectorKind.MedicalDevices, SectorKind.Laboratory, 16500, 5500, 1000, 900, 2400, 0f, 0.05f, LevyKind.Goods), GoodsKind.Devices, 3f, 120f, 6, 1f, 80f),
                // Vehicles (Formulas.md 44): three units of parts in, one vehicle out, all exported; a vehicle earns the tower four times a device's handling fee.
                SecondInput(Maker(SectorOffice(Automotive, "room.office_automotive", SectorKind.Automotive, SectorKind.Marketing, 15500, 5000, 1200, 700, 2000, 0f, 0.45f, LevyKind.Goods), GoodsKind.Vehicles, 1f, 60f, 4, 3f, 120f, 4f), GoodsKind.General, 0.25f, 40f),
                new RoomDef
                {
                    Id = Apartment, PowerDemand = 2f, WaterDemand = 3f, DisplayNameKey = "room.apartment_small.name", Category = RoomCategory.Residential,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 350000, BaseUpkeep = 7000, BaseRent = 38000,
                    CohortArchetypeId = Resident, OccupantCapacity = 3, InteriorStyles = 6,
                    Sensitivity = Sens(1f, 0.5f, 0.5f, 0.5f), AccessWeight = 1f, QuietWeight = 2f, HeightWeight = 1f, MaxTenantTier = 3,
                    ServiceNeed = Needs(1f, 1f, 0.5f), ServiceWeight = 1.5f, AmenityWeight = 1f,
                },
                // Homes built for one type of worker (Formulas.md 58), plainest to finest. The apartment above stays the mixed home.
                new RoomDef
                {
                    Id = CrewQuarters, PowerDemand = 2f, WaterDemand = 3f, DisplayNameKey = "room.crew_quarters.name", Category = RoomCategory.Residential,
                    Width = 2, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 200000, BaseUpkeep = 4500, BaseRent = 21000,
                    CohortArchetypeId = Resident, OccupantCapacity = 3, InteriorStyles = 6, HousesType = WorkerType.Trades, HousesShare = 0.8f, DistancePatience = 1.5f,
                    Sensitivity = Sens(0.5f, 0.5f, 0.25f, 0.25f), AccessWeight = 2f, QuietWeight = 1f, HeightWeight = 0f, MaxTenantTier = 2,
                    ServiceNeed = Needs(1f, 1f, 0.5f), ServiceWeight = 1f, AmenityWeight = 0.5f,
                },
                new RoomDef
                {
                    Id = Studio, PowerDemand = 2f, WaterDemand = 3f, DisplayNameKey = "room.technician_studio.name", Category = RoomCategory.Residential,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 340000, BaseUpkeep = 7000, BaseRent = 34000,
                    CohortArchetypeId = Resident, OccupantCapacity = 3, InteriorStyles = 6, HousesType = WorkerType.Technical, HousesShare = 0.7f, DistancePatience = 1.1f,
                    Sensitivity = Sens(0.75f, 0.5f, 0.5f, 0.5f), AccessWeight = 1.5f, QuietWeight = 1.5f, HeightWeight = 0.5f, MaxTenantTier = 3,
                    ServiceNeed = Needs(1f, 1f, 0.5f), ServiceWeight = 1.5f, AmenityWeight = 1f,
                },
                new RoomDef
                {
                    Id = Suite, PowerDemand = 3f, WaterDemand = 4f, DisplayNameKey = "room.professional_suite.name", Category = RoomCategory.Residential,
                    Width = 4, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 560000, BaseUpkeep = 11000, BaseRent = 60000,
                    CohortArchetypeId = Resident, OccupantCapacity = 4, InteriorStyles = 6, HousesType = WorkerType.Professional, HousesShare = 0.7f, DistancePatience = 1.2f,
                    Sensitivity = Sens(1f, 0.75f, 0.5f, 0.5f), AccessWeight = 1.5f, QuietWeight = 2f, HeightWeight = 1.5f, MaxTenantTier = 3,
                    ServiceNeed = Needs(1f, 1f, 0.5f), ServiceWeight = 1.5f, AmenityWeight = 1.5f,
                },
                new RoomDef
                {
                    Id = Residence, PowerDemand = 4f, WaterDemand = 4f, DisplayNameKey = "room.research_residence.name", Category = RoomCategory.Residential,
                    Width = 5, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 800000, BaseUpkeep = 15000, BaseRent = 80000,
                    CohortArchetypeId = Resident, OccupantCapacity = 5, InteriorStyles = 6, HousesType = WorkerType.Research, HousesShare = 0.6f,
                    Sensitivity = Sens(1.5f, 1f, 0.75f, 0.5f), AccessWeight = 0.5f, QuietWeight = 3f, HeightWeight = 2f, MaxTenantTier = 3,
                    ServiceNeed = Needs(1f, 1f, 0.5f), ServiceWeight = 2f, AmenityWeight = 1.5f,
                },
                new RoomDef
                {
                    Id = FoodCounter, PowerDemand = 3f, WaterDemand = 3f, DisplayNameKey = "room.food_counter.name", Category = RoomCategory.Commercial,
                    Width = 3, Depth = 1, Doors = new List<DoorDef>(south),
                    BuildCost = 420000, BaseUpkeep = 11000, BaseRent = 45000,
                    JobSlots = 4, VisitorCapacity = 12, SpendPerVisit = 1200, ExpectedVisitsPerDay = 40,
                    VisitPurpose = TripPurpose.ToFood, ShopKind = ShopKind.Meals, InteriorStyles = 4, OpenHour = 10, CloseHour = 22,
                    GoodsPerVisit = 1f, StockCapacity = 120f, SpoilPerDay = 0.1f, WasteCapacity = 60f, StockKind = GoodsKind.Food,
                    Emitters = new List<EmitterDef>
                    {
                        new EmitterDef { Kind = NuisanceKind.Noise, Strength = 0.8f, Radius = 8f },
                        new EmitterDef { Kind = NuisanceKind.Odour, Strength = 0.5f, Radius = 5f },
                    },
                    ServiceNeed = Needs(0.5f, 0f, 1f), ServiceWeight = 0.5f,
                    AccessWeight = 2f, QuietWeight = 0.5f,
                },
            };
            foreach (RoomDef r in rooms) { string unlock; if (GatedBy.TryGetValue(r.Id, out unlock)) r.UnlockId = unlock; }
            return rooms;
        }

        public static List<TransportDef> Transports()
        {
            var transports = new List<TransportDef>
            {
                new TransportDef
                {
                    Id = Stairs, DisplayNameKey = "transport.stairs.name", Kind = TransportKind.Stairs,
                    Width = 1, MinFloorsSpanned = 1, MaxFloorsSpanned = 1, FlowPerTick = 6, TicksPerFloor = 2f, ComfortFloors = 2,
                    BuildCostBase = 300000, BuildCostPerFloor = 100000, UpkeepBase = 2000, UpkeepPerFloor = 500,
                },
                new TransportDef
                {
                    // Moving stairs, two cells wide: twice the flow of a flight of stairs at half the time, and people ride twice as
                    // many flights before it tires them. Four times the price to build and to keep running, used or not.
                    Id = Escalator, DisplayNameKey = "transport.escalator.name", Kind = TransportKind.Stairs,
                    Width = 2, MinFloorsSpanned = 1, MaxFloorsSpanned = 1, FlowPerTick = 12, TicksPerFloor = 1f, ComfortFloors = 4,
                    BuildCostBase = 1200000, BuildCostPerFloor = 400000, UpkeepBase = 8000, UpkeepPerFloor = 2000,
                },
                new TransportDef
                {
                    Id = Elevator, PowerPerCar = 5f, DisplayNameKey = "transport.elevator_standard.name", Kind = TransportKind.Elevator,
                    Width = 1, MaxFloorsSpanned = 30, MaxCars = 5, CarCapacity = 20, FloorsPerTick = 2f, StopTicks = 0.5f,
                    BuildCostBase = 2000000, BuildCostPerFloor = 300000, BuildCostPerCar = 1000000,
                    UpkeepBase = 20000, UpkeepPerFloor = 2000, UpkeepPerCar = 10000,
                },
                new TransportDef
                {
                    // Goods only: porters ride it and people cannot. Smaller, slower and cheaper than a passenger shaft.
                    Id = ServiceElevator, PowerPerCar = 4f, DisplayNameKey = "transport.elevator_service.name", Kind = TransportKind.Elevator, ServiceOnly = true,
                    Width = 1, MaxFloorsSpanned = 30, MaxCars = 2, CarCapacity = 12, FloorsPerTick = 1.5f, StopTicks = 0.75f,
                    BuildCostBase = 1200000, BuildCostPerFloor = 200000, BuildCostPerCar = 600000,
                    UpkeepBase = 12000, UpkeepPerFloor = 1500, UpkeepPerCar = 6000,
                },
                new TransportDef
                {
                    // Goods only, for a tower with many shops: two cells wide, cars that take a whole dock's hour of carts, slow, and dear to run.
                    Id = FreightElevator, PowerPerCar = 9f, DisplayNameKey = "transport.elevator_freight.name", Kind = TransportKind.Elevator, ServiceOnly = true,
                    Width = 2, MaxFloorsSpanned = 30, MaxCars = 2, CarCapacity = 36, FloorsPerTick = 1.2f, StopTicks = 1f,
                    BuildCostBase = 2400000, BuildCostPerFloor = 320000, BuildCostPerCar = 1100000,
                    UpkeepBase = 26000, UpkeepPerFloor = 2500, UpkeepPerCar = 11000,
                },
                new TransportDef
                {
                    // The trunk of a tall tower: stops at the ground, every 30th floor and floor 100. Held for research (M4);
                    // about three times the price of a standard shaft, a maintenance debt trap if built early.
                    Id = ExpressElevator, PowerPerCar = 10f, DisplayNameKey = "transport.elevator_express.name", Kind = TransportKind.Elevator,
                    Width = 1, MaxFloorsSpanned = 100, MaxCars = 4, CarCapacity = 50, FloorsPerTick = 4f, StopTicks = 0.75f,
                    StopEvery = 30, ExtraStops = new List<int> { 100 }, UnlockId = Game.Simulation.Core.Unlocks.ExpressElevator,
                    BuildCostBase = 6000000, BuildCostPerFloor = 900000, BuildCostPerCar = 3000000,
                    UpkeepBase = 60000, UpkeepPerFloor = 6000, UpkeepPerCar = 30000,
                },
            };
            foreach (TransportDef t in transports) { string unlock; if (GatedBy.TryGetValue(t.Id, out unlock)) t.UnlockId = unlock; }
            return transports;
        }

        private static ScheduleCurveDef Curve(TripPurpose purpose, DayType dayType, params float[] hourAndRate)
        {
            var curve = new ScheduleCurveDef { Purpose = purpose, DayType = dayType };
            for (int i = 0; i + 1 < hourAndRate.Length; i += 2) curve.HourlyRate[(int)hourAndRate[i]] = hourAndRate[i + 1];
            return curve;
        }

        public static List<CohortArchetypeDef> Cohorts()
        {
            return new List<CohortArchetypeDef>
            {
                new CohortArchetypeDef
                {
                    Id = Resident, Role = CohortRole.Resident, WorkersPerOccupant = 0.6f,
                    ComfortTripTicks = 30, MaxTripTicks = 75, PatienceTicks = 15,
                    Schedules = new List<ScheduleCurveDef>
                    {
                        Curve(TripPurpose.ToWork, DayType.WorkDay, 6, 0.15f, 7, 0.45f, 8, 0.5f, 9, 0.3f),
                        Curve(TripPurpose.ToHome, DayType.WorkDay, 16, 0.2f, 17, 0.5f, 18, 0.6f, 19, 0.5f, 20, 0.5f, 21, 0.5f, 22, 0.5f, 23, 0.5f),
                        Curve(TripPurpose.ToFood, DayType.WorkDay, 19, 0.1f, 20, 0.1f),
                        Curve(TripPurpose.ToWork, DayType.RestDay, 10, 0.1f, 11, 0.1f),
                        Curve(TripPurpose.ToHome, DayType.RestDay, 14, 0.3f, 15, 0.4f, 16, 0.5f, 17, 0.5f, 18, 0.5f, 19, 0.5f, 20, 0.5f, 21, 0.5f, 22, 0.5f, 23, 0.5f),
                        Curve(TripPurpose.ToFood, DayType.RestDay, 12, 0.15f, 13, 0.1f, 18, 0.15f, 19, 0.1f),
                        Curve(TripPurpose.ToLeisure, DayType.WorkDay, 7, 0.02f, 18, 0.04f, 19, 0.04f, 20, 0.04f, 21, 0.04f),
                        Curve(TripPurpose.ToLeisure, DayType.RestDay, 10, 0.08f, 11, 0.08f, 14, 0.1f, 15, 0.1f, 16, 0.08f, 20, 0.08f, 21, 0.08f, 22, 0.06f),
                        Curve(TripPurpose.ToShop, DayType.WorkDay, 17, 0.05f, 18, 0.08f, 20, 0.05f),
                        Curve(TripPurpose.ToShop, DayType.RestDay, 9, 0.08f, 10, 0.1f, 11, 0.08f, 15, 0.06f, 16, 0.06f),
                    },
                },
                new CohortArchetypeDef
                {
                    Id = OfficeWorker, Role = CohortRole.Worker, WorkersPerOccupant = 1f,
                    ComfortTripTicks = 30, MaxTripTicks = 75, PatienceTicks = 15,
                    Schedules = new List<ScheduleCurveDef>
                    {
                        Curve(TripPurpose.ToWork, DayType.WorkDay, 7, 0.3f, 8, 0.7f, 9, 0.8f, 10, 0.8f, 11, 0.5f),
                        Curve(TripPurpose.ToHome, DayType.WorkDay, 16, 0.2f, 17, 0.6f, 18, 0.8f, 19, 0.9f, 20, 0.9f, 21, 0.9f, 22, 0.9f, 23, 0.9f),
                        Curve(TripPurpose.ToFood, DayType.WorkDay, 12, 0.3f, 13, 0.2f),
                        Curve(TripPurpose.ToLeisure, DayType.WorkDay, 13, 0.05f, 14, 0.05f),
                    },
                },
            };
        }

        private static float[] VisitorHours(params float[] hourAndShare)
        {
            var share = new float[24];
            for (int i = 0; i + 1 < hourAndShare.Length; i += 2) share[(int)hourAndShare[i]] = hourAndShare[i + 1];
            return share;
        }

        public static BalanceDef Balance()
        {
            return new BalanceDef
            {
                StartHour = 6, DaysPerWeek = 7, WorkDaysPerWeek = 5, DailyTickOfDay = 180,

                BatchMergeTicks = 5, MaxBatchSize = 40, ShopTripScale = 20f, VisitTicks = 30,

                WalkCellsPerTick = 2f, BoardTicksPerPerson = 0.05f, StopsPerRiderFactor = 0.5f,
                WaitEmaTau = 30f, WaitStaleTicks = 20, GiveUpFactor = 2.5f, QueueOverflowPeople = 60,

                SkyLobbyEveryFloors = 15, ScheduledCarUpkeepShare = 0.05f, ScheduledUpkeepShareMax = 0.25f, UpPeakLoadShare = 0.8f, UpPeakDwellTicks = 4,
                MaxStairFlights = 3, ScheduleScatterTicks = 60, SleepStartHour = 23, SleepEndHour = 6,
                VisitorBasePerDay = 12f, VisitorsPerResidentWorkDay = 0.05f, VisitorsPerResidentRestDay = 0.25f,
                VisitorsPerWorkerWorkDay = 0.06f, VisitorsPerWorkerRestDay = 0.01f,
                VisitorVarietyBonus = 0.35f, VisitorConnectionBonus = 0.25f, VisitorPatienceTicks = 40,
                VisitorHourlyShare = VisitorHours(11, 0.10f, 12, 0.22f, 13, 0.18f, 14, 0.06f, 17, 0.08f, 18, 0.16f, 19, 0.14f, 20, 0.06f),

                TransferPenalty = 3f, RouteSwitchMargin = 0.15f, RouteRefreshTicks = 15, ExpectedStopsPerFloor = 0.25f,

                SatisfactionCadenceTicks = 60, TripFailWeight = 2f, TripStatsTauDays = 2f, SatTauDown = 1.5f, SatTauUp = 3f,
                SatWeightTrip = 4f, SatWeightRent = 1f, SatWeightStaff = 1f, SatWeightCustomer = 2f,
                MoveOutThreshold = 0.45f, RecoverThreshold = 0.6f, MoveOutGraceDays = 5f, GrievanceRecoveryPerDay = 0.5f,
                WarningShare = 0.3f, MoveInRatePerDay = 6f, MoveInDesirabilityFloor = 0.2f, NewTenantSatisfaction = 0.6f,
                RelistDays = 5, RelistRateFactor = 0.3f, DefaultDesirability = 0.5f,
                FloorDistanceWeight_Noise = 3f, FloorDistanceWeight_Odour = 2f, FloorDistanceWeight_Vibration = 4f, FloorDistanceWeight_Crowd = 6f, HeightFullFloor = 80f, AccessGoodTicks = 5f, AccessBadTicks = 40f,
                DesirabilityTauDays = 3f, SatWeightQuiet = 6f, ReachSoftStart = 0.6f,
                WearPerDay = 0.003f, WearUsageFactor = 1f, MaintenanceRepairPerDay = 0.009f, WearUpkeepFactor = 2f, WearNuisanceStart = 0.4f, WearQuietPenalty = 0.5f,
                BreakdownBasePerDay = 0.003f, BreakdownWearGain = 6f, BreakdownWorkMin = 0.5f, BreakdownWorkMax = 3f, BreakdownWearStart = 0.1f, BreakdownWearFull = 0.3f, BayRepairPerDay = 3f, TechRepairPerRoomDay = 2f,
                OutsideRepairPerDay = 1f, OutsideCallDays = 1, RepairFeePerWork = 8000, OutsideFeeMult = 3f, RepairWearRelief = 0.15f, SatWeightFault = 4f,
                NoiseBearable = 0.45f, NoiseUnbearable = 0.55f, NoiseWorstGain = 2f, MindDay_Home = 0.5f, MindNight_Home = 1f, MindDay_Work = 1f, MindNight_Work = 0.1f,
                IncidentStartDay = 5, IncidentMedicalPerPersonDay = 0.0003f, IncidentFirePerDay = 0.001f, IncidentFireWearGain = 8f, IncidentTheftPerVisit = 0.0002f,
                IncidentCost_Medical = 30000, IncidentCost_Fire = 150000, IncidentCost_Theft = 40000, IncidentCoveredCostShare = 0.15f, IncidentFireWear = 0.1f,
                IncidentHurtMax = 0.6f, IncidentMemoryDays = 4f, SatWeightIncident = 3f,
                ElevatorBreakdownPerDay = 0.002f, ElevatorBreakdownWearGain = 6f, ElevatorWearPerDay = 0.003f, ElevatorWearUsageFactor = 1f, ElevatorBusyRidersPerCar = 120f, FaultSpeedShare = 0.35f, ElevatorServiceFloorTicks = 4f,
                TierUp_1 = 0.7f, TierUp_2 = 0.85f, TierDown_2 = 0.62f, TierDown_3 = 0.78f, TierDwellDays = 10,
                TierRentMult_1 = 1f, TierRentMult_2 = 1.4f, TierRentMult_3 = 2f,
                TierSpendMult_1 = 1f, TierSpendMult_2 = 1.4f, TierSpendMult_3 = 2f,
                TierExpectationMult_1 = 1f, TierExpectationMult_2 = 1.3f, TierExpectationMult_3 = 1.7f,
                TierEntryShare_2 = 0.5f, TierEntryShare_3 = 0.4f, TierDemandGain = 0.5f,

                aR1 = 1.2f, aR2 = 0.8f, aR3 = 1f, aW1 = 1.2f, aW2 = 0.8f, aW3 = 1f, aC1 = 1.5f, aC2 = 0.6f, aC3 = 0.8f, SpendingPerOccupantPerDay = 500f, CommutePeakHours = 3f, UnemployedSpendShare = 0.4f,
                MinHeadcountShare = 0.5f, HireStepPerDay = 0.1f, FireStepPerDay = 0.05f, MarginHireLow = 0.05f, MarginHireHigh = 0.15f, MarginFireHigh = 0.02f, MarginFireLow = -0.1f, LossGraceDays = 10f, LossTrendDays = 4f, LossRecoveryPerDay = 0.5f, LossVacancyDays = 5f, MarginNeutral = 0.08f, aW4 = 0.8f, LevyDefaultRate = 0.05f, LevyRateMax = 0.3f, LevyFree = 0.05f, LevyMax = 0.25f, aC4 = 1f, InputReachTicks = 220f, ClusterBonus = 0.1f, ClusterFullStaff = 24f,
                CycleLongDays = 56f, CycleShortDays = 17f, CycleQuietDays = 7f, CycleRampDays = 14f, CycleAmplitudeMax = 0.8f, JobCycleGain = 0.4f, SlackCycleGain = 0.3f, OutsidePriceCycleGain = 0.25f, ForecastDays = 7, ForecastErrorPerDay = 0.03f,
                SpendShare_Meals = 0.45f, SpendShare_Provisions = 0.27f, SpendShare_Leisure = 0.18f, SatWeightVariety = 1f, SpendCycleGain = 0.2f, CartLoad = 20f, ReorderShare = 0.5f, LowStockShare = 0.25f, FreightPassengerCarPenaltyTicks = 40f,
                MainsPower = 450f, MainsWater = 260f, UtilityBufferHours = 6f, PowerMinSpeedShare = 0.5f, SatWeightUtility = 8f, FeeShare_Maintenance = 0.04f, FeeShare_Security = 0.04f, SatWeightFee = 1f, FeeLoadFull = 0.08f, FeeDispleasure = 0.5f, ParkingFeeDeterrent = 0.15f, UtilityGrantHeadroom = 0.1f, MainsReachFloors = 20, BandBlendFloors = 5, OutOfBandShare = 0.5f,
                GoodsOutsidePrice = 250, GoodsInsidePrice = 225, WastePerUnit = 0.5f, DirtyStartShare = 0.5f, DirtyFullShare = 1.5f, DirtyMaxPenalty = 0.6f, WasteDisposalFee = 200, SpendShare_Health = 0.1f, DevicesOutsidePrice = 600, DevicesInsidePrice = 400, ClinicNoDevicesShare = 0.6f, ExportAboveShare = 0.5f, ExportFeePerUnit = 150, ExportCycleGain = 0.5f, FullShelfStartShare = 0.8f, HaltedRevenueShare = 0.5f,
                OutsideSkillShare_Trades = 0.3f, OutsideSkillShare_Technical = 0.2f, OutsideSkillShare_Professional = 0.2f, OutsideSkillShare_Research = 0.05f,
                HomeSkillShare_Trades_1 = 0.45f, HomeSkillShare_Trades_2 = 0.2f, HomeSkillShare_Trades_3 = 0.05f,
                HomeSkillShare_Technical_1 = 0.2f, HomeSkillShare_Technical_2 = 0.3f, HomeSkillShare_Technical_3 = 0.2f,
                HomeSkillShare_Professional_1 = 0.1f, HomeSkillShare_Professional_2 = 0.3f, HomeSkillShare_Professional_3 = 0.45f,
                HomeSkillShare_Research_1 = 0.01f, HomeSkillShare_Research_2 = 0.05f, HomeSkillShare_Research_3 = 0.2f,
                // Where each type prefers to live (Formulas.md 58), by ResidentWant: quiet, height, way out, low rent, near work, clinic, garden, shops, leisure. Each row adds up to 1.
                ResidentWants_Trades = new[] { 0f, 0f, 0.2f, 0.3f, 0.25f, 0.05f, 0f, 0.1f, 0.1f },
                ResidentWants_Technical = new[] { 0.1f, 0f, 0.1f, 0.15f, 0.35f, 0.05f, 0.05f, 0.1f, 0.1f },
                ResidentWants_Professional = new[] { 0.1f, 0.1f, 0.15f, 0f, 0.25f, 0.05f, 0.05f, 0.15f, 0.15f },
                ResidentWants_Research = new[] { 0.25f, 0.15f, 0f, 0f, 0.3f, 0.1f, 0.1f, 0.05f, 0.05f },
                ResidentReach_Trades = 45f, ResidentReach_Technical = 18f, ResidentReach_Professional = 24f, ResidentReach_Research = 12f, ResidentReachSoftStart = 0.25f,
                ResidentFitLow = 0.5f, ResidentFitHigh = 1.25f, RentCheapPerHead = 6000f, RentDearPerHead = 24000f,
                NearWorkRentPremium = 0.15f, LocalStaffBonus = 0.2f, LocalStaffFullShare = 0.25f, ClusterMixedHomeShare = 0.25f,
                TypedHomeTierShare_1 = 0.6f, TypedHomeTierShare_2 = 0.8f, TypedHomeTierShare_3 = 1f,
                UnskilledOutput = 0.5f, PartsOutsidePrice = 100, PartsInsidePrice = 80, VehiclesOutsidePrice = 900, VehiclesInsidePrice = 700, FleetShortShare = 0.5f, CycleTurnDeadband = 0.05f,
                CateringOutsidePerStaff = 300, CateringInsidePerStaff = 240, DataOutsidePerLink = 400, DataInsidePerLink = 300, OpsLinkGainMax = 0.5f,
                FocusBonusMax = 0.2f, FocusRampDays = 30, FocusLinkedShare = 0.5f, FocusOtherCut = 0.25f, FocusRentPremium = 0.2f,
                FreeTransitPoolGain = 0.25f, RecyclingCostPerRoom = 60, RecyclingWasteCut = 0.4f,
                TrainingCostPerWorker = 500, TrainingSkillGain = 0.5f, RentControlCut = 0.08f, RentControlDemand = 0.2f,
                DebtLimitBase = 3000000, DebtLimitPerCell = 10000, InsolvencyGraceDays = 7, SolvencyRecoverBalance = 500000,
                ReceivershipSpendPerDay = 700000, ReceivershipTermDays = 30, LoanInterestPerDay = 0.004f, LoanInterestStep = 0.5f,
                SandboxFundsLean = 0.6f, SandboxFundsGenerous = 1.75f, SandboxCycleCalm = 0.5f, SandboxCycleStormy = 1.5f,
                ArtDriftPerDay = 0.0002f, LuxuryFadePerDay = 0.0003f, ArtCycleBeta = 0.04f, LuxuryCycleBeta = 0.05f, ArtWander = 0.08f, LuxuryWander = 0.05f,
                ArtCarryPerDay = 0.0005f, LuxuryCarryPerDay = 0.0004f, DealerSpread = 0.1f, DealerLotsPerDay = 3,
                HoldingWaveDaysA = 23f, HoldingWaveDaysB = 41f, HoldingWaveDaysC = 97f,
                PreciousCycleBeta = 0.05f, PreciousWander = 0.06f, PreciousCarryPerDay = 0.0003f, UnguardedCarry = 1f, CollateralShare = 0.5f,
                ValuationDays = 60f, ValuationTauDays = 56f, FundFloorPerJob = 500f, StakeCapOutside = 0.1f, StakeCapManaged = 0.3f, CommissionDiscount = 0.95f, CommissionMinStaff = 36f, CommissionCostShare = 0.7f,
                RackPrice = 6000000, RackResaleShare = 0.5f, RackAgeingPerDay = 0.004f, ComputePerStaff = 0.05f, ComputeInsidePrice = 30000, ComputeOutsidePrice = 12000,
                ComputeCycleGain = 0.1f, ComputeResearchGain = 0.2f, RackPrestige = 2f, TrainGain = 0.05f, TrainBaseCost = 500f, TrainCostGrowth = 1.5f, FundSpreadManaged = 0.03f, StakeStepPerDay = 0.02f, FundSpreadOutside = 0.08f, DividendDuty = 0.25f, BackedGraceDays = 7, BackedDecayPerDay = 0.1f,
                BondCoupon = 0.0003f, CreditInterestPerDay = 0.001f, WorkingCapitalRelief = 0.5f,
                StandingRank1 = 25, StandingRank2 = 100, StandingRank3 = 300, StandingRank4 = 800, StandingRank5 = 1600,
                OutsidePullBase_R = 0.3f, OutsidePullBase_W = 0.3f, OutsidePullBase_C = 0.1f,
                InitialDemand_R = 1f, InitialDemand_W = 1f, InitialDemand_C = 0.6f,
                OutsidePullHalfRooms = 30f, DemandTauDays = 2f,

                FairRentFloor = 0.6f, FairRentCeiling = 1.4f, RentSliderMin = 0.5f, RentSliderMax = 2f, RentToleranceMax = 1.6f,

                StartingBalance = 36000000, FloorBuildCost = 4000,
                VacantUpkeepShare = 0.4f, StructuralBase = 100f, StructuralHeightScale = 60f, StructuralExponent = 1.6f,
                CharterBase = 20000, CharterPerCell = 50f, DebtInterestPerDay = 0.002f, LedgerDetailDays = 30,
            };
        }
    }
}
