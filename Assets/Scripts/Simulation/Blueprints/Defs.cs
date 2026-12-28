using System;
using System.Collections.Generic;
using Game.Simulation.Core;

namespace Game.Simulation.Blueprints
{
    // Plain definition types (Docs/01_Architecture/DataSchemas.md section 1), with only the
    // fields milestone 1 uses. The simulation reads these and never writes to them.
    // They are [Serializable] so a blueprint asset can embed one and Unity can store it.

    public enum RoomCategory
    {
        Residential = 0,
        Commercial = 1,
        Workplace = 2,
        Entrance = 3,
        /// <summary>A room that is part of the structure, with no tenant and no rent: the sky lobby.</summary>
        Structure = 4,
    }

    /// <summary>
    /// The kinds of business income the tower levies, each with its own rate the player sets (Formulas.md 29).
    /// Sales and Services earn today; Goods and Subscriptions wait for the businesses that earn them.
    /// </summary>
    public enum LevyKind
    {
        Sales = 0,
        Goods = 1,
        Services = 2,
        Subscriptions = 3,
    }

    /// <summary>
    /// The economic sectors a business room can belong to (Formulas.md 30). A sector's rooms buy their inputs from the sector
    /// that feeds them: construction from civil engineering, civil engineering from software and systems.
    /// </summary>
    /// <summary>
    /// The kind of worker a room's jobs need (Formulas.md 50). General jobs can be done by anyone. The other four need people
    /// with that skill, who live in the tower's homes in shares that depend on the home's tier, or come in from outside.
    /// </summary>
    /// <summary>What a school or university teaches (Formulas.md 63): which skilled types it raises among the residents it reaches.</summary>
    public enum TeachLevel
    {
        None = 0,
        /// <summary>A school: trades and technical skills.</summary>
        Vocational = 1,
        /// <summary>A university: professional and research skills.</summary>
        Higher = 2,
    }

    public enum WorkerType
    {
        General = 0,
        Trades = 1,
        Technical = 2,
        Professional = 3,
        Research = 4,
    }

    public static class WorkerTypes
    {
        public const int Count = 5;
    }

    /// <summary>
    /// What the people of a worker type look for in a home (Formulas.md 58). The first four every home has a score for.
    /// Work nearby counts for every home once the tower has a workplace that needs the type. The rest are things the tower
    /// may or may not have, and count for a home only where they raise its fit.
    /// </summary>
    public enum ResidentWant
    {
        Quiet = 0,
        Height = 1,
        /// <summary>A quick way out to an entrance: lobby, garage or station.</summary>
        WayOut = 2,
        LowRent = 3,
        /// <summary>A workplace whose jobs need their type, within their reach.</summary>
        NearWork = 4,
        Clinic = 5,
        Garden = 6,
        /// <summary>A food counter or a provisions shop within their reach.</summary>
        Shops = 7,
        /// <summary>A lounge or other leisure room within their reach.</summary>
        Leisure = 8,
    }

    public static class ResidentWants
    {
        public const int Count = 9;
        /// <summary>Wants below this index count whenever the tower offers them; from it on, only where they raise the fit.</summary>
        public const int FirstOptional = 5;
    }

    public enum SectorKind
    {
        None = 0,
        Construction = 1,
        CivilEngineering = 2,
        Software = 3,
        Marketing = 4,
        Laboratory = 5,
        MedicalDevices = 6,
        Automotive = 7,
        /// <summary>Repair technicians (Formulas.md 46): a business that sells repairs to the tower.</summary>
        Repair = 8,
        /// <summary>Banks, brokerages and investment houses (Formulas.md 72): ordinary tenants that also open doors for the owner.</summary>
        Finance = 9,
    }

    public static class SectorKinds
    {
        /// <summary>None (plain offices) and the nine sectors.</summary>
        public const int Count = 10;
    }

    [Flags]
    public enum PlacementRules
    {
        None = 0,
        GroundOnly = 1,
        BelowGroundOnly = 2,
        MinFloor = 4,
        MaxFloor = 8,
        /// <summary>The room must stand at an end of its floor, with no floor beyond it on one side (a skybridge; Formulas.md 80).</summary>
        OutsideEdge = 16,
    }

    /// <summary>North is +row, East is +column.</summary>
    public enum Facing
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }

    public enum TransportKind
    {
        Stairs = 0,
        Elevator = 1,
    }

    public enum CohortRole
    {
        /// <summary>Lives in the room; work is outside the tower.</summary>
        Resident = 0,
        /// <summary>Lives outside the tower; works in the room.</summary>
        Worker = 1,
    }

    public enum TripPurpose
    {
        ToWork = 0,
        ToHome = 1,
        ToFood = 2,
        /// <summary>Going back to the cohort's room after a visit.</summary>
        Return = 3,
        /// <summary>Leaving the tower for good after a move-out.</summary>
        MoveOut = 4,
        /// <summary>Going to an amenity room for a while: a garden, a lounge. Mostly on rest days.</summary>
        ToLeisure = 5,
        /// <summary>Going to a shop for everyday goods.</summary>
        ToShop = 6,
        /// <summary>Porters taking goods from a dock to a shop, and coming back (Formulas.md 34).</summary>
        ToDeliver = 7,
    }

    /// <summary>
    /// What a shop sells (Formulas.md 32). People split their spending across the kinds; spending on a kind with no
    /// shop in the tower leaves it.
    /// </summary>
    public enum ShopKind
    {
        None = 0,
        Meals = 1,
        Provisions = 2,
        Leisure = 3,
        /// <summary>Health goods for the home (Formulas.md 43): a pharmacy sells devices to residents.</summary>
        Health = 4,
    }

    public static class ShopKinds
    {
        public const int Count = 5;
    }

    /// <summary>What kind of goods a room's shelf holds (Formulas.md 43). A shelf holds one kind; goods only move between shelves of the same kind, or in from outside.</summary>
    public enum GoodsKind
    {
        General = 0,
        /// <summary>Medical devices: made by the medical devices sector, used by clinics in care and sold to residents by pharmacies, and exported.</summary>
        Devices = 1,
        /// <summary>Parts (Formulas.md 44): brought in from outside, used up by makers. Nothing in the tower makes them.</summary>
        Parts = 2,
        /// <summary>Vehicles: made by the vehicle sector from parts, and exported.</summary>
        Vehicles = 3,
        /// <summary>Food: grown in the tower's own bay or brought in, sold by food counters and provisions shops, kept in storage rooms.</summary>
        Food = 4,
    }

    public static class GoodsKinds
    {
        public const int Count = 5;
        /// <summary>Goods the tower itself makes (the growing bay), so what a shop pays for the tower-made part comes to the tower. The other kinds are a tenant's.</summary>
        public static bool TowerOwned(GoodsKind kind) { return kind == GoodsKind.General || kind == GoodsKind.Food || kind == GoodsKind.Parts; }
    }

    /// <summary>A door on the footprint edge: the cell it is in (unrotated, relative to the origin) and the side it opens to.</summary>
    [Serializable]
    public struct DoorDef
    {
        public int Column;
        public int Row;
        public Facing Facing;
    }

    /// <summary>Kinds of nuisance a room can emit and be bothered by (Formulas.md 4).</summary>
    public enum NuisanceKind
    {
        Noise = 0,
        Odour = 1,
        Vibration = 2,
        Crowd = 3,
    }

    /// <summary>One nuisance a room gives off. Strength is the value at the emitter; it falls to zero at Radius.</summary>
    [Serializable]
    public sealed class EmitterDef
    {
        public NuisanceKind Kind;
        public float Strength;
        public float Radius;
        /// <summary>When it is heard (Formulas.md 85): at any hour, by day, or in the evening and at night.</summary>
        public NuisanceHours Hours;
    }

    /// <summary>The part of the day a nuisance is made in (Formulas.md 85).</summary>
    public enum NuisanceHours
    {
        Always = 0,
        Day = 1,
        Night = 2,
    }

    /// <summary>
    /// A fee the player can switch on or off (Formulas.md 45). Each is charged to the tenants a service reaches.
    /// A parking fee waits for a parking room; the game has none yet.
    /// </summary>
    public enum FeeKind
    {
        Maintenance = 0,
        Security = 1,
        /// <summary>A charge per person who comes in through a garage (Formulas.md 49).</summary>
        Parking = 2,
    }

    /// <summary>
    /// A policy the player can switch on or off (Formulas.md 55): each costs the tower something every day it is on and
    /// changes one thing that the formulas name. The first four are the coordinator's pick, not yet the owner's ruling.
    /// </summary>
    public enum PolicyKind
    {
        /// <summary>The tower pays commuters' fares: more people outside will come to work here, and more outside jobs are in residents' reach.</summary>
        FreeTransit = 0,
        /// <summary>Sorting and reuse: less waste from every unit of goods used.</summary>
        Recycling = 1,
        /// <summary>Courses for residents: more of them have the skills the tower's sectors need.</summary>
        TrainingGrant = 2,
        /// <summary>Homes are let below the going rent: the tower takes less rent and more people want to live here.</summary>
        RentControl = 3,
    }

    public static class PolicyKinds
    {
        public const int Count = 4;
    }

    public static class FeeKinds
    {
        public const int Count = 3;

        /// <summary>True for the fees that pay for a service and are charged to the tenants it reaches; the parking fee is charged to the people who come in through a garage.</summary>
        public static bool IsServiceFee(FeeKind kind)
        {
            return kind != FeeKind.Parking;
        }

        /// <summary>The service a fee pays for: a tenant is charged only for coverage it gets. Only for service fees.</summary>
        public static ServiceKind Service(FeeKind kind)
        {
            return kind == FeeKind.Maintenance ? ServiceKind.Maintenance : ServiceKind.Security;
        }
    }

    /// <summary>Services a facility room provides and other rooms need (Formulas.md 6).</summary>
    public enum ServiceKind
    {
        Security = 0,
        Medical = 1,
        Maintenance = 2,
    }

    public static class ServiceKinds
    {
        public const int Count = 3;
    }

    public static class NuisanceKinds
    {
        public const int Count = 4;
    }

    [Serializable]
    public sealed class RoomDef
    {
        public string Id = "";
        public string DisplayNameKey = "";
        /// <summary>The name the player reads, from the text table.</summary>
        public string Title { get { return Game.Simulation.Core.Loc.T(DisplayNameKey); } }
        public RoomCategory Category;
        public int Width = 1;
        public int Depth = 1;
        /// <summary>Above zero, the room can be built wider or narrower than Width, from MinWidth to MaxWidth cells. Cost and upkeep scale with the width.</summary>
        public int MaxWidth;
        /// <summary>How many interiors a tenant of this room may bring. One is picked at each move-in. 0 or 1: every tenant looks the same.</summary>
        public int InteriorStyles;
        /// <summary>Hours a shop keeps its lights on, before each tenant's own shift. Both 0: the room keeps no hours.</summary>
        public int OpenHour;
        public int CloseHour;
        public int MinWidth;
        /// <summary>Nuisance this room gives off (Formulas.md 4). Empty: none.</summary>
        public List<EmitterDef> Emitters = new List<EmitterDef>();
        /// <summary>How much each <see cref="NuisanceKind"/> bothers this room's tenants, indexed by kind. All zero: nothing bothers them.</summary>
        public float[] Sensitivity = new float[NuisanceKinds.Count];
        /// <summary>Weights of the desirability components (Formulas.md 5). All zero: the room keeps the default desirability.</summary>
        /// <summary>Highest tenant tier this room can reach (Formulas.md 7.5). 1 or 0: the room has no tiers.</summary>
        public int MaxTenantTier;
        /// <summary>A facility room: it provides <see cref="Service"/> to rooms within <see cref="ReachTicks"/> of route cost, up to <see cref="ServiceCapacity"/> units of need per day.</summary>
        public bool ProvidesService;
        public ServiceKind Service;
        public float ReachTicks;
        public float ServiceCapacity;
        /// <summary>
        /// Education (Formulas.md 63). A room that teaches raises, by up to <see cref="TeachGain"/>, the skilled shares of its
        /// <see cref="Teaches"/> level in homes within <see cref="ReachTicks"/>, for up to <see cref="StudentCapacity"/> working residents.
        /// </summary>
        public TeachLevel Teaches;
        public float TeachGain;
        public float StudentCapacity;
        /// <summary>What a home fully taught by this room pays on top of its rent, as a share: people pay to live by a school.</summary>
        public float TeachRentPremium;
        /// <summary>A university also lifts the research of laboratories within its reach by up to this share, for up to ResearchStaffServed of their staff.</summary>
        public float ResearchGain;
        public float ResearchStaffServed;
        /// <summary>Units of each <see cref="ServiceKind"/> this room needs per day, indexed by kind. 0: it does not need that service.</summary>
        public float[] ServiceNeed = new float[ServiceKinds.Count];
        /// <summary>Weight of service coverage in desirability (Formulas.md 5). Ignored while no service the room needs has a facility.</summary>
        public float ServiceWeight;
        /// <summary>An amenity: how much this room adds to the amenity score of rooms near it, and over how many ticks of route cost the effect fades to nothing (Formulas.md 5). Value 0: not an amenity.</summary>
        public float AmenityValue;
        public float AmenityRadius;
        /// <summary>Weight of the amenity score in desirability. Ignored while the tower has no amenity room.</summary>
        public float AmenityWeight;
        public float HeightWeight;
        public float AccessWeight;
        public float QuietWeight;
        /// <summary>The sky lobby (spec step 4): placeable only on floors that are multiples of <see cref="BalanceDef.SkyLobbyEveryFloors"/>, and it opens the next block of floors above it.</summary>
        public bool IsSkyLobby;
        public List<DoorDef> Doors = new List<DoorDef>();
        public PlacementRules PlacementRules;
        public int MinFloor;
        /// <summary>Places in the room where the owner's pieces of art, and luxury goods, are shown (Formulas.md 70).</summary>
        public int ArtSlots;
        public int LuxurySlots;
        /// <summary>Units of precious resources the room holds (Formulas.md 71).</summary>
        public int VaultUnits;
        /// <summary>
        /// A bank branch (Formulas.md 73): the credit it lets the owner draw while it is staffed, and how many businesses within
        /// its reach it can keep in working capital.
        /// </summary>
        public long CreditLine;
        public float BankClients;
        /// <summary>
        /// A brokerage (Formulas.md 74): the spread the owner pays through it while it is staffed (0 for a room that is no
        /// brokerage), the lots it adds to the day's sale, and the Seawall bonds it lets the owner hold.
        /// </summary>
        public float BrokerSpread;
        public int BrokerLots;
        public long BondCap;
        /// <summary>An investment house (Formulas.md 76): how many sector funds it manages for the owner while it is staffed. 0 for any other room.</summary>
        public int ManagedSectors;
        /// <summary>A data hall (Formulas.md 78): how many racks of compute it holds. 0 for any other room.</summary>
        public int RackSlots;
        public int MaxFloor;
        /// <summary>The most of this room a tower may hold (Formulas.md 80). 0 is no limit.</summary>
        public int MaxCount;
        public long BuildCost;
        public long BaseUpkeep;
        public bool UpkeepIsFixed;
        public long BaseRent;
        public string CohortArchetypeId = "";
        public int OccupantCapacity;
        public int JobSlots;
        public int VisitorCapacity;
        public long SpendPerVisit;
        /// <summary>Visits per day at which CustomerScore reaches 1 (Formulas.md 7.1).</summary>
        public int ExpectedVisitsPerDay;
        /// <summary>Which trip purpose this room serves as a destination, if VisitorCapacity is above zero.</summary>
        public TripPurpose VisitPurpose = TripPurpose.ToFood;
        /// <summary>Zero means use the balance default.</summary>
        public float MoveOutGraceDays;
        // EntranceSpec, used when Category is Entrance.
        public int ThroughputPerTick;
        /// <summary>What the parking fee charges for each person who comes in through this entrance (Formulas.md 49). Zero for an entrance with no parking.</summary>
        public long FeePerUse;
        /// <summary>The fare the tower keeps for each person who comes in through this entrance (Formulas.md 57). Above zero only for a transit station; the free transit policy gives it up.</summary>
        public long FarePerUse;
        /// <summary>
        /// Scheduled arrivals (Formulas.md 57): above 1, people come through this entrance only on every such tick, a whole
        /// train at a time (ThroughputPerTick × this many). 0 or 1 is a door anyone walks through at any moment.
        /// </summary>
        public int ArrivalEveryTicks;
        /// <summary>
        /// For a small craft (Formulas.md 64): with scheduled arrivals, the people one arrival carries, in place of
        /// ThroughputPerTick × ArrivalEveryTicks. An air taxi seats four. 0: a whole train, as above.
        /// </summary>
        public int ArrivalSize;
        /// <summary>People who can come or go through this entrance at one arrival, or in one tick for a door with no schedule.</summary>
        public int ArrivalBatch { get { return ArrivalEveryTicks <= 1 ? ThroughputPerTick : ArrivalSize > 0 ? ArrivalSize : ThroughputPerTick * ArrivalEveryTicks; } }
        /// <summary>
        /// How many ordinary doors this entrance counts as when the outside visitors are counted (Formulas.md 16 and 65).
        /// A skybridge opens onto a neighbouring tower's shoppers, so it counts as several. 0 reads as 1.
        /// </summary>
        public float VisitorDraw;
        public float VisitorDoors { get { return VisitorDraw > 0f ? VisitorDraw : 1f; } }
        /// <summary>The same as an average over time: people a tick.</summary>
        public float FlowPerTick { get { return ArrivalEveryTicks <= 1 ? ThroughputPerTick : (float)ArrivalBatch / ArrivalEveryTicks; } }
        /// <summary>People outside who would take a job in the tower, reached through this entrance (Formulas.md 28). A lobby is the door they use.</summary>
        public int OutsideWorkerPool;
        /// <summary>Jobs outside the tower that residents could take, reached through this entrance (Formulas.md 28).</summary>
        public int OutsideJobPool;
        /// <summary>
        /// Who rides in through this entrance (Formulas.md 64), indexed by <see cref="WorkerType"/>: the share of its outside
        /// workers who have each skill. A slot at 0, or below the balance's usual share for that skill, keeps the usual share,
        /// so this only ever adds skilled people. An air taxi deck carries professionals and researchers.
        /// </summary>
        public float[] ArrivalSkillShare = new float[WorkerTypes.Count];
        /// <summary>Business model (Formulas.md 29): what one staffed job earns the tenant, costs in wages and in supplies, per day at tier 1. Zero for rooms that are not businesses.</summary>
        public long RevenuePerStaff;
        public long WagePerStaff;
        public long SuppliesPerStaff;
        /// <summary>Which levy rate applies to this room's revenue or sales (Formulas.md 29).</summary>
        public LevyKind LevyKind;
        /// <summary>The sector this room belongs to (Formulas.md 30); None for a general office or shop.</summary>
        public SectorKind Sector;
        /// <summary>The sector this room buys its input from, if any. Per staffed job per day at tier 1 it costs InputInsidePerStaff from a supplier in the tower within reach, InputOutsidePerStaff otherwise.</summary>
        public SectorKind InputSector;
        public long InputInsidePerStaff;
        public long InputOutsidePerStaff;
        /// <summary>How many jobs of a buyer one staffed job of this room can supply with its input (Formulas.md 30).</summary>
        public float SupplyPerStaff;
        /// <summary>Repair technicians (Formulas.md 46): work a staffed job of this room does in a day when a broken room asks for all of it. Zero for rooms that are not repair businesses.</summary>
        public float RepairWorkPerStaff;
        /// <summary>How far this business's revenue follows the outside cycle (Formulas.md 31): revenue is multiplied by 1 + CycleSensitivity * Cycle.</summary>
        public float CycleSensitivity;
        /// <summary>What this shop sells (Formulas.md 32); None for rooms that are not shops.</summary>
        public ShopKind ShopKind;
        /// <summary>Goods (Formulas.md 34): units of stock one customer's visit uses up, and the most the shop can hold. Zero for rooms that sell no goods.</summary>
        public float GoodsPerVisit;
        public float StockCapacity;
        /// <summary>Carts of goods this room can send out in an hour: a loading dock, or the lobby as a poor one. Zero for other rooms.</summary>
        public int FreightPerHour;
        /// <summary>A storage room (Formulas.md 36): holds goods and sends carts, but sells nothing itself.</summary>
        public bool IsStorage { get { return StockCapacity > 0f && FreightPerHour > 0 && GoodsPerVisit <= 0f && ProducePerHour <= 0f; } }
        /// <summary>Goods the room makes each hour, in units, into its own stock (Formulas.md 37). A room that makes goods sends them to shops and storage rooms and never orders.</summary>
        public float ProducePerHour;
        public bool IsProducer { get { return StockCapacity > 0f && FreightPerHour > 0 && ProducePerHour > 0f; } }
        /// <summary>Share of the goods on the shelves that spoils in a day (Formulas.md 37).</summary>
        public float SpoilPerDay;
        /// <summary>Waste the room can hold before it starts to put customers off, in units (Formulas.md 37). 0: waste never bothers it.</summary>
        public float WasteCapacity;
        /// <summary>The kind of goods on this room's shelf (Formulas.md 43).</summary>
        public GoodsKind StockKind;
        /// <summary>Goods a facility uses each hour it has access, whoever visits (a clinic's devices). Short of them it serves fewer people.</summary>
        public float GoodsPerHour;
        /// <summary>A maker that sends what it cannot sell in the tower out through a dock or the lobby.</summary>
        public bool ExportsSurplus;
        /// <summary>The kind of worker this room's jobs need (Formulas.md 50).</summary>
        public WorkerType WorkerType;
        /// <summary>A home built for one type of worker (Formulas.md 58): the type, and the share of its working residents who have that skill at the top tenant tier. General or 0: a mixed home, by tier alone.</summary>
        public WorkerType HousesType;
        public float HousesShare;
        /// <summary>How far this home's residents will go (Formulas.md 59): the trip lengths they accept and the pull of shops over distance are stretched by this factor. 0 reads as 1; never below 1, so it only helps.</summary>
        public float DistancePatience;
        public float Patience { get { return DistancePatience > 1f ? DistancePatience : 1f; } }
        /// <summary>Research points a day for each member of staff at work (Formulas.md 53). Zero for a room that does no research.</summary>
        public float ResearchPerStaff;
        /// <summary>The unlock a tower must hold to build this room (Formulas.md 54). Empty for a room a new tower starts with.</summary>
        public string UnlockId = "";
        /// <summary>A shared kitchen (Formulas.md 51): the meals a day it can cook for the staff of businesses within reach. Zero: not a kitchen.</summary>
        public int MealsPerDay;
        public bool IsKitchen { get { return MealsPerDay > 0; } }
        /// <summary>A data relay (Formulas.md 89): the data links a day it carries for businesses on floors within UtilityReachFloors of it. Zero: not a relay.</summary>
        public int LinkCapacity;
        public bool IsRelay { get { return LinkCapacity > 0; } }
        /// <summary>The data links each staffed job of this business uses a day (Formulas.md 89). Zero: it buys none.</summary>
        public float DataPerStaff;
        /// <summary>A systems operations office (Formulas.md 89): the links each of its staff adds to a relay within the relay's reach. Zero: it runs no relay.</summary>
        public float OpsLinksPerStaff;
        /// <summary>A maker's input (Formulas.md 44): the kind it uses up, how many units go into one unit made, and how many its input shelf holds. Zero capacity: it needs none.</summary>
        public GoodsKind InputKind;
        public float InputPerUnit;
        public float InputCapacity;
        public bool NeedsInput { get { return InputCapacity > 0f && InputPerUnit > 0f; } }
        /// <summary>A maker's second input (Formulas.md 84), on a shelf of its own: both are needed for every unit made. Zero capacity: it needs only the first.</summary>
        public GoodsKind Input2Kind;
        public float Input2PerUnit;
        public float Input2Capacity;
        public bool NeedsInput2 { get { return NeedsInput && Input2Capacity > 0f && Input2PerUnit > 0f; } }
        /// <summary>The input shelves a maker has, 0 to 2, and each by its number.</summary>
        public int InputCount { get { return NeedsInput2 ? 2 : NeedsInput ? 1 : 0; } }
        public GoodsKind InputKindOf(int slot) { return slot == 1 ? Input2Kind : InputKind; }
        public float InputPerUnitOf(int slot) { return slot == 1 ? Input2PerUnit : InputPerUnit; }
        public float InputCapacityOf(int slot) { return slot == 1 ? Input2Capacity : InputCapacity; }
        /// <summary>What the tower earns per unit this maker exports, as a multiple of the balance's ExportFeePerUnit. Zero reads as 1.</summary>
        public float ExportFeeMult;
        /// <summary>For a dock: what goods exported through it earn on top of the usual handling fee, as a share (Formulas.md 62). A docking port sells further afield than a loading dock.</summary>
        public float ExportFeeBonus;
        /// <summary>A room that draws on its shelf: a shop by the visit or a facility by the hour.</summary>
        public bool UsesGoods { get { return StockCapacity > 0f && (GoodsPerVisit > 0f || GoodsPerHour > 0f); } }
        /// <summary>A sanitation room (Formulas.md 42): collection carts it can send out an hour to fetch waste from shops and storage rooms. What it brings back is dealt with in the tower, at no disposal fee.</summary>
        public int WasteCartsPerHour;
        public bool IsSanitation { get { return WasteCartsPerHour > 0; } }
        /// <summary>Power and water the room draws while it is let (a room with no tenant to find draws them always), and what a plant room supplies (Formulas.md 39).</summary>
        public float PowerDemand;
        public float WaterDemand;
        public float PowerSupply;
        public float WaterSupply;
        /// <summary>Floors above and below a plant room that its supply reaches in full (Formulas.md 40).</summary>
        public int UtilityReachFloors;
    }

    [Serializable]
    public sealed class TransportDef
    {
        public string Id = "";
        public string DisplayNameKey = "";
        /// <summary>The name the player reads, from the text table.</summary>
        public string Title { get { return Game.Simulation.Core.Loc.T(DisplayNameKey); } }
        public TransportKind Kind;
        public int Width = 1;
        /// <summary>Most floors between the bottom and the top landing. Zero floors spanned is a shaft on a single floor.</summary>
        public int MaxFloorsSpanned = 1;
        /// <summary>Fewest floors between the bottom and the top landing: 0 for an elevator that starts on one floor, 1 for a flight of stairs.</summary>
        public int MinFloorsSpanned;
        public int MaxCars;
        /// <summary>Power each car draws (Formulas.md 39).</summary>
        public float PowerPerCar;
        public int CarCapacity;
        public float FloorsPerTick;
        public float StopTicks;
        public int FlowPerTick;
        public float TicksPerFloor;
        public int ComfortFloors = 1;
        public long BuildCostBase;
        public long BuildCostPerFloor;
        public long BuildCostPerCar;
        public long UpkeepBase;
        public long UpkeepPerFloor;
        public long UpkeepPerCar;
        /// <summary>Elevators: when above 0 the shaft stops only at its ends, its entry floor, every multiple of this and the floors in <see cref="ExtraStops"/> (the express elevator). The player cannot change these stops.</summary>
        public int StopEvery;
        public List<int> ExtraStops = new List<int>();
        /// <summary>A service elevator: only porters carrying goods may ride it (Formulas.md 35).</summary>
        public bool ServiceOnly;
        /// <summary>Empty when available from the start; otherwise the unlock (research) that opens it. The simulation refuses to build it until then.</summary>
        public string UnlockId = "";
    }

    [Serializable]
    public sealed class ScheduleCurveDef
    {
        public TripPurpose Purpose;
        public DayType DayType;
        /// <summary>24 values: the share of the people at the trip's origin who start this trip during each hour.</summary>
        public float[] HourlyRate = new float[GameClock.HoursPerDay];
    }

    [Serializable]
    public sealed class CohortArchetypeDef
    {
        public string Id = "";
        public CohortRole Role;
        public float WorkersPerOccupant;
        public List<ScheduleCurveDef> Schedules = new List<ScheduleCurveDef>();
        public int ComfortTripTicks;
        public int MaxTripTicks;
        public int PatienceTicks;
    }

    /// <summary>
    /// Every named constant the milestone 1 formulas use, with the name it has in
    /// Docs/02_Simulation/Formulas.md. No simulation system contains a tuning literal.
    /// </summary>
    [Serializable]
    public sealed class BalanceDef
    {
        // Calendar (OD-17, OD-19)
        public int StartHour;
        public int DaysPerWeek;
        public int WorkDaysPerWeek;
        public int DailyTickOfDay;

        // 1. Trip generation
        public int BatchMergeTicks;
        public int MaxBatchSize;
        public float ShopTripScale;
        public int VisitTicks;

        // 18. Elevator schedules (OD-18)
        /// <summary>Share of a shaft's daily upkeep added for each car that is off Automatic.</summary>
        public float ScheduledCarUpkeepShare;
        /// <summary>The most the surcharge can add to one shaft's daily upkeep, as a share of it.</summary>
        public float ScheduledUpkeepShareMax;
        /// <summary>An up-peak car leaves the entry floor once it is this full.</summary>
        public float UpPeakLoadShare;
        /// <summary>An up-peak car that is not yet that full holds its doors this long at the entry floor.</summary>
        public int UpPeakDwellTicks;

        // Tower height (OD-18, spec step 4)
        /// <summary>Floor plate above this many floors needs a sky lobby on the top floor of the block below. 0 turns the rule off.</summary>
        public int SkyLobbyEveryFloors;

        // 17. Each tenant's own hours
        /// <summary>A tenant's day runs up to this many ticks earlier or later than the schedule curves say.</summary>
        public int ScheduleScatterTicks;
        /// <summary>Residents at home are asleep, lights off, between these hours (shifted by the tenant's own offset).</summary>
        public int SleepStartHour;
        public int SleepEndHour;

        // 16. Outside visitors
        /// <summary>Visitors a day that one entrance and one kind of shop draw with nobody living or working in the tower.</summary>
        public float VisitorBasePerDay;
        public float VisitorsPerResidentWorkDay;
        public float VisitorsPerResidentRestDay;
        public float VisitorsPerWorkerWorkDay;
        public float VisitorsPerWorkerRestDay;
        /// <summary>Share added to the pool by each kind of shop after the first.</summary>
        public float VisitorVarietyBonus;
        /// <summary>Share added to the pool by each entrance after the first.</summary>
        public float VisitorConnectionBonus;
        /// <summary>Share of the day's pool that arrives in each hour. Sums to 1.</summary>
        public float[] VisitorHourlyShare = new float[24];
        public int VisitorPatienceTicks;

        // 2. Transport
        public float WalkCellsPerTick;
        public float BoardTicksPerPerson;
        public float StopsPerRiderFactor;
        public float WaitEmaTau;
        public int WaitStaleTicks;
        public float GiveUpFactor;
        public int QueueOverflowPeople;

        // 3. Routing
        public float TransferPenalty;
        /// <summary>People take stairs alone when that needs no more flights than this, and never plan more than this many flights when an elevator can do the rest. 0 turns the rule off.</summary>
        public int MaxStairFlights;
        public float RouteSwitchMargin;
        public int RouteRefreshTicks;
        public float ExpectedStopsPerFloor;

        // 7. Satisfaction and occupancy
        public int SatisfactionCadenceTicks;
        public float TripFailWeight;
        public float TripStatsTauDays;
        public float SatTauDown;
        public float SatTauUp;
        public float SatWeightTrip;
        public float SatWeightRent;
        public float SatWeightStaff;
        public float SatWeightCustomer;
        public float MoveOutThreshold;
        public float RecoverThreshold;
        public float MoveOutGraceDays;
        public float GrievanceRecoveryPerDay;
        public float WarningShare;
        public float MoveInRatePerDay;
        public float MoveInDesirabilityFloor;
        public float NewTenantSatisfaction;
        public int RelistDays;
        public float RelistRateFactor;
        public float DefaultDesirability;

        // 4 and 5. Nuisance and desirability
        /// <summary>Each floor of difference counts this many columns in nuisance distance.</summary>
        public float FloorDistanceWeight_Noise;
        public float FloorDistanceWeight_Odour;
        public float FloorDistanceWeight_Vibration;
        public float FloorDistanceWeight_Crowd;

        public float FloorDistanceWeight(int kind)
        {
            switch ((NuisanceKind)kind)
            {
                case NuisanceKind.Noise: return FloorDistanceWeight_Noise;
                case NuisanceKind.Odour: return FloorDistanceWeight_Odour;
                case NuisanceKind.Vibration: return FloorDistanceWeight_Vibration;
                default: return FloorDistanceWeight_Crowd;
            }
        }
        public float HeightFullFloor;
        public float AccessGoodTicks;
        public float AccessBadTicks;
        public float DesirabilityTauDays;
        /// <summary>Weight of the quiet factor in satisfaction, for rooms that are sensitive to anything.</summary>
        public float SatWeightQuiet;
        /// <summary>Coverage falls off from this share of a facility's reach to its full reach (Formulas.md 6).</summary>
        public float ReachSoftStart;

        // 10. Wear (rooms; elevator wear is a later step)
        public float WearPerDay;
        public float WearUsageFactor;
        public float MaintenanceRepairPerDay;
        public float WearUpkeepFactor;
        /// <summary>Above this wear a room's quiet score starts to drop (Formulas.md 10).</summary>
        public float WearNuisanceStart;
        /// <summary>The most wear takes off a room's quiet score.</summary>
        public float WearQuietPenalty;

        // 7.5 Tenant tiers. Sets are indexed by tier, 1 to 3; TierUp is read at the current tier (to reach the next) and TierDown at the current tier (to fall to the one below).
        public float TierUp_1;
        public float TierUp_2;
        public float TierDown_2;
        public float TierDown_3;
        public int TierDwellDays;
        public float TierRentMult_1;
        public float TierRentMult_2;
        public float TierRentMult_3;
        public float TierSpendMult_1;
        public float TierSpendMult_2;
        public float TierSpendMult_3;
        public float TierExpectationMult_1;
        public float TierExpectationMult_2;
        public float TierExpectationMult_3;
        /// <summary>Of the prospects who could take a room good enough for this tier, the share who are of this tier; the rest are of the tier below.</summary>
        public float TierEntryShare_2;
        public float TierEntryShare_3;
        /// <summary>How strongly unmet (or sated) demand for a tier moves its share of prospects: share * (1 + gain * unmet), unmet from -1 to 1.</summary>
        public float TierDemandGain;

        /// <summary>Desirability above which a room of this tier (1 to 3) starts earning a step up. Above the top tier: never.</summary>
        public float TierUp(int tier) { return tier == 1 ? TierUp_1 : tier == 2 ? TierUp_2 : float.MaxValue; }
        /// <summary>Desirability below which a room of this tier starts losing a step. Tier 1: never.</summary>
        public float TierDown(int tier) { return tier == 2 ? TierDown_2 : tier == 3 ? TierDown_3 : float.MinValue; }
        public float TierRentMult(int tier) { return tier <= 1 ? TierRentMult_1 : tier == 2 ? TierRentMult_2 : TierRentMult_3; }
        public float TierSpendMult(int tier) { return tier <= 1 ? TierSpendMult_1 : tier == 2 ? TierSpendMult_2 : TierSpendMult_3; }
        public float TierEntryShare(int tier) { return tier <= 1 ? 1f : tier == 2 ? TierEntryShare_2 : TierEntryShare_3; }
        public float TierExpectationMult(int tier) { return tier <= 1 ? TierExpectationMult_1 : tier == 2 ? TierExpectationMult_2 : TierExpectationMult_3; }

        // 8. Demand (reduced)
        public float aR1;
        public float aR2;
        public float aR3;
        public float aW1;
        public float aW2;
        public float aW3;
        public float aC1;
        public float aC2;
        public float aC3;
        /// <summary>What each person living or working in the tower spends in its shops per day, before the tier multiplier.</summary>
        public float SpendingPerOccupantPerDay;
        /// <summary>Hours of the morning rush an entrance's throughput is counted over when working out how many people can commute in or out in a day (Formulas.md 28).</summary>
        public float CommutePeakHours;
        /// <summary>The share of the usual spending that a resident of working age without a job still spends (Formulas.md 28).</summary>
        public float UnemployedSpendShare;
        // 29. Businesses (Formulas.md 29)
        /// <summary>Fewest jobs a business keeps, as a share of its job slots, however badly it does.</summary>
        public float MinHeadcountShare;
        /// <summary>Share of its job slots a business hires or lets go in a day at the extremes of margin.</summary>
        public float HireStepPerDay;
        public float FireStepPerDay;
        /// <summary>Margin (profit over revenue) at which hiring starts and reaches full speed.</summary>
        public float MarginHireLow;
        public float MarginHireHigh;
        /// <summary>Margin at which letting staff go starts (above it nobody goes) and reaches full speed. Below MarginHireLow so there is a band where nothing changes.</summary>
        public float MarginFireHigh;
        public float MarginFireLow;
        /// <summary>
        /// A business that loses money leaves its room (Formulas.md 82). Its profit is smoothed over LossTrendDays; each day the
        /// smoothed profit is a loss counts toward LossGraceDays, a full day for a loss the size of its rent; a day in profit takes
        /// LossRecoveryPerDay back. The room it leaves lets again over LossVacancyDays. LossGraceDays of 0 switches the rule off.
        /// </summary>
        public float LossGraceDays;
        public float LossTrendDays;
        public float LossRecoveryPerDay;
        public float LossVacancyDays;
        /// <summary>The average office margin that adds nothing to workplace demand.</summary>
        public float MarginNeutral;
        /// <summary>Workplace demand gained per unit of average office margin above neutral.</summary>
        public float aW4;
        /// <summary>The rate every levy starts at, the most the player can set, and the rates between which a levy presses on demand (Formulas.md 29).</summary>
        public float LevyDefaultRate;
        public float LevyRateMax;
        public float LevyFree;
        public float LevyMax;
        /// <summary>Commercial demand lost at the highest levy on sales.</summary>
        public float aC4;
        // 30. Sectors (Formulas.md 30)
        /// <summary>Route cost (ticks) beyond which a supplier no longer reaches a buyer at all, and the share of it up to which it reaches fully (ReachSoftStart).</summary>
        public float InputReachTicks;
        /// <summary>Revenue gained by a sector business surrounded by linked staff, and the linked staff within reach at which the whole bonus applies.</summary>
        public float ClusterBonus;
        public float ClusterFullStaff;
        // 31. The outside cycle (Formulas.md 31)
        /// <summary>Periods in days of the long and the short wave of the outside economy.</summary>
        public float CycleLongDays;
        public float CycleShortDays;
        /// <summary>The cycle is flat for CycleQuietDays, then grows to CycleAmplitudeMax over CycleRampDays.</summary>
        public float CycleQuietDays;
        public float CycleRampDays;
        public float CycleAmplitudeMax;
        /// <summary>Outside jobs for residents gain this share at the top of a boom and lose it at the bottom of a slump.</summary>
        public float JobCycleGain;
        /// <summary>Outside workers willing to come lose this share at the top of a boom (they have work elsewhere) and gain it in a slump.</summary>
        public float SlackCycleGain;
        /// <summary>Outside input prices gain this share at the top of a boom and lose it in a slump. Inside prices do not move.</summary>
        public float OutsidePriceCycleGain;
        /// <summary>Days ahead the forecast shows, and how much it can be wrong per day ahead.</summary>
        public int ForecastDays;
        public float ForecastErrorPerDay;
        // 32. Shop kinds (Formulas.md 32)
        /// <summary>The share of everyday spending that goes on each shop kind. They should sum to 1.</summary>
        public float SpendShare_Meals;
        public float SpendShare_Provisions;
        public float SpendShare_Leisure;
        /// <summary>Weight of the variety of shops in a home's or a workplace's satisfaction.</summary>
        public float SatWeightVariety;
        /// <summary>Utilities (Formulas.md 39): what the site's mains give free, how many hours of supply the buffers hold, how slow elevators get with no power,
        /// the weight of a shortfall in satisfaction, and the headroom given to a tower that was built before utilities existed.</summary>
        public float MainsPower;
        public float MainsWater;
        public float UtilityBufferHours;
        public float PowerMinSpeedShare;
        public float SatWeightUtility;
        /// <summary>Service fees (Formulas.md 45): the share of a room's rent each fee charges at full coverage, the weight of the fee factor in satisfaction, the fee load at which it counts in full, and how far a tenant who pays full fees is marked down.</summary>
        public float FeeShare_Maintenance;
        public float FeeShare_Security;
        public float SatWeightFee;
        public float FeeLoadFull;
        public float FeeDispleasure;
        /// <summary>With the parking fee on, the share of the outside workers and of the visitor connection a garage brings that stays away (Formulas.md 49).</summary>
        public float ParkingFeeDeterrent;
        public float FeeShare(FeeKind kind) { return kind == FeeKind.Maintenance ? FeeShare_Maintenance : FeeShare_Security; }
        public float UtilityGrantHeadroom;
        /// <summary>Floor bands (Formulas.md 40): floors the mains reach in full from the ground, floors over which a band's edge fades, and the share of the tower's supply a floor outside every band still gets.</summary>
        public int MainsReachFloors;
        public int BandBlendFloors;
        public float OutOfBandShare;
        /// <summary>Spending per visit and outside visitors gain this share at the top of a boom and lose it in a slump.</summary>
        public float SpendCycleGain;
        // 34. Goods and freight (Formulas.md 34)
        /// <summary>Units of stock one cart carries.</summary>
        public float CartLoad;
        /// <summary>A shop orders when what it holds and has on the way falls below this share of its capacity.</summary>
        public float ReorderShare;
        /// <summary>Below this share of its capacity a shop's thin shelves start to put customers off; at nothing it draws nobody.</summary>
        public float LowStockShare;
        /// <summary>Extra routing cost, in ticks, a porter counts for riding a passenger elevator, so that a service elevator is preferred when there is one (Formulas.md 35).</summary>
        public float FreightPassengerCarPenaltyTicks;
        /// <summary>What a shop pays for one unit of goods from outside, before the outside cycle's price swing, and for one unit made in the tower, which the tower receives (Formulas.md 37).</summary>
        public long GoodsOutsidePrice;
        public long GoodsInsidePrice;
        /// <summary>Waste left by one unit of goods a customer uses.</summary>
        public float WastePerUnit;
        /// <summary>Waste as a share of the room's WasteCapacity where customers start to be put off, where the effect is full, and the most custom it costs.</summary>
        public float DirtyStartShare;
        public float DirtyFullShare;
        public float DirtyMaxPenalty;
        /// <summary>What the tower pays per unit of waste that leaves through a dock or the lobby (Formulas.md 42). Waste a sanitation room takes in costs nothing here.</summary>
        public int WasteDisposalFee;
        // Medical devices (Formulas.md 43).
        public float SpendShare_Health;
        /// <summary>What a buyer pays per device brought in from outside, and per device made in the tower.</summary>
        public int DevicesOutsidePrice;
        public int DevicesInsidePrice;
        /// <summary>What a maker pays the tower for a part made in the tower's fabricator bay (Formulas.md 84). Zero reads as the outside price.</summary>
        public int PartsInsidePrice;
        /// <summary>What the tower pays for a vehicle for its own fleet (Formulas.md 84): from outside, and from a vehicle maker in the tower.</summary>
        public int VehiclesOutsidePrice;
        public int VehiclesInsidePrice;
        /// <summary>The share of an entrance's arrivals that still run when it has none of the vehicles it uses (Formulas.md 84).</summary>
        public float FleetShortShare;
        /// <summary>The share of its capacity a clinic keeps with no devices on its shelf.</summary>
        public float ClinicNoDevicesShare;
        /// <summary>A maker sends out what is on its shelf above this share of the shelf, and the tower earns this much a unit for handling it, moved by the outside cycle.</summary>
        public float ExportAboveShare;
        public int ExportFeePerUnit;
        public float ExportCycleGain;
        /// <summary>A tenant maker slows from this share of a full shelf and halts when full; a day in which it made nothing leaves it this share of its revenue.</summary>
        public float FullShelfStartShare;
        public float HaltedRevenueShare;
        /// <summary>
        /// Worker types (Formulas.md 50). The share of the people available outside who have each skill, the share of working
        /// residents who have it by the tier of their home, and what a job earns when someone without the skill does it.
        /// </summary>
        public float OutsideSkillShare_Trades;
        public float OutsideSkillShare_Technical;
        public float OutsideSkillShare_Professional;
        public float OutsideSkillShare_Research;
        public float HomeSkillShare_Trades_1;
        public float HomeSkillShare_Trades_2;
        public float HomeSkillShare_Trades_3;
        public float HomeSkillShare_Technical_1;
        public float HomeSkillShare_Technical_2;
        public float HomeSkillShare_Technical_3;
        public float HomeSkillShare_Professional_1;
        public float HomeSkillShare_Professional_2;
        public float HomeSkillShare_Professional_3;
        public float HomeSkillShare_Research_1;
        public float HomeSkillShare_Research_2;
        public float HomeSkillShare_Research_3;
        public float UnskilledOutput;

        /// <summary>
        /// Where each type of worker prefers to live (Formulas.md 58): the weight of each <see cref="ResidentWant"/>, indexed by want.
        /// First numbers, the coordinator's suggestions and not the owner's rulings; change them here or in Balance.csv.
        /// </summary>
        public float[] ResidentWants_Trades = new float[ResidentWants.Count];
        public float[] ResidentWants_Technical = new float[ResidentWants.Count];
        public float[] ResidentWants_Professional = new float[ResidentWants.Count];
        public float[] ResidentWants_Research = new float[ResidentWants.Count];
        /// <summary>How far each type will go from home, in ticks of route cost, before a workplace, shop or lounge counts for nothing.</summary>
        public float ResidentReach_Trades;
        public float ResidentReach_Technical;
        public float ResidentReach_Professional;
        public float ResidentReach_Research;
        /// <summary>The share of a type's reach within which a place counts in full; beyond it the score falls smoothly to nothing at the reach.</summary>
        public float ResidentReachSoftStart;
        /// <summary>A home's share of a type is multiplied by a factor from ResidentFitLow (nothing they want) to ResidentFitHigh (everything). Both 1 switches preferences off.</summary>
        public float ResidentFitLow;
        public float ResidentFitHigh;
        /// <summary>Rent a day per occupant at which the low-rent score is 1, and at which it is 0.</summary>
        public float RentCheapPerHead;
        public float RentDearPerHead;
        /// <summary>A home built for one type: how much of its HousesShare it reaches at tenant tiers 1, 2 and 3.</summary>
        public float TypedHomeTierShare_1;
        public float TypedHomeTierShare_2;
        public float TypedHomeTierShare_3;

        /// <summary>Clusters (Formulas.md 59). A home pays this much more rent when all its skilled residents have matching work within their reach.</summary>
        public float NearWorkRentPremium;
        /// <summary>A workplace earns this much more when its staff live nearby: in full once skilled residents within reach cover LocalStaffFullShare of its jobs worked.</summary>
        public float LocalStaffBonus;
        public float LocalStaffFullShare;
        /// <summary>
        /// How much of both cluster bonuses a home that is not built for one kind of worker (the apartment) brings: 1 counts it like a
        /// typed home, 0 not at all. Below 1 so that a cluster is something the player plans, by building the right homes beside the work.
        /// </summary>
        public float ClusterMixedHomeShare;

        public float[] WantsOf(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return ResidentWants_Trades;
                case WorkerType.Technical: return ResidentWants_Technical;
                case WorkerType.Professional: return ResidentWants_Professional;
                case WorkerType.Research: return ResidentWants_Research;
                default: return null;
            }
        }

        public float ReachOf(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return ResidentReach_Trades;
                case WorkerType.Technical: return ResidentReach_Technical;
                case WorkerType.Professional: return ResidentReach_Professional;
                case WorkerType.Research: return ResidentReach_Research;
                default: return 0f;
            }
        }

        public float TypedHomeTierShare(int tier) { return tier <= 1 ? TypedHomeTierShare_1 : tier == 2 ? TypedHomeTierShare_2 : TypedHomeTierShare_3; }

        public float OutsideSkillShare(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return OutsideSkillShare_Trades;
                case WorkerType.Technical: return OutsideSkillShare_Technical;
                case WorkerType.Professional: return OutsideSkillShare_Professional;
                case WorkerType.Research: return OutsideSkillShare_Research;
                default: return 0f;
            }
        }

        public float HomeSkillShare(WorkerType type, int tier)
        {
            switch (type)
            {
                case WorkerType.Trades: return tier <= 1 ? HomeSkillShare_Trades_1 : tier == 2 ? HomeSkillShare_Trades_2 : HomeSkillShare_Trades_3;
                case WorkerType.Technical: return tier <= 1 ? HomeSkillShare_Technical_1 : tier == 2 ? HomeSkillShare_Technical_2 : HomeSkillShare_Technical_3;
                case WorkerType.Professional: return tier <= 1 ? HomeSkillShare_Professional_1 : tier == 2 ? HomeSkillShare_Professional_2 : HomeSkillShare_Professional_3;
                case WorkerType.Research: return tier <= 1 ? HomeSkillShare_Research_1 : tier == 2 ? HomeSkillShare_Research_2 : HomeSkillShare_Research_3;
                default: return 0f;
            }
        }
        /// <summary>What a maker pays per unit of parts brought in (Formulas.md 44), moved by the outside cycle like other outside prices.</summary>
        public int PartsOutsidePrice;
        /// <summary>
        /// Staff meals (Formulas.md 51). Every business already buys its staff's meals outside, as part of its supplies, at
        /// CateringOutsidePerStaff a staffed job a day. From a shared kitchen within reach it pays CateringInsidePerStaff, to the tower.
        /// </summary>
        public int CateringOutsidePerStaff;
        public int CateringInsidePerStaff;
        /// <summary>
        /// Data links (Formulas.md 89). A business that uses data already buys its links outside, as part of its supplies, at
        /// DataOutsidePerLink a link a day. Over a relay in the tower it pays DataInsidePerLink, to the tower.
        /// </summary>
        public int DataOutsidePerLink;
        public int DataInsidePerLink;
        /// <summary>The most a relay's capacity can grow through systems operations staff, as a share of its own (Formulas.md 89).</summary>
        public float OpsLinkGainMax;

        /// <summary>The price per unit of a kind of goods brought in from outside, and of the part made in the tower.</summary>
        public long OutsidePrice(GoodsKind kind)
        {
            switch (kind)
            {
                case GoodsKind.Devices: return DevicesOutsidePrice;
                case GoodsKind.Parts: return PartsOutsidePrice;
                case GoodsKind.Vehicles: return VehiclesOutsidePrice;
                default: return GoodsOutsidePrice;
            }
        }
        public long InsidePrice(GoodsKind kind)
        {
            switch (kind)
            {
                case GoodsKind.Devices: return DevicesInsidePrice;
                case GoodsKind.Parts: return PartsInsidePrice > 0 ? PartsInsidePrice : PartsOutsidePrice;
                case GoodsKind.Vehicles: return VehiclesInsidePrice;
                default: return GoodsInsidePrice;
            }
        }
        /// <summary>A forecast day closer to the long-run level than this is not counted as a turn of the outside cycle.</summary>
        public float CycleTurnDeadband;

        public float SpendShare(ShopKind kind)
        {
            switch (kind)
            {
                case ShopKind.Meals: return SpendShare_Meals;
                case ShopKind.Provisions: return SpendShare_Provisions;
                case ShopKind.Leisure: return SpendShare_Leisure;
                case ShopKind.Health: return SpendShare_Health;
                default: return 0f;
            }
        }
        public float OutsidePullBase_R;
        public float OutsidePullBase_W;
        public float OutsidePullBase_C;
        /// <summary>Demand a new tower starts with, so the first rooms let on day one (Formulas.md 8).</summary>
        public float InitialDemand_R;
        public float InitialDemand_W;
        public float InitialDemand_C;
        public float OutsidePullHalfRooms;
        public float DemandTauDays;

        // 9. Income
        public float FairRentFloor;
        public float FairRentCeiling;
        public float RentSliderMin;
        public float RentSliderMax;
        public float RentToleranceMax;

        // 10. Costs
        public long StartingBalance;
        /// <summary>Cost of one cell of bare floor plate. Plate has no upkeep of its own; it counts toward structural upkeep.</summary>
        public long FloorBuildCost;
        public float VacantUpkeepShare;
        public float StructuralBase;
        public float StructuralHeightScale;
        public float StructuralExponent;
        public long CharterBase;
        public float CharterPerCell;
        public float DebtInterestPerDay;
        /// <summary>
        /// Policies (Formulas.md 55). Free transit: a fare a day for each commuter in either direction, and the gain on the
        /// outside worker and outside job pools. Recycling: a cost a day for each let room, and the share of waste it removes.
        /// Training grant: a cost a day for each working resident, and the gain on residents' skilled shares. Rent control:
        /// the cut in home rent, and what it adds to demand for homes.
        /// </summary>
        /// <summary>
        /// Sector focus (Formulas.md 56). A focused sector's revenue gains up to FocusBonusMax, reached over FocusRampDays of
        /// staying with it; the sector it buys from gains FocusLinkedShare of that and other sectors lose FocusOtherCut of it. Changing focus starts the count again.
        /// </summary>
        public float FocusBonusMax;
        public int FocusRampDays;
        public float FocusLinkedShare;
        /// <summary>What every other sector's revenue loses at full focus, as a share of the bonus reached: the price of leading with one.</summary>
        public float FocusOtherCut;
        /// <summary>What the offices of the focused sector pay more in rent at full focus; the sector it buys from pays FocusLinkedShare of that. Nothing is taken off the others.</summary>
        public float FocusRentPremium;
        public float FreeTransitPoolGain;
        public long RecyclingCostPerRoom;
        public float RecyclingWasteCut;
        public long TrainingCostPerWorker;
        public float TrainingSkillGain;
        public float RentControlCut;
        public float RentControlDemand;
        /// <summary>
        /// Solvency (Formulas.md 52). The debt limit is DebtLimitBase + DebtLimitPerCell × built cells. Past it for
        /// InsolvencyGraceDays the tower goes into receivership: a loan lifts the balance to SolvencyRecoverBalance, building is
        /// limited to ReceivershipSpendPerDay, the loan costs LoanInterestPerDay (more by LoanInterestStep for each failed
        /// term), and a term lasts ReceivershipTermDays.
        /// </summary>
        public long DebtLimitBase;
        public long DebtLimitPerCell;
        public int InsolvencyGraceDays;
        public long SolvencyRecoverBalance;
        public long ReceivershipSpendPerDay;
        public int ReceivershipTermDays;
        public float LoanInterestPerDay;
        public float LoanInterestStep;
        /// <summary>
        /// Sandbox start options (Formulas.md 66): the starting balance is multiplied by SandboxFundsLean or
        /// SandboxFundsGenerous, and the outside cycle's swing by SandboxCycleCalm or SandboxCycleStormy.
        /// </summary>
        public float SandboxFundsLean;
        public float SandboxFundsGenerous;
        public float SandboxCycleCalm;
        public float SandboxCycleStormy;

        // The owner's holdings (Formulas.md 69)
        /// <summary>What a piece of art gains in price each day, and what a luxury good loses, as a share of its price.</summary>
        public float ArtDriftPerDay;
        public float LuxuryFadePerDay;
        /// <summary>How far each class's price leans with the outside cycle: price x (1 + beta x cycle).</summary>
        public float ArtCycleBeta;
        public float LuxuryCycleBeta;
        /// <summary>How far each class's price wanders on its own slow waves, as a share of its price.</summary>
        public float ArtWander;
        public float LuxuryWander;
        /// <summary>What a holding costs to insure and keep each day, as a share of its price.</summary>
        public float ArtCarryPerDay;
        public float LuxuryCarryPerDay;
        /// <summary>The outside dealer: the share added to the price when buying and taken off when selling, and how many lots are offered a day.</summary>
        public float DealerSpread;
        public int DealerLotsPerDay;
        /// <summary>The lengths in days of the three slow waves a class's price wanders on.</summary>
        public float HoldingWaveDaysA;
        public float HoldingWaveDaysB;
        public float HoldingWaveDaysC;
        /// <summary>The standing (prestige on show) at which the owner reaches each rank above the first (Formulas.md 70).</summary>
        public int StandingRank1;
        public int StandingRank2;
        public int StandingRank3;
        public int StandingRank4;
        public int StandingRank5;
        /// <summary>
        /// Precious resources (Formulas.md 71): they lean against the outside cycle by PreciousCycleBeta, wander by PreciousWander and
        /// cost PreciousCarryPerDay of their value a day, times 1 + UnguardedCarry × (1 − security cover of the vaults).
        /// CollateralShare of what all the holdings would sell for is added to the debt limit.
        /// </summary>
        public float PreciousCycleBeta;
        public float PreciousWander;
        public float PreciousCarryPerDay;
        public float UnguardedCarry;
        public float CollateralShare;
        /// <summary>
        /// The bank (Formulas.md 73): credit drawn costs CreditInterestPerDay, and a business fully covered by a branch lets
        /// staff go slower by WorkingCapitalRelief.
        /// </summary>
        public float CreditInterestPerDay;
        public float WorkingCapitalRelief;
        /// <summary>What a Seawall bond pays a day, as a share of its face value (Formulas.md 74).</summary>
        public float BondCoupon;
        /// <summary>
        /// Sector funds (Formulas.md 75). A fund's price a job is ValuationDays of the sector's profit a job, smoothed over
        /// ValuationTauDays and never under FundFloorPerJob a day. The owner may hold up to StakeCapOutside of a sector's
        /// jobs, moved toward the target by StakeStepPerDay of them a day at FundSpreadOutside each way. DividendDuty of
        /// every dividend goes to the Commission. Jobs backed above the cap for more than BackedGraceDays lose
        /// BackedDecayPerDay of the excess a day.
        /// </summary>
        public float ValuationDays;
        public float ValuationTauDays;
        public float FundFloorPerJob;
        public float StakeCapOutside;
        public float StakeStepPerDay;
        public float FundSpreadOutside;
        public float DividendDuty;
        public int BackedGraceDays;
        public float BackedDecayPerDay;
        /// <summary>A fund an investment house manages (Formulas.md 76): the share of the sector the owner may hold, and the spread each way.</summary>
        public float StakeCapManaged;
        /// <summary>
        /// Commissions (Formulas.md 77): a piece made in the tower costs CommissionDiscount of what the outside dealer would
        /// ask for it, and its sector must have CommissionMinStaff staff at work for the work to go on.
        /// </summary>
        public float CommissionDiscount;
        public float CommissionMinStaff;
        /// <summary>The share of a commission's price its makers spend on materials; the rest is their margin before the levy.</summary>
        public float CommissionCostShare;
        /// <summary>
        /// Compute (Formulas.md 78). A rack costs RackPrice new and sells for RackResaleShare of that times its health, which
        /// falls by RackAgeingPerDay every day. The tower's software, laboratory and finance staff use ComputePerStaff of a
        /// rack each at ComputeInsidePrice a rack a day; the rest is sold outside at ComputeOutsidePrice, moved by the cycle
        /// by ComputeCycleGain. Laboratories whose demand is covered research up to ComputeResearchGain faster. A healthy
        /// rack in a hall adds RackPrestige to the owner's standing.
        /// </summary>
        public long RackPrice;
        public float RackResaleShare;
        public float RackAgeingPerDay;
        public float ComputePerStaff;
        public long ComputeInsidePrice;
        public long ComputeOutsidePrice;
        public float ComputeCycleGain;
        public float ComputeResearchGain;
        public float RackPrestige;
        /// <summary>
        /// Training runs (Formulas.md 79): each makes every rack TrainGain more efficient, and run n (from 0) costs
        /// TrainBaseCost * TrainCostGrowth^n research points.
        /// </summary>
        public float TrainGain;
        public float TrainBaseCost;
        public float TrainCostGrowth;
        public float FundSpreadManaged;
        public int LedgerDetailDays;

        // 42. Breakdowns and repairs (Formulas.md 46)
        /// <summary>Chance in a day that a room which has not worn at all breaks down; wear multiplies it by 1 + BreakdownWearGain * Wear.</summary>
        public float BreakdownBasePerDay;
        public float BreakdownWearGain;
        /// <summary>Wear below which nothing breaks, and the wear from which the chance counts in full (Formulas.md 46).</summary>
        public float BreakdownWearStart;
        public float BreakdownWearFull;
        /// <summary>The work a repair takes, in technician days, for the mildest and the worst fault.</summary>
        public float BreakdownWorkMin;
        public float BreakdownWorkMax;
        /// <summary>Work a maintenance bay's coverage does on a broken room in a day at full coverage.</summary>
        public float BayRepairPerDay;
        /// <summary>Most work one repair business can do on one broken room in a day, at full reach and with staff to spare.</summary>
        public float TechRepairPerRoomDay;
        /// <summary>Work an outside crew does in a day once it has been called, and the days a fault waits before it is called.</summary>
        public float OutsideRepairPerDay;
        public int OutsideCallDays;
        /// <summary>What a unit of repair work costs the tower from a repair business, and the multiple an outside crew charges (times the outside price level).</summary>
        public long RepairFeePerWork;
        public float OutsideFeeMult;
        /// <summary>Wear taken off a room when a repair is finished.</summary>
        public float RepairWearRelief;
        /// <summary>Weight of a fault in a room's satisfaction while it is out of order.</summary>
        public float SatWeightFault;

        // 85. Noise by time of day (Formulas.md 85)
        /// <summary>How much a home minds a nuisance made by day and one made at night, 0 to 1, and the same for a workplace. Other rooms mind both in full.</summary>
        public float MindDay_Home;
        public float MindNight_Home;
        public float MindDay_Work;
        public float MindNight_Work;
        public float MindDay(RoomCategory c) { return c == RoomCategory.Residential ? MindDay_Home : c == RoomCategory.Workplace ? MindDay_Work : 1f; }
        public float MindNight(RoomCategory c) { return c == RoomCategory.Residential ? MindNight_Home : c == RoomCategory.Workplace ? MindNight_Work : 1f; }

        // 86. Noise that cannot be lived with (Formulas.md 86; the owner's choice of 26 December 2026)
        /// <summary>The nuisance load (0 to 1, the same for every tenant) from which the quiet factor starts to weigh more and score less, where it weighs most and scores nothing, and how much more it weighs there: 1 + NoiseWorstGain times. A gain of 0 switches it off.</summary>
        public float NoiseBearable;
        public float NoiseUnbearable;
        public float NoiseWorstGain;

        // 83. Small incidents (Formulas.md 83)
        /// <summary>The first day on which an incident can happen, so a new tower's opening is left alone. Negative switches incidents off.</summary>
        public int IncidentStartDay;
        /// <summary>A room's chance in a day of a medical call, per person who lives or works in it.</summary>
        public float IncidentMedicalPerPersonDay;
        /// <summary>A room's chance in a day of a small fire when unworn; wear multiplies it by 1 + IncidentFireWearGain * Wear.</summary>
        public float IncidentFirePerDay;
        public float IncidentFireWearGain;
        /// <summary>A shop's chance in a day of a theft, per customer it had yesterday.</summary>
        public float IncidentTheftPerVisit;
        /// <summary>What each kind costs the tower when nobody in the tower answers it and the city's services are called.</summary>
        public long IncidentCost_Medical;
        public long IncidentCost_Fire;
        public long IncidentCost_Theft;
        /// <summary>The share of that cost still paid when the tower's own clinic or security post answers in full.</summary>
        public float IncidentCoveredCostShare;
        /// <summary>Wear a fire adds to its room when nobody answers it; a full answer adds none.</summary>
        public float IncidentFireWear;
        /// <summary>How shaken a tenant is by an incident nobody answered, 0 to 1, the days it takes to fade, and its weight in satisfaction while it lasts.</summary>
        public float IncidentHurtMax;
        public float IncidentMemoryDays;
        public float SatWeightIncident;

        // 48. Elevator breakdowns (Formulas.md 48)
        /// <summary>A car's chance in a day of breaking down when unworn; wear multiplies it by 1 + ElevatorBreakdownWearGain * Wear.</summary>
        public float ElevatorBreakdownPerDay;
        public float ElevatorBreakdownWearGain;
        /// <summary>A car's wear a day, times 1 + ElevatorWearUsageFactor * usage, where usage is the day's riders per car over ElevatorBusyRidersPerCar.</summary>
        public float ElevatorWearPerDay;
        public float ElevatorWearUsageFactor;
        public float ElevatorBusyRidersPerCar;
        /// <summary>The share of its speed a broken car keeps.</summary>
        public float FaultSpeedShare;
        /// <summary>Ticks a floor counts for when a bay or technicians reach a shaft.</summary>
        public float ElevatorServiceFloorTicks;
    }

    /// <summary>
    /// One node of the research tree (Formulas.md 53): bought with research points once its prerequisites are held. It grants its
    /// own id and every id in Unlocks, which is what a room or a transport names in its UnlockId.
    /// </summary>
    [Serializable]
    public sealed class TechNodeDef
    {
        public string Id = "";
        public string DisplayNameKey = "";
        /// <summary>Plain words for the research window: the name, and what the player gets. Read from the text table by key.</summary>
        public string Title { get { return Game.Simulation.Core.Loc.T(DisplayNameKey); } }
        public string Summary { get { return Game.Simulation.Core.Loc.T(Id + ".summary"); } }
        public int ResearchCost;
        public List<string> Prerequisites = new List<string>();
        public List<string> Unlocks = new List<string>();
        /// <summary>What the tower must have reached before the node can be researched (Formulas.md 54). All must hold.</summary>
        public List<TechConditionDef> Conditions = new List<TechConditionDef>();
        /// <summary>
        /// A standing programme (Formulas.md 68): a node that can be researched again and again, each level adding ProgrammeStep to
        /// what its kind changes, up to MaxLevel levels. A level costs ResearchCost × CostGrowth to the power of the levels held.
        /// None for an ordinary node, researched once.
        /// </summary>
        public ProgrammeKind Programme;
        public float ProgrammeStep;
        public int MaxLevel;
        public float CostGrowth = 1f;

        /// <summary>What the next level costs with <paramref name="held"/> levels held. An ordinary node costs ResearchCost.</summary>
        public int CostAt(int held)
        {
            if (Programme == ProgrammeKind.None || held <= 0 || CostGrowth <= 0f) return ResearchCost;
            return (int)Math.Round(ResearchCost * Math.Pow(CostGrowth, held));
        }
    }

    /// <summary>What a standing programme changes (Formulas.md 68).</summary>
    public enum ProgrammeKind
    {
        None = 0,
        /// <summary>Rooms wear more slowly: wear gained each day × (1 − gain).</summary>
        Materials = 1,
        /// <summary>Laboratories earn more research points: × (1 + gain).</summary>
        Methods = 2,
        /// <summary>The tower's businesses earn more revenue: × (1 + gain).</summary>
        Markets = 3,
    }

    public static class ProgrammeKinds
    {
        public const int Count = 4;
    }

    /// <summary>What a tech condition measures (Formulas.md 54).</summary>
    public enum TechMetric
    {
        /// <summary>People living in the tower: the places in its let homes.</summary>
        Residents = 0,
        /// <summary>Staff hired by the tower's businesses of one sector.</summary>
        SectorStaff = 1,
        /// <summary>Let shops.</summary>
        Shops = 2,
    }

    /// <summary>A tower condition on a tech node: the metric must be at least Value.</summary>
    [Serializable]
    public sealed class TechConditionDef
    {
        public TechMetric Metric;
        /// <summary>For SectorStaff: which sector.</summary>
        public SectorKind Sector;
        public int Value;
    }
    /// <summary>What a scenario starts from (Formulas.md 66).</summary>
    public enum ScenarioStart
    {
        /// <summary>An empty plot, like a sandbox.</summary>
        EmptyPlot = 0,
        /// <summary>The six-level let tower.</summary>
        SmallTower = 1,
        /// <summary>The thirty-five-level let tower.</summary>
        LargeTower = 2,
    }

    /// <summary>What a scenario goal measures (Formulas.md 66). Each is a number the player can read in the game.</summary>
    public enum ScenarioMetric
    {
        /// <summary>An empty goal slot.</summary>
        None = 0,
        /// <summary>People living in the tower: the places in its let homes.</summary>
        Residents = 1,
        /// <summary>The places in let homes built for one worker type (the goal's Type).</summary>
        ResidentsOfType = 2,
        /// <summary>Staff hired by the tower's businesses of one sector (the goal's Sector).</summary>
        SectorStaff = 3,
        /// <summary>Let shops.</summary>
        Shops = 4,
        /// <summary>The balance, in money.</summary>
        Balance = 5,
        /// <summary>Research points earned since the scenario began.</summary>
        ResearchEarned = 6,
        /// <summary>Rooms of one kind standing in the tower (the goal's Target is the room id).</summary>
        RoomsBuilt = 7,
        /// <summary>1 while the tower is solvent and owes nothing on a receivership loan, otherwise 0.</summary>
        DebtCleared = 8,
        /// <summary>The highest floor with anything built on it.</summary>
        TopFloor = 9,
        /// <summary>The owner's standing: the prestige of everything on show (Formulas.md 70).</summary>
        Standing = 10,
        /// <summary>What the owner's investments paid on the last settled day: coupons and dividends after duty (Formulas.md 74, 75).</summary>
        InvestmentIncome = 11,
    }

    /// <summary>
    /// A scenario (Formulas.md 66): where a game starts, what must be reached, by when, and what loses it. A row in
    /// Scenarios.csv; every field is a column, the goals as one column per slot. The owner ruled on 25 December 2026 that
    /// a game can be lost only in a scenario.
    /// </summary>
    [Serializable]
    public sealed class ScenarioDef
    {
        public const int GoalSlots = 3;

        public string Id = "";
        public string DisplayNameKey = "";
        /// <summary>Plain words for the new game window: the name, and the situation and task in a sentence or two.</summary>
        public string Title { get { return Game.Simulation.Core.Loc.T(DisplayNameKey); } }
        public string Brief { get { return Game.Simulation.Core.Loc.T(Id + ".brief"); } }
        public ScenarioStart Start;
        /// <summary>True starts with only the starting rooms, the rest to be researched; false starts with every room open.</summary>
        public bool ResearchStart;
        /// <summary>The balance on the first morning.</summary>
        public long StartingBalance;
        /// <summary>Above zero, the tower starts in receivership owing this much (Formulas.md 52).</summary>
        public long StartingLoan;
        /// <summary>Research points in hand on the first morning.</summary>
        public float StartingResearch;
        /// <summary>The goals must all hold at one of this many day closes, counted from the start. The books close at the same hour every night.</summary>
        public int DeadlineDays;
        /// <summary>True: a receivership term that runs out loses the scenario. False: only the deadline can.</summary>
        public bool LoseOnFailedReceivership = true;
        public ScenarioMetric[] GoalMetric = new ScenarioMetric[GoalSlots];
        /// <summary>The goal is met while the metric is at least this.</summary>
        public long[] GoalValue = new long[GoalSlots];
        public SectorKind[] GoalSector = new SectorKind[GoalSlots];
        public WorkerType[] GoalType = new WorkerType[GoalSlots];
        public string[] GoalTarget = new string[GoalSlots];
    }

    /// <summary>What kind of thing the owner holds (Formulas.md 69). Each kind has its own price behaviour and its own room to be shown in.</summary>
    public enum HoldingClass
    {
        Art = 0,
        Luxury = 1,
        /// <summary>Bought by the unit and kept in a vault, not a single named piece (Formulas.md 71).</summary>
        Precious = 2,
    }

    public static class HoldingClasses
    {
        /// <summary>The classes of single named pieces, which the dealer offers as lots and rooms put on show.</summary>
        public const int Count = 2;
        /// <summary>Every class, precious resources included.</summary>
        public const int All = 3;
    }

    /// <summary>
    /// One named piece the owner can buy, hold and sell (Formulas.md 69): a row in Holdings.csv. Nothing in the tower's
    /// running reads it; it is somewhere for the tower's money to go.
    /// </summary>
    [Serializable]
    public sealed class HoldingDef
    {
        public string Id = "";
        public string DisplayNameKey = "";
        /// <summary>Plain words for the sale room: the piece's name and a line about it.</summary>
        public string Title { get { return Game.Simulation.Core.Loc.T(DisplayNameKey); } }
        public string Summary { get { return Game.Simulation.Core.Loc.T(Id + ".summary"); } }
        public HoldingClass Class;
        /// <summary>The price before the day's index and the dealer's spread.</summary>
        public long BasePrice;
        /// <summary>What it adds to the owner's standing while it is on show.</summary>
        public int Prestige;
        /// <summary>
        /// A piece made to order by the tower's own businesses (Formulas.md 77): the sector that makes it and the days of
        /// work it takes. MakeDays 0 is a piece the dealer sells; one with MakeDays is never among the dealer's lots.
        /// </summary>
        public SectorKind MadeBy;
        public int MakeDays;
    }
}
