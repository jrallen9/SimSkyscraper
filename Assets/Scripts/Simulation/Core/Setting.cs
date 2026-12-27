using System.Globalization;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    /// <summary>
    /// The names of the setting (Docs/00_Context/SettingBrief.md): the city, the body that charters the tower, the
    /// currency, and the companies that take its offices. The owner chose them on 25 December 2026. They are words only:
    /// nothing in the simulation depends on them, and a save holds none of them.
    /// </summary>
    public static class Setting
    {
        public static string City { get { return Loc.T("setting.city"); } }
        public static string CharterBody { get { return Loc.T("setting.charter_body"); } }
        public static string CharterBodyShort { get { return Loc.T("setting.charter_body_short"); } }
        /// <summary>The currency. Named here and nowhere else, so a change of name is this one line: "36,000,000 ripples".</summary>
        public static string Currency { get { return Loc.T("setting.currency"); } }
        /// <summary>The companies named in the game's own text: who runs the elevated line, and who flies from the docking port.</summary>
        public static string RailCompany { get { return Loc.T("setting.rail_company"); } }
        public static string LaunchCompany { get { return Loc.T("setting.launch_company"); } }

        /// <summary>An amount as the game shows it where the currency is named: "36,000,000 ripples".</summary>
        public static string Money(long amount)
        {
            return Loc.T("setting.money", amount.ToString("N0", CultureInfo.InvariantCulture), Currency);
        }

        // Company names are a founder's name and a trade, the style the owner chose. Every founder name is invented.
        private static readonly LocList Founders = new LocList(
            "setting.founder_01",
            "setting.founder_02",
            "setting.founder_03",
            "setting.founder_04",
            "setting.founder_05",
            "setting.founder_06",
            "setting.founder_07",
            "setting.founder_08",
            "setting.founder_09",
            "setting.founder_10",
            "setting.founder_11",
            "setting.founder_12",
            "setting.founder_13",
            "setting.founder_14",
            "setting.founder_15",
            "setting.founder_16",
            "setting.founder_17",
            "setting.founder_18",
            "setting.founder_19",
            "setting.founder_20",
            "setting.founder_21",
            "setting.founder_22",
            "setting.founder_23",
            "setting.founder_24",
            "setting.founder_25");

        private static string[] Trades(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return new[] { Loc.T("setting.trade_construction_1"), Loc.T("setting.trade_construction_2"), Loc.T("setting.trade_construction_3") };
                case SectorKind.CivilEngineering: return new[] { Loc.T("setting.trade_civil_engineering_1"), Loc.T("setting.trade_civil_engineering_2"), Loc.T("setting.trade_civil_engineering_3") };
                case SectorKind.Software: return new[] { Loc.T("setting.trade_software_1"), Loc.T("setting.trade_software_2"), Loc.T("setting.trade_software_3") };
                case SectorKind.Marketing: return new[] { Loc.T("setting.trade_marketing_1"), Loc.T("setting.trade_marketing_2"), Loc.T("setting.trade_marketing_3") };
                case SectorKind.Laboratory: return new[] { Loc.T("setting.trade_laboratory_1"), Loc.T("setting.trade_laboratory_2"), Loc.T("setting.trade_laboratory_3") };
                case SectorKind.MedicalDevices: return new[] { Loc.T("setting.trade_medical_devices_1"), Loc.T("setting.trade_medical_devices_2"), Loc.T("setting.trade_medical_devices_3") };
                case SectorKind.Automotive: return new[] { Loc.T("setting.trade_automotive_1"), Loc.T("setting.trade_automotive_2"), Loc.T("setting.trade_automotive_3") };
                case SectorKind.Repair: return new[] { Loc.T("setting.trade_repair_1"), Loc.T("setting.trade_repair_2"), Loc.T("setting.trade_repair_3") };
                case SectorKind.Finance: return new[] { Loc.T("setting.trade_finance_1"), Loc.T("setting.trade_finance_2"), Loc.T("setting.trade_finance_3") };
                default: return new[] { Loc.T("setting.trade_other_1"), Loc.T("setting.trade_other_2"), Loc.T("setting.trade_other_3") };
            }
        }

        private static uint Mix(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16;
            return x;
        }

        /// <summary>
        /// The company in a let workplace, or an empty string for anything else (homes, shops, facilities and empty rooms
        /// have no company name). The same room keeps its name for as long as the tenant stays; the next tenant has another.
        /// </summary>
        public static string CompanyName(RoomState room)
        {
            if (room == null || room.Def == null || room.Def.Category != RoomCategory.Workplace || room.Occupancy == OccupancyState.Vacant) return "";
            uint h = Mix((uint)room.Id * 2654435761U + (uint)(room.VacatedOnDay + 2) * 40503U);
            string[] trades = Trades(room.Def.Sector);
            string founder = Founders[(int)(h % (uint)Founders.Length)];
            string trade = trades[(h >> 8) % (uint)trades.Length];
            // One company in six is a partnership of two founders.
            if ((h >> 16) % 6 == 0)
            {
                string second = Founders[(int)((h % (uint)Founders.Length + 1 + (h >> 20) % (uint)(Founders.Length - 1)) % (uint)Founders.Length)];
                return Loc.T("setting.company_of_two", founder, second, trade);
            }
            return Loc.T("setting.company", founder, trade);
        }
    }
}
