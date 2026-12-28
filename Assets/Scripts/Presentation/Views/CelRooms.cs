using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>What a room looks like right now; the small office draws each one differently.</summary>
    public enum CelState
    {
        Occupied,
        Vacant,
        Warned,
        MovingOut,
        Unreachable,
        /// <summary>Out of order: a fault the repair crews have not mended yet.</summary>
        Broken,
    }

    /// <summary>
    /// The cel-shaded rooms, seen from the side: flat polygons with dark outlines. Offices, small
    /// apartments and food counters come in several interiors that the tenant brings, lit while
    /// somebody is in and shaded down when nobody is. The rooms the tower runs itself (lobbies, garden,
    /// security post, clinic, maintenance bay) have one look each and are lit by the clock. One mesh per room kind, interior, state, light
    /// and width and one material for all of them, so more rooms add draw objects but no materials
    /// or meshes.
    /// </summary>
    public static partial class CelRooms
    {
        private enum Kind
        {
            Office, Apartment, FoodCounter, Lobby, SkyLobby, Garden, SecurityPost, Clinic, MaintenanceBay,
            ProvisionsShop, Lounge, LoadingDock, Storage, Hydroponics, PowerPlant, WaterPlant, Pharmacy, Sanitation,
            OfficeConstruction, OfficeCivil, OfficeSoftware, OfficeMarketing, Lab, OfficeMedical, OfficeAutomotive, OfficeRepair, ParkingGarage, Kitchen, TransitStation, DockingPort, ElevatedRail, AirTaxiDeck, TradeSchool, University, Skybridge,
            HomeCrew, HomeStudio, HomeSuite, HomeResidence,
            OwnersResidence, Gallery, Vault, DataHall,
            OfficeBank, OfficeBrokerage, OfficeInvestment,
            Restaurant, Club, Gym, Theatre, MarketHall, Outfitter, Bookshop,
            DataRelay, OfficeSystemsOps,
        }

        /// <summary>The cell the drawn door stands in.</summary>
        public const int DoorColumn = 1;

        /// <summary>
        /// True for a flipped room whose drawn door is in its very middle (the three-cell rooms). Flipping
        /// the picture would leave that door where it was, so the door moves one cell to the right and
        /// the furniture right of it closes up to the left, as the simulation's door cell does (Footprint.Door).
        /// </summary>
        public static bool DoorSteps(int width, bool mirrored) { return mirrored && width == DoorColumn * 2 + 1; }

        /// <summary>The cell of the drawn door in a room of this width, flipped or not.</summary>
        public static int DoorColumnOf(int width, bool mirrored)
        {
            if (!mirrored) return DoorColumn;
            return DoorSteps(width, true) ? DoorColumn + 1 : width - 1 - DoorColumn;
        }

        /// <summary>Furniture left of a three-cell room's door ends here; what is right of the door starts one door's width further on.</summary>
        private const float SteppedLeftEnd = 1.15f;
        private const float SteppedShift = 0.7f;

        /// <summary>Where something drawn at x stands in a room whose door has stepped right: left of the door it stays, right of it it closes up against the left half.</summary>
        private static float SteppedX(float x) { return x <= SteppedLeftEnd ? x : Mathf.Max(SteppedLeftEnd, x - SteppedShift); }

        private const float Line = 0.028f;
        /// <summary>Each shape sits this much nearer the camera than the one before it.</summary>
        private const float Step = 0.0002f;

        private struct Palette
        {
            public Color32 Ceiling, Wall, Wainscot, Floor, Trim, Lamp, Glass, Glow, Desk, Screen, Door, Plant, Wood, Paper;
            public bool Furnished, LightsOn;
        }

        private static readonly Color32 Ink = new Color32(24, 28, 40, 255);

        [AutoStaticsCleanup]
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
        [AutoStaticsCleanup]
        private static Material _material;

        public static Material Material { get { return SharedMaterial; } }

        private static Material SharedMaterial
        {
            get
            {
                // The shader lives in a Resources folder so that a player build keeps it.
                if (_material == null) _material = new Material(Resources.Load<Shader>("CelRoom")) { name = "Cel room" };
                return _material;
            }
        }

        private static bool TryKind(string blueprintId, out Kind kind)
        {
            switch (blueprintId)
            {
                case "room.office_small": kind = Kind.Office; return true;
                case "room.apartment_small": kind = Kind.Apartment; return true;
                case "room.crew_quarters": kind = Kind.HomeCrew; return true;
                case "room.technician_studio": kind = Kind.HomeStudio; return true;
                case "room.professional_suite": kind = Kind.HomeSuite; return true;
                case "room.research_residence": kind = Kind.HomeResidence; return true;
                case "room.food_counter": kind = Kind.FoodCounter; return true;
                case "room.lobby": kind = Kind.Lobby; return true;
                case "room.sky_lobby": kind = Kind.SkyLobby; return true;
                case "room.garden": kind = Kind.Garden; return true;
                case "room.security_post": kind = Kind.SecurityPost; return true;
                case "room.clinic": kind = Kind.Clinic; return true;
                case "room.maintenance_bay": kind = Kind.MaintenanceBay; return true;
                case "room.shop_provisions": kind = Kind.ProvisionsShop; return true;
                case "room.lounge": kind = Kind.Lounge; return true;
                case "room.loading_dock": kind = Kind.LoadingDock; return true;
                case "room.storage": kind = Kind.Storage; return true;
                case "room.hydroponics": kind = Kind.Hydroponics; return true;
                case "room.power_plant": kind = Kind.PowerPlant; return true;
                case "room.water_plant": kind = Kind.WaterPlant; return true;
                case "room.shop_pharmacy": kind = Kind.Pharmacy; return true;
                case "room.sanitation": kind = Kind.Sanitation; return true;
                case "room.parking_garage": kind = Kind.ParkingGarage; return true;
                case "room.transit_station": kind = Kind.TransitStation; return true;
                case "room.docking_port": kind = Kind.DockingPort; return true;
                case "room.elevated_rail_station": kind = Kind.ElevatedRail; return true;
                case "room.air_taxi_deck": kind = Kind.AirTaxiDeck; return true;
                case "room.skybridge": kind = Kind.Skybridge; return true;
                case "room.school": kind = Kind.TradeSchool; return true;
                case "room.university": kind = Kind.University; return true;
                case "room.owners_residence": kind = Kind.OwnersResidence; return true;
                case "room.gallery": kind = Kind.Gallery; return true;
                case "room.vault": kind = Kind.Vault; return true;
                case "room.data_hall": kind = Kind.DataHall; return true;
                case "room.bank_branch": kind = Kind.OfficeBank; return true;
                case "room.brokerage": kind = Kind.OfficeBrokerage; return true;
                case "room.investment_house": kind = Kind.OfficeInvestment; return true;
                case "room.restaurant": kind = Kind.Restaurant; return true;
                case "room.club": kind = Kind.Club; return true;
                case "room.gym": kind = Kind.Gym; return true;
                case "room.theatre": kind = Kind.Theatre; return true;
                case "room.market_hall": kind = Kind.MarketHall; return true;
                case "room.shop_outfitter": kind = Kind.Outfitter; return true;
                case "room.shop_books": kind = Kind.Bookshop; return true;
                case "room.data_relay": kind = Kind.DataRelay; return true;
                case "room.office_systems_ops": kind = Kind.OfficeSystemsOps; return true;
                case "room.kitchen": kind = Kind.Kitchen; return true;
                case "room.office_construction": kind = Kind.OfficeConstruction; return true;
                case "room.office_civil_engineering": kind = Kind.OfficeCivil; return true;
                case "room.office_software": kind = Kind.OfficeSoftware; return true;
                case "room.office_marketing": kind = Kind.OfficeMarketing; return true;
                case "room.lab": kind = Kind.Lab; return true;
                case "room.office_medical_devices": kind = Kind.OfficeMedical; return true;
                case "room.office_automotive": kind = Kind.OfficeAutomotive; return true;
                case "room.office_repair": kind = Kind.OfficeRepair; return true;
                default: kind = Kind.Office; return false;
            }
        }

        /// <summary>Whether this kind of room has a cel look; the others stay plain boxes.</summary>
        public static bool Draws(string blueprintId)
        {
            Kind kind;
            return TryKind(blueprintId, out kind);
        }

        /// <summary>A room the tower runs itself: no tenant, so never bare, and it does not show tenants' activity.</summary>
        private static bool IsCommon(Kind kind)
        {
            return !IsOffice(kind) && !IsShop(kind) && !IsHome(kind);
        }

        /// <summary>The apartment and the four homes built for one kind of worker: crew quarters, studio, suite, residence.</summary>
        private static bool IsHome(Kind kind) { return kind == Kind.Apartment || (kind >= Kind.HomeCrew && kind <= Kind.HomeResidence); }

        /// <summary>The small office and the seven sector offices: rooms a firm rents, with workers at desks.</summary>
        private static bool IsOffice(Kind kind) { return kind == Kind.Office || (kind >= Kind.OfficeConstruction && kind <= Kind.OfficeRepair) || kind == Kind.OfficeSystemsOps || IsFinance(kind); }

        /// <summary>The bank branch, the brokerage and the investment house (Formulas.md 72).</summary>
        private static bool IsFinance(Kind kind) { return kind >= Kind.OfficeBank && kind <= Kind.OfficeInvestment; }

        /// <summary>The food counter, the shops, the lounge and the evening venues: rooms a tenant runs, with patrons in front of a counter.</summary>
        private static bool IsShop(Kind kind) { return kind == Kind.FoodCounter || kind == Kind.ProvisionsShop || kind == Kind.Lounge || kind == Kind.Pharmacy || (kind >= Kind.Restaurant && kind <= Kind.Bookshop); }

        /// <summary>How many looks each room the tower runs itself has (the ground lobby has one).</summary>
        public const int CommonLooks = 2;

        /// <summary>
        /// Which look a room with no tenant wears: fixed by its id, so it is the same after a load and
        /// two built side by side usually differ. Nothing in the simulation depends on it.
        /// </summary>
        public static int CommonLook(int roomId)
        {
            uint h = (uint)roomId * 2654435761u;
            h ^= h >> 15;
            return 1 + (int)(h % CommonLooks);
        }

        /// <summary>
        /// Whether a room with no tenant has its lights on. The security post, the clinic and the hydroponics bay (its grow lights) never close. So do the power and water plants and the data relay.
        /// The lobbies and the maintenance bay are lit from 05:00 to 23:00, and the garden by its daylight
        /// lamps from 06:00 to 21:00 or whenever somebody is in it.
        /// </summary>
        public static bool CommonRoomLit(string blueprintId, int hour, int visitors)
        {
            Kind kind;
            TryKind(blueprintId, out kind);
            switch (kind)
            {
                case Kind.SecurityPost:
                case Kind.Clinic:
                case Kind.Hydroponics:
                case Kind.PowerPlant:
                case Kind.WaterPlant:
                case Kind.DataRelay: return true;
                case Kind.Garden: return visitors > 0 || (hour >= 6 && hour < 21);
                default: return hour >= 5 && hour < 23;
            }
        }

        /// <summary>A new room body. Its origin is the room's left end at floor level.</summary>
        public static GameObject Create(Transform parent, int column, int floor, float z, Mesh mesh)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(column * WorldSpace.CellSize, WorldSpace.FloorY(floor), z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>
        /// The picture for a room as it is now. Vacant and unreachable rooms are bare and look the
        /// same whatever interior they had. A let room with no interior (from a save made before
        /// there were any) shows the first one.
        /// </summary>
        public static Mesh MeshFor(string blueprintId, int interior, CelState state, bool occupantsPresent, int width, float height, bool mirrored = false)
        {
            Kind kind;
            TryKind(blueprintId, out kind);
            // A room with no tenant is never bare, and its light follows the time of day. One nobody can
            // reach is still shown red, except the two lobbies: they are halls with no door of their own.
            bool common = IsCommon(kind);
            if (common) state = kind != Kind.Lobby && kind != Kind.SkyLobby && (state == CelState.Unreachable || state == CelState.Broken) ? state : CelState.Occupied;
            bool bare = state == CelState.Vacant || state == CelState.Unreachable;
            int style = bare ? 0 : Mathf.Clamp(interior, 1, IsShop(kind) ? 4 : kind == Kind.Lobby ? 1 : common ? CommonLooks : 6);
            bool lit = !bare && occupantsPresent && state != CelState.Broken;
            int key = ((((width * 64 + (int)kind) * 8 + style) * 8 + (int)state) * 2 + (lit ? 1 : 0)) * 2 + (mirrored ? 1 : 0);
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;

            bool stepped = DoorSteps(width, mirrored);
            Builder built = Build(kind, style, state, lit, width, height, stepped);
            if (mirrored && !stepped) built.MirrorAcross(width * WorldSpace.CellSize);
            mesh = built.ToMesh("Cel " + kind + " " + style + " " + state + (lit ? " lit " : " dim ") + width + (mirrored ? " flipped" : ""));
            Meshes[key] = mesh;
            return mesh;
        }

        private static Palette PaletteFor(Kind kind, CelState state)
        {
            var p = new Palette
            {
                Ceiling = new Color32(196, 232, 244, 255), Wall = new Color32(112, 168, 214, 255), Wainscot = new Color32(74, 118, 170, 255),
                Floor = new Color32(54, 74, 104, 255), Trim = new Color32(236, 248, 252, 255), Lamp = new Color32(255, 250, 214, 255),
                Glass = new Color32(30, 40, 78, 255), Glow = new Color32(130, 214, 232, 255), Desk = new Color32(214, 222, 230, 255),
                Screen = new Color32(92, 240, 220, 255), Door = new Color32(168, 186, 204, 255), Plant = new Color32(86, 178, 112, 255),
                Wood = new Color32(172, 130, 92, 255), Paper = new Color32(240, 244, 248, 255), Furnished = true, LightsOn = true,
            };
            // Each kind keeps the colour its plain box had, so it is known at a glance.
            if (kind == Kind.Apartment)
            {
                p.Ceiling = new Color32(212, 242, 214, 255); p.Wall = new Color32(124, 194, 134, 255); p.Wainscot = new Color32(82, 148, 98, 255);
                p.Floor = new Color32(52, 92, 66, 255); p.Plant = new Color32(36, 108, 62, 255);
            }
            else if (kind == Kind.FoodCounter)
            {
                p.Ceiling = new Color32(248, 214, 232, 255); p.Wall = new Color32(212, 122, 172, 255); p.Wainscot = new Color32(166, 82, 132, 255);
                p.Floor = new Color32(104, 48, 82, 255);
            }
            else if (kind == Kind.Lobby)
            {
                p.Ceiling = new Color32(250, 246, 222, 255); p.Wall = new Color32(234, 226, 188, 255); p.Wainscot = new Color32(198, 184, 140, 255);
                p.Floor = new Color32(120, 108, 84, 255); p.Glass = new Color32(36, 48, 86, 255); p.Plant = new Color32(62, 150, 90, 255);
            }
            else if (kind == Kind.SkyLobby)
            {
                p.Ceiling = new Color32(232, 244, 246, 255); p.Wall = new Color32(186, 214, 220, 255); p.Wainscot = new Color32(128, 168, 180, 255);
                p.Floor = new Color32(70, 98, 112, 255); p.Glass = new Color32(26, 34, 72, 255); p.Plant = new Color32(62, 150, 90, 255);
            }
            else if (kind == Kind.Garden)
            {
                p.Ceiling = new Color32(226, 246, 236, 255); p.Wall = new Color32(170, 222, 200, 255); p.Wainscot = new Color32(120, 96, 70, 255);
                p.Floor = new Color32(72, 56, 42, 255); p.Plant = new Color32(64, 164, 84, 255); p.Wood = new Color32(160, 118, 80, 255);
            }
            else if (kind == Kind.SecurityPost)
            {
                p.Ceiling = new Color32(190, 204, 226, 255); p.Wall = new Color32(82, 104, 150, 255); p.Wainscot = new Color32(52, 68, 108, 255);
                p.Floor = new Color32(34, 42, 68, 255); p.Desk = new Color32(150, 164, 188, 255);
            }
            else if (kind == Kind.Clinic)
            {
                p.Ceiling = new Color32(250, 252, 252, 255); p.Wall = new Color32(214, 238, 234, 255); p.Wainscot = new Color32(138, 204, 196, 255);
                p.Floor = new Color32(84, 130, 128, 255); p.Desk = new Color32(244, 248, 248, 255);
            }
            else if (kind == Kind.MaintenanceBay)
            {
                p.Ceiling = new Color32(214, 208, 196, 255); p.Wall = new Color32(158, 150, 136, 255); p.Wainscot = new Color32(112, 106, 98, 255);
                p.Floor = new Color32(62, 60, 58, 255); p.Desk = new Color32(196, 190, 178, 255);
            }
            else if (kind == Kind.ProvisionsShop)
            {
                p.Ceiling = new Color32(252, 224, 214, 255); p.Wall = new Color32(226, 134, 128, 255); p.Wainscot = new Color32(176, 92, 96, 255);
                p.Floor = new Color32(112, 52, 60, 255);
            }
            else if (kind == Kind.Lounge)
            {
                p.Ceiling = new Color32(232, 214, 250, 255); p.Wall = new Color32(160, 112, 204, 255); p.Wainscot = new Color32(114, 76, 160, 255);
                p.Floor = new Color32(70, 46, 104, 255);
            }
            else if (kind == Kind.Restaurant)
            {
                // Mulberry walls over dark wood, lit warm: somewhere to sit down to eat.
                p.Ceiling = new Color32(250, 234, 212, 255); p.Wall = new Color32(132, 62, 100, 255); p.Wainscot = new Color32(128, 86, 62, 255);
                p.Floor = new Color32(62, 36, 42, 255); p.Wood = new Color32(160, 110, 72, 255); p.Desk = new Color32(206, 212, 218, 255);
            }
            else if (kind == Kind.Club)
            {
                // Near dark, so the neon is what shows.
                p.Ceiling = new Color32(104, 84, 160, 255); p.Wall = new Color32(54, 42, 104, 255); p.Wainscot = new Color32(38, 30, 78, 255);
                p.Floor = new Color32(22, 18, 48, 255); p.Trim = new Color32(196, 150, 255, 255); p.Lamp = new Color32(214, 180, 255, 255);
                p.Desk = new Color32(84, 70, 140, 255); p.Wood = new Color32(70, 56, 110, 255); p.Door = new Color32(120, 104, 170, 255);
            }
            else if (kind == Kind.Gym)
            {
                // Charcoal with a lime rail and rubber floor.
                p.Ceiling = new Color32(226, 234, 216, 255); p.Wall = new Color32(108, 120, 132, 255); p.Wainscot = new Color32(72, 82, 96, 255);
                p.Floor = new Color32(38, 44, 54, 255); p.Trim = new Color32(200, 240, 96, 255); p.Screen = new Color32(200, 240, 96, 255);
                p.Desk = new Color32(204, 212, 218, 255);
            }
            else if (kind == Kind.Theatre)
            {
                // Midnight blue and gilt; the red is kept for the curtains and the seats.
                p.Ceiling = new Color32(238, 226, 192, 255); p.Wall = new Color32(46, 62, 124, 255); p.Wainscot = new Color32(32, 42, 90, 255);
                p.Floor = new Color32(22, 28, 60, 255); p.Trim = new Color32(250, 214, 120, 255); p.Wood = new Color32(136, 96, 66, 255);
                p.Glass = new Color32(20, 26, 62, 255);
            }
            else if (kind == Kind.MarketHall)
            {
                // The provisions shop's coral, paler and warmer, with a stone floor.
                p.Ceiling = new Color32(252, 236, 214, 255); p.Wall = new Color32(234, 156, 124, 255); p.Wainscot = new Color32(184, 108, 90, 255);
                p.Floor = new Color32(104, 72, 66, 255); p.Wood = new Color32(176, 132, 90, 255);
            }
            else if (kind == Kind.Outfitter)
            {
                p.Ceiling = new Color32(232, 236, 248, 255); p.Wall = new Color32(122, 142, 184, 255); p.Wainscot = new Color32(84, 98, 142, 255);
                p.Floor = new Color32(46, 54, 88, 255); p.Wood = new Color32(150, 110, 78, 255);
            }
            else if (kind == Kind.Bookshop)
            {
                p.Ceiling = new Color32(244, 236, 212, 255); p.Wall = new Color32(92, 134, 104, 255); p.Wainscot = new Color32(126, 90, 62, 255);
                p.Floor = new Color32(60, 42, 34, 255); p.Wood = new Color32(156, 110, 74, 255);
            }
            else if (kind == Kind.LoadingDock)
            {
                p.Ceiling = new Color32(214, 214, 206, 255); p.Wall = new Color32(150, 156, 150, 255); p.Wainscot = new Color32(104, 110, 106, 255);
                p.Floor = new Color32(58, 60, 58, 255); p.Desk = new Color32(190, 194, 188, 255);
            }
            else if (kind == Kind.Storage)
            {
                p.Ceiling = new Color32(222, 212, 192, 255); p.Wall = new Color32(176, 160, 130, 255); p.Wainscot = new Color32(128, 114, 90, 255);
                p.Floor = new Color32(66, 58, 48, 255); p.Desk = new Color32(204, 196, 178, 255);
            }
            else if (kind == Kind.Hydroponics)
            {
                p.Ceiling = new Color32(214, 186, 240, 255); p.Wall = new Color32(70, 128, 120, 255); p.Wainscot = new Color32(44, 88, 90, 255);
                p.Floor = new Color32(32, 58, 62, 255); p.Desk = new Color32(196, 226, 220, 255); p.Glow = new Color32(214, 140, 255, 255);
            }
            else if (kind == Kind.PowerPlant)
            {
                p.Ceiling = new Color32(220, 210, 190, 255); p.Wall = new Color32(150, 134, 112, 255); p.Wainscot = new Color32(104, 90, 74, 255);
                p.Floor = new Color32(56, 48, 42, 255); p.Desk = new Color32(196, 186, 168, 255); p.Glow = new Color32(255, 214, 90, 255);
            }
            else if (kind == Kind.WaterPlant)
            {
                p.Ceiling = new Color32(214, 238, 244, 255); p.Wall = new Color32(96, 150, 170, 255); p.Wainscot = new Color32(60, 106, 130, 255);
                p.Floor = new Color32(36, 62, 80, 255); p.Desk = new Color32(208, 228, 236, 255); p.Glow = new Color32(120, 220, 255, 255);
            }
            else if (kind == Kind.Pharmacy)
            {
                p.Ceiling = new Color32(252, 232, 232, 255); p.Wall = new Color32(228, 150, 160, 255); p.Wainscot = new Color32(180, 104, 120, 255);
                p.Floor = new Color32(116, 62, 78, 255);
            }
            else if (kind == Kind.Sanitation)
            {
                p.Ceiling = new Color32(212, 220, 200, 255); p.Wall = new Color32(128, 148, 118, 255); p.Wainscot = new Color32(86, 106, 82, 255);
                p.Floor = new Color32(46, 58, 46, 255); p.Desk = new Color32(194, 204, 186, 255); p.Glow = new Color32(150, 240, 150, 255);
            }
            else if (kind == Kind.Kitchen)
            {
                p.Ceiling = new Color32(250, 236, 210, 255); p.Wall = new Color32(214, 168, 112, 255); p.Wainscot = new Color32(166, 116, 72, 255);
                p.Floor = new Color32(96, 66, 44, 255); p.Desk = new Color32(226, 226, 220, 255); p.Glow = new Color32(255, 196, 110, 255);
            }
            else if (kind == Kind.TradeSchool)
            {
                p.Ceiling = new Color32(246, 232, 204, 255); p.Wall = new Color32(206, 150, 96, 255); p.Wainscot = new Color32(120, 110, 112, 255);
                p.Floor = new Color32(70, 62, 66, 255); p.Desk = new Color32(196, 204, 210, 255); p.Screen = new Color32(255, 214, 120, 255);
            }
            else if (kind == Kind.University)
            {
                p.Ceiling = new Color32(232, 236, 250, 255); p.Wall = new Color32(96, 110, 168, 255); p.Wainscot = new Color32(120, 84, 66, 255);
                p.Floor = new Color32(58, 40, 44, 255); p.Desk = new Color32(196, 150, 104, 255); p.Screen = new Color32(150, 230, 255, 255);
            }
            else if (kind == Kind.OwnersResidence)
            {
                p.Ceiling = new Color32(250, 238, 214, 255); p.Wall = new Color32(132, 70, 84, 255); p.Wainscot = new Color32(84, 50, 58, 255);
                p.Floor = new Color32(52, 34, 38, 255); p.Desk = new Color32(226, 216, 200, 255); p.Screen = new Color32(214, 186, 132, 255); p.Glow = new Color32(196, 150, 110, 255);
            }
            else if (IsFinance(kind))
            {
                // Dark green walls, pale stone and brass: money kept quietly.
                p.Ceiling = new Color32(232, 236, 222, 255); p.Wall = new Color32(58, 104, 92, 255); p.Wainscot = new Color32(40, 70, 64, 255);
                p.Floor = new Color32(30, 44, 42, 255); p.Desk = new Color32(222, 214, 196, 255); p.Screen = new Color32(132, 240, 170, 255); p.Wood = new Color32(150, 104, 70, 255);
            }
            else if (kind == Kind.DataHall)
            {
                // Cold grey-blue with a pale cyan on the racks' faces.
                p.Ceiling = new Color32(196, 208, 222, 255); p.Wall = new Color32(74, 92, 118, 255); p.Wainscot = new Color32(44, 56, 76, 255);
                p.Floor = new Color32(26, 32, 44, 255); p.Desk = new Color32(128, 144, 166, 255); p.Door = new Color32(110, 124, 146, 255); p.Screen = new Color32(120, 232, 240, 255);
            }
            else if (kind == Kind.DataRelay)
            {
                // Deep teal, so it is not taken for the owner's data hall.
                p.Ceiling = new Color32(198, 224, 228, 255); p.Wall = new Color32(54, 108, 120, 255); p.Wainscot = new Color32(36, 74, 88, 255);
                p.Floor = new Color32(20, 40, 52, 255); p.Desk = new Color32(152, 178, 188, 255); p.Screen = new Color32(120, 236, 240, 255); p.Glow = new Color32(255, 214, 90, 255);
            }
            else if (kind == Kind.Vault)
            {
                p.Ceiling = new Color32(206, 212, 220, 255); p.Wall = new Color32(104, 114, 130, 255); p.Wainscot = new Color32(70, 78, 92, 255);
                p.Floor = new Color32(40, 44, 54, 255); p.Desk = new Color32(150, 160, 174, 255); p.Door = new Color32(120, 130, 146, 255);
            }
            else if (kind == Kind.Gallery)
            {
                p.Ceiling = new Color32(250, 250, 246, 255); p.Wall = new Color32(226, 224, 216, 255); p.Wainscot = new Color32(176, 172, 162, 255);
                p.Floor = new Color32(96, 78, 62, 255); p.Wood = new Color32(150, 104, 70, 255);
            }
            else if (kind == Kind.ElevatedRail)
            {
                p.Ceiling = new Color32(240, 244, 240, 255); p.Wall = new Color32(184, 200, 196, 255); p.Wainscot = new Color32(120, 146, 144, 255);
                p.Floor = new Color32(60, 80, 82, 255); p.Glass = new Color32(28, 36, 70, 255); p.Desk = new Color32(214, 226, 226, 255);
            }
            else if (kind == Kind.Skybridge)
            {
                p.Ceiling = new Color32(236, 244, 248, 255); p.Wall = new Color32(170, 196, 214, 255); p.Wainscot = new Color32(110, 136, 160, 255);
                p.Floor = new Color32(56, 72, 96, 255); p.Glass = new Color32(24, 30, 66, 255);
            }
            else if (kind == Kind.AirTaxiDeck)
            {
                p.Ceiling = new Color32(244, 236, 222, 255); p.Wall = new Color32(196, 176, 150, 255); p.Wainscot = new Color32(140, 118, 100, 255);
                p.Floor = new Color32(72, 62, 60, 255); p.Glass = new Color32(24, 30, 66, 255); p.Desk = new Color32(226, 220, 210, 255);
            }
            else if (kind == Kind.DockingPort)
            {
                p.Ceiling = new Color32(226, 232, 244, 255); p.Wall = new Color32(140, 154, 190, 255); p.Wainscot = new Color32(94, 106, 146, 255);
                p.Floor = new Color32(50, 58, 86, 255); p.Glass = new Color32(22, 28, 64, 255); p.Desk = new Color32(210, 218, 232, 255);
            }
            else if (kind == Kind.HomeCrew)
            {
                // The ladder of homes: steel and orange for the crew, teal for technicians, warm wood and cream for professionals, emerald and plum for researchers.
                p.Ceiling = new Color32(206, 212, 200, 255); p.Wall = new Color32(136, 150, 128, 255); p.Wainscot = new Color32(92, 100, 98, 255);
                p.Floor = new Color32(52, 56, 56, 255); p.Wood = new Color32(128, 136, 140, 255); p.Plant = new Color32(36, 108, 62, 255);
            }
            else if (kind == Kind.HomeStudio)
            {
                p.Ceiling = new Color32(208, 240, 232, 255); p.Wall = new Color32(104, 186, 166, 255); p.Wainscot = new Color32(64, 134, 124, 255);
                p.Floor = new Color32(40, 84, 80, 255); p.Plant = new Color32(36, 108, 62, 255);
            }
            else if (kind == Kind.HomeSuite)
            {
                p.Ceiling = new Color32(244, 244, 220, 255); p.Wall = new Color32(150, 198, 132, 255); p.Wainscot = new Color32(178, 150, 104, 255);
                p.Floor = new Color32(110, 84, 58, 255); p.Trim = new Color32(250, 236, 180, 255); p.Plant = new Color32(36, 108, 62, 255);
            }
            else if (kind == Kind.HomeResidence)
            {
                p.Ceiling = new Color32(232, 226, 246, 255); p.Wall = new Color32(72, 140, 114, 255); p.Wainscot = new Color32(92, 70, 118, 255);
                p.Floor = new Color32(58, 40, 70, 255); p.Trim = new Color32(250, 216, 130, 255); p.Plant = new Color32(60, 170, 90, 255);
                p.Glow = new Color32(196, 160, 255, 255);
            }
            else if (kind == Kind.TransitStation)
            {
                p.Ceiling = new Color32(236, 240, 244, 255); p.Wall = new Color32(170, 184, 200, 255); p.Wainscot = new Color32(116, 132, 152, 255);
                p.Floor = new Color32(62, 72, 88, 255); p.Glass = new Color32(28, 36, 70, 255); p.Desk = new Color32(214, 222, 230, 255);
            }
            else if (kind == Kind.ParkingGarage)
            {
                p.Ceiling = new Color32(206, 208, 214, 255); p.Wall = new Color32(120, 126, 140, 255); p.Wainscot = new Color32(84, 90, 104, 255);
                p.Floor = new Color32(48, 50, 58, 255); p.Desk = new Color32(196, 200, 210, 255);
            }
            switch (state)
            {
                case CelState.Vacant:
                    p.Ceiling = new Color32(104, 108, 116, 255); p.Wall = new Color32(84, 88, 98, 255); p.Wainscot = new Color32(66, 70, 80, 255);
                    p.Floor = new Color32(48, 50, 58, 255); p.Trim = new Color32(120, 124, 132, 255); p.Lamp = new Color32(128, 130, 134, 255);
                    p.Glass = new Color32(36, 40, 56, 255); p.Glow = new Color32(80, 92, 112, 255); p.Door = new Color32(100, 104, 114, 255);
                    p.Furnished = false; p.LightsOn = false;
                    break;
                case CelState.Warned:
                    p.Ceiling = new Color32(255, 240, 150, 255); p.Wall = new Color32(240, 212, 56, 255); p.Wainscot = new Color32(196, 164, 34, 255);
                    p.Floor = new Color32(116, 96, 30, 255); p.Door = new Color32(250, 226, 130, 255);
                    break;
                case CelState.MovingOut:
                    p.Ceiling = new Color32(255, 196, 120, 255); p.Wall = new Color32(232, 138, 40, 255); p.Wainscot = new Color32(182, 100, 26, 255);
                    p.Floor = new Color32(108, 62, 24, 255); p.Door = new Color32(248, 176, 100, 255);
                    break;
                case CelState.Unreachable:
                    p.Ceiling = new Color32(176, 72, 72, 255); p.Wall = new Color32(146, 42, 46, 255); p.Wainscot = new Color32(112, 30, 36, 255);
                    p.Floor = new Color32(66, 22, 28, 255); p.Lamp = new Color32(150, 110, 110, 255); p.Glow = new Color32(150, 100, 110, 255);
                    p.Door = new Color32(170, 100, 104, 255); p.Furnished = false; p.LightsOn = false;
                    break;
            }
            return p;
        }

        private static Builder Build(Kind kind, int style, CelState state, bool lit, int width, float height, bool doorStepped = false, long contents = 0)
        {
            Palette p = PaletteFor(kind, state);
            var b = new Builder();
            Color32 rail = p.Trim;
            if (p.Furnished && !lit)
            {
                // Nobody in: everything shaded down, lamps and screens off. A tenant in trouble is
                // shaded less and keeps a bright rail, so its yellow or orange still reads.
                bool alarmed = state == CelState.Warned || state == CelState.MovingOut;
                b.Shade = alarmed ? new Color(0.66f, 0.62f, 0.62f) : new Color(0.44f, 0.48f, 0.62f);
                if (alarmed) rail = p.Wall;
                p.LightsOn = false;
                p.Lamp = new Color32(120, 128, 140, 255);
                p.Screen = new Color32(52, 66, 90, 255);
            }

            const float inset = 0.04f;
            float left = inset, right = width * WorldSpace.CellSize - inset, top = height;
            float inner = left + Line, innerRight = right - Line, ceiling = top - Line;

            // Shell: outline, then the wall in three flat bands and the floor strip.
            b.Rect(left, 0f, right, top, Ink);
            b.Rect(inner, Line, innerRight, ceiling, p.Wall);
            b.Rect(inner, ceiling - 0.2f, innerRight, ceiling, p.Ceiling);
            b.Rect(inner, Line, innerRight, 0.42f, p.Wainscot);
            if (p.Furnished && !lit && (state == CelState.Warned || state == CelState.MovingOut))
                b.Unshaded(inner, 0.42f, innerRight, 0.42f + Line * 1.6f, rail);
            else b.Rect(inner, 0.42f, innerRight, 0.42f + Line * 0.8f, rail);
            b.Rect(inner, Line, innerRight, 0.11f, p.Floor);

            // Ceiling light strips with chamfered ends.
            for (float x = 0.28f; x + 0.8f <= right - 0.1f; x += 1.3f)
                b.Panel(x, ceiling - 0.1f, x + 0.8f, ceiling - 0.04f, 0.03f, p.Lamp);

            // The interiors are laid out for the four-cell office and the three-cell apartment and counter.
            int furnitureFrom = b.VertexCount;
            switch (kind)
            {
                case Kind.Apartment: Apartment(b, p, style); break;
                case Kind.HomeCrew: HomeCrew(b, p, style); break;
                case Kind.HomeStudio: HomeStudio(b, p, style); break;
                case Kind.HomeSuite: HomeSuite(b, p, style); break;
                case Kind.HomeResidence: HomeResidence(b, p, style); break;
                case Kind.FoodCounter: FoodCounter(b, p, style); break;
                case Kind.Lobby: Lobby(b, p, lit, width, top); break;
                case Kind.SkyLobby: SkyLobby(b, p, lit, width, style); break;
                case Kind.Garden: Garden(b, p, lit, width, style); break;
                case Kind.SecurityPost: SecurityPost(b, p, width, style); break;
                case Kind.Clinic: Clinic(b, p, width, style); break;
                case Kind.MaintenanceBay: MaintenanceBay(b, p, width, style); break;
                case Kind.ProvisionsShop: ProvisionsShop(b, p, style); break;
                case Kind.Lounge: Lounge(b, p, style); break;
                case Kind.LoadingDock: LoadingDock(b, p, width, style); break;
                case Kind.Storage: Storage(b, p, width, style); break;
                case Kind.Hydroponics: Hydroponics(b, p, width, style); break;
                case Kind.PowerPlant: PowerPlant(b, p, width, style); break;
                case Kind.WaterPlant: WaterPlant(b, p, width, style); break;
                case Kind.Pharmacy: Pharmacy(b, p, style); break;
                case Kind.Sanitation: Sanitation(b, p, width, style); break;
                case Kind.ParkingGarage: ParkingGarage(b, p, width, style); break;
                case Kind.TransitStation: TransitStation(b, p, width, style); break;
                case Kind.DockingPort: DockingPort(b, p, lit, width, style); break;
                case Kind.TradeSchool: TradeSchool(b, p, width, style); break;
                case Kind.University: University(b, p, width, style); break;
                case Kind.OwnersResidence: OwnersResidence(b, p, width, contents); break;
                case Kind.Gallery: Gallery(b, p, width, contents); break;
                case Kind.Vault: Vault(b, p, width, contents); break;
                case Kind.DataHall: DataHall(b, p, width, contents); break;
                case Kind.ElevatedRail: ElevatedRail(b, p, lit, width, style); break;
                case Kind.Skybridge: Skybridge(b, p, lit, width, style); break;
                case Kind.AirTaxiDeck: AirTaxiDeck(b, p, lit, width, style); break;
                case Kind.Kitchen: Kitchen(b, p, width, style); break;
                case Kind.DataRelay: DataRelay(b, p, width, style); break;
                case Kind.OfficeSystemsOps: if (style == 0) Bare(b, p, right); else if (style % 2 == 0) OpsMap(b, p); else OpsWall(b, p); break;
                case Kind.Restaurant: Restaurant(b, p, style, right); break;
                case Kind.Club: Club(b, p, style, right); break;
                case Kind.Gym: Gym(b, p, style, right); break;
                case Kind.Theatre: Theatre(b, p, style, right); break;
                case Kind.MarketHall: MarketHall(b, p, style, right); break;
                case Kind.Outfitter: Outfitter(b, p, style, right); break;
                case Kind.Bookshop: Bookshop(b, p, style); break;
                case Kind.OfficeConstruction:
                case Kind.OfficeCivil:
                case Kind.OfficeSoftware:
                case Kind.OfficeMarketing:
                case Kind.Lab:
                case Kind.OfficeMedical:
                case Kind.OfficeAutomotive:
                case Kind.OfficeRepair: SectorOffice(b, p, kind, style, right); break;
                case Kind.OfficeBank:
                case Kind.OfficeBrokerage:
                case Kind.OfficeInvestment: if (style == 0) Bare(b, p, right); else FinanceOffice(b, p, kind, style); break;
                default: Office(b, p, style, right); break;
            }

            // The two lobbies, the transit station and the docking port are open halls; the garden draws its own gate.
            int doorColumn = doorStepped ? DoorColumn + 1 : DoorColumn;
            if (doorStepped) b.StepRight(furnitureFrom);
            if (kind != Kind.Lobby && kind != Kind.SkyLobby && kind != Kind.Garden && kind != Kind.TransitStation && kind != Kind.DockingPort && kind != Kind.ElevatedRail && kind != Kind.AirTaxiDeck && kind != Kind.Skybridge) Door(b, p, doorColumn);
            if (state == CelState.Broken) OutOfOrder(b, width, top, doorColumn);
            return b;
        }

        private static void Door(Builder b, Palette p, int column)
        {
            float x = (column + 0.5f) * WorldSpace.CellSize;
            b.Panel(x - 0.27f, 0f, x + 0.27f, 1.0f, 0.09f, p.Trim);
            b.Panel(x - 0.2f, 0.02f, x + 0.2f, 0.92f, 0.06f, p.Door);
            b.Panel(x - 0.11f, 0.62f, x + 0.11f, 0.8f, 0.05f, p.Glass);
            b.Rect(x - Line * 0.5f, 0.04f, x + Line * 0.5f, 0.58f, Ink);
            b.Rect(x + 0.06f, 0.44f, x + 0.12f, 0.48f, Ink);
        }

        // ---- Pieces ----

        /// <summary>A window on the night sky, a planet's limb in its lower left and a few stars.</summary>
        private static void Viewport(Builder b, Palette p, float x0, float x1, float y0, float y1)
        {
            b.Panel(x0, y0, x1, y1, 0.1f, p.Glass);
            float w = Mathf.Min(x1 - x0 - 0.04f, 0.6f), h = y1 - y0;
            b.Polygon(p.Glow, new Vector2(x0 + 0.02f, y0 + 0.02f), new Vector2(x0 + 0.02f + w, y0 + 0.02f), new Vector2(x0 + w * 0.82f, y0 + h * 0.26f),
                      new Vector2(x0 + w * 0.48f, y0 + h * 0.43f), new Vector2(x0 + 0.02f, y0 + h * 0.51f));
            float span = x1 - x0;
            foreach (var star in new[] { new Vector2(0.42f, 0.77f), new Vector2(0.62f, 0.34f), new Vector2(0.78f, 0.69f), new Vector2(0.88f, 0.2f) })
                b.Rect(x0 + span * star.x, y0 + h * star.y, x0 + span * star.x + 0.025f, y0 + h * star.y + 0.025f, p.Trim);
        }

        private static void Display(Builder b, Palette p, float x0, float y0, float x1, float y1)
        {
            b.Panel(x0, y0, x1, y1, 0.05f, p.Glass);
            if (!p.LightsOn) return;
            b.Rect(x0 + 0.07f, y0 + 0.22f, x0 + 0.46f, y0 + 0.25f, p.Screen);
            b.Rect(x0 + 0.07f, y0 + 0.14f, x0 + 0.36f, y0 + 0.17f, p.Glow);
            b.Rect(x0 + 0.07f, y0 + 0.06f, x0 + 0.54f, y0 + 0.09f, p.Glow);
        }

        private static void Octagon(Builder b, float x, float y, float r, Color32 colour)
        {
            float c = r * 0.42f;
            b.Polygon(colour, new Vector2(x - c, y - r), new Vector2(x + c, y - r), new Vector2(x + r, y - c), new Vector2(x + r, y + c),
                      new Vector2(x + c, y + r), new Vector2(x - c, y + r), new Vector2(x - r, y + c), new Vector2(x - r, y - c));
        }

        /// <summary>Three shelves of binders or books, floor to lamp.</summary>
        private static void Shelves(Builder b, Palette p, float x0, int across)
        {
            b.Panel(x0, 0.11f, x0 + across * 0.093f + 0.113f, 1.04f, 0.02f, p.Wood);
            Color32[] spines = { p.Paper, p.Glow, p.Wainscot, p.Desk };
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float y = 0.18f + shelf * 0.29f;
                b.Rect(x0 + 0.04f, y, x0 + across * 0.093f + 0.073f, y + 0.22f, Ink);
                for (int i = 0; i < across; i++)
                {
                    if ((i + shelf * 2) % 7 == 3) continue;
                    float x = x0 + 0.06f + i * 0.093f;
                    b.Rect(x, y + 0.01f, x + 0.07f, y + ((i + shelf) % 3 == 0 ? 0.16f : 0.2f), spines[(i + shelf) % spines.Length]);
                }
            }
        }

        /// <summary>A potted plant centred on <paramref name="x"/>.</summary>
        private static void Plant(Builder b, Palette p, float x, float size)
        {
            Octagon(b, x, 0.11f + 0.36f * size, 0.14f * size + Line, Ink);
            Octagon(b, x, 0.11f + 0.36f * size, 0.14f * size, p.Plant);
            Octagon(b, x - 0.07f * size, 0.11f + 0.52f * size, 0.09f * size, p.Plant);
            Octagon(b, x + 0.06f * size, 0.11f + 0.57f * size, 0.08f * size, p.Plant);
            b.Panel(x - 0.08f * size, 0.11f, x + 0.08f * size, 0.11f + 0.2f * size, 0.02f, p.Wood);
        }

        /// <summary>A chair whose back is at <paramref name="x"/>, facing +1 to the right or -1 to the left.</summary>
        private static void Chair(Builder b, Palette p, float x, float facing)
        {
            b.Panel(Mathf.Min(x, x + facing * 0.09f), 0.24f, Mathf.Max(x, x + facing * 0.09f), 0.56f, 0.03f, p.Wainscot);
            b.Panel(Mathf.Min(x, x + facing * 0.24f), 0.24f, Mathf.Max(x, x + facing * 0.24f), 0.31f, 0.02f, p.Wainscot);
            b.Rect(x + facing * 0.12f - 0.02f, 0.11f, x + facing * 0.12f + 0.02f, 0.24f, Ink);
        }

        /// <summary>A screen on a short stand, standing on a surface at height <paramref name="y"/>.</summary>
        private static void Monitor(Builder b, Palette p, float x, float y)
        {
            b.Rect(x - 0.02f, y - 0.04f, x + 0.02f, y, Ink);
            b.Panel(x - 0.14f, y - 0.01f, x + 0.14f, y + 0.17f, 0.02f, p.Screen);
        }

        /// <summary>A desk with a screen and a chair. <paramref name="x"/> is the chair's end; facing is +1 to the right, -1 to the left.</summary>
        private static void Desk(Builder b, Palette p, float x, float facing)
        {
            Chair(b, p, x, facing);
            // Desk top and its far leg.
            float a0 = x + facing * 0.2f, a1 = x + facing * 0.8f;
            b.Panel(Mathf.Min(a0, a1), 0.37f, Mathf.Max(a0, a1), 0.45f, 0.02f, p.Desk);
            float leg = x + facing * 0.72f;
            b.Rect(leg - 0.025f, 0.11f, leg + 0.025f, 0.37f, Ink);
            Monitor(b, p, x + facing * 0.6f, 0.49f);
        }

        /// <summary>Flat polygons stacked in the order they are added.</summary>
        private sealed class Builder
        {
            /// <summary>Multiplies every colour added from now on: how an empty office is shaded down.</summary>
            public Color Shade = Color.white;

            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Color> _colours = new List<Color>();
            private readonly List<int> _triangles = new List<int>();
            /// <summary>Where the drawing starts in the world: a room is built at its own origin, a floor shell in place.</summary>
            public Vector3 Offset;
            private int _layer;

            /// <summary>How many shapes are already stacked; set it back to start a separate piece on the same plane.</summary>
            public int Layer { get { return _layer; } set { _layer = value; } }

            /// <summary>A convex, or fan-friendly, polygon given in order round its edge.</summary>
            public void Polygon(Color32 colour, params Vector2[] points)
            {
                Color c = (Color)colour * Shade;
                // Vertex colours reach the shader as they are, so convert them here in a linear project.
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
                int first = _vertices.Count;
                float z = -Step * _layer++;
                for (int i = 0; i < points.Length; i++)
                {
                    _vertices.Add(new Vector3(points[i].x, points[i].y, z) + Offset);
                    _colours.Add(c);
                }
                for (int i = 1; i + 1 < points.Length; i++)
                {
                    _triangles.Add(first);
                    _triangles.Add(first + i + 1);
                    _triangles.Add(first + i);
                }
            }

            public void Rect(float x0, float y0, float x1, float y1, Color32 colour)
            {
                Polygon(colour, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1));
            }

            /// <summary>A rectangle that keeps its full colour whatever the shade.</summary>
            public void Unshaded(float x0, float y0, float x1, float y1, Color32 colour)
            {
                Color shade = Shade;
                Shade = Color.white;
                Rect(x0, y0, x1, y1, colour);
                Shade = shade;
            }

            /// <summary>A shape with cut corners and a dark outline: the common form of the whole room.</summary>
            public void Panel(float x0, float y0, float x1, float y1, float corner, Color32 fill)
            {
                // A room is drawn from its own floor at zero, so the outline stops there and never spills under it.
                // Shapes drawn in place below ground start under zero, and their outline is left alone:
                // holding it at zero stretched it from the ground down to the shape.
                float outlineBottom = y0 >= 0f ? Mathf.Max(0f, y0 - Line) : y0 - Line;
                Chamfered(x0 - Line, outlineBottom, x1 + Line, y1 + Line, corner + Line * 0.4f, Ink);
                Chamfered(x0, y0, x1, y1, corner, fill);
            }

            private void Chamfered(float x0, float y0, float x1, float y1, float corner, Color32 colour)
            {
                float c = Mathf.Min(corner, Mathf.Min(x1 - x0, y1 - y0) * 0.45f);
                Polygon(colour, new Vector2(x0 + c, y0), new Vector2(x1 - c, y0), new Vector2(x1, y0 + c), new Vector2(x1, y1 - c),
                        new Vector2(x1 - c, y1), new Vector2(x0 + c, y1), new Vector2(x0, y1 - c), new Vector2(x0, y0 + c));
            }

            /// <summary>Writes the shapes into an existing mesh, keeping its index format.</summary>
            /// <summary>Forgets every shape so the builder can draw the next frame without new allocations.</summary>
            public void Clear()
            {
                _vertices.Clear(); _colours.Clear(); _triangles.Clear(); _layer = 0;
            }

            /// <summary>Closes the furniture drawn from this vertex on up to the left, for a room whose door has stepped one cell right.</summary>
            public void StepRight(int fromVertex)
            {
                for (int i = fromVertex; i < _vertices.Count; i++) { Vector3 v = _vertices[i]; v.x = SteppedX(v.x); _vertices[i] = v; }
            }

            /// <summary>Flips the picture left to right about a room of the given width, keeping faces turned the right way.</summary>
            public void MirrorAcross(float width)
            {
                for (int i = 0; i < _vertices.Count; i++) { Vector3 v = _vertices[i]; v.x = width - v.x; _vertices[i] = v; }
                for (int i = 0; i + 2 < _triangles.Count; i += 3) { int t = _triangles[i + 1]; _triangles[i + 1] = _triangles[i + 2]; _triangles[i + 2] = t; }
            }

            public int VertexCount { get { return _vertices.Count; } }

            public void Fill(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colours);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colours);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
