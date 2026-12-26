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
        public const string City = "Brackwater";
        public const string CharterBody = "the Seawall Commission";
        public const string CharterBodyShort = "the Commission";
        /// <summary>The currency. Named here and nowhere else, so a change of name is this one line: "36,000,000 ripples".</summary>
        public const string Currency = "ripples";
        /// <summary>The companies named in the game's own text: who runs the elevated line, and who flies from the docking port.</summary>
        public const string RailCompany = "Northspan Rail";
        public const string LaunchCompany = "Orrery Launch";

        /// <summary>An amount as the game shows it where the currency is named: "36,000,000 ripples".</summary>
        public static string Money(long amount)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture) + " " + Currency;
        }

        // Company names are a founder's name and a trade, the style the owner chose. Every founder name is invented.
        private static readonly string[] Founders =
        {
            "Ferrow", "Quillon", "Vantry", "Halden", "Ansel", "Marrick", "Tolbern", "Ostrey", "Kessin", "Wyndle", "Brannoch", "Selwick",
            "Dorrin", "Pellam", "Hathrow", "Corvane", "Ilbury", "Varrow", "Eskrell", "Lunden", "Threlk", "Orsay", "Maddern", "Yarrowby", "Roe",
        };

        private static string[] Trades(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return new[] { "Construction", "Builders", "Works" };
                case SectorKind.CivilEngineering: return new[] { "Civil", "Structures", "Engineers" };
                case SectorKind.Software: return new[] { "Systems", "Logic", "Software" };
                case SectorKind.Marketing: return new[] { "Media", "Publicity", "Campaigns" };
                case SectorKind.Laboratory: return new[] { "Laboratories", "Research", "Sciences" };
                case SectorKind.MedicalDevices: return new[] { "Medical", "Instruments", "Devices" };
                case SectorKind.Automotive: return new[] { "Motive", "Vehicle Works", "Drives" };
                case SectorKind.Repair: return new[] { "Repairs", "Maintenance", "Fitters" };
                case SectorKind.Finance: return new[] { "Savings", "Securities", "Capital" };
                default: return new[] { "Holdings", "Associates", "Trading" };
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
            string founder = Founders[h % (uint)Founders.Length];
            string trade = trades[(h >> 8) % (uint)trades.Length];
            // One company in six is a partnership of two founders.
            if ((h >> 16) % 6 == 0)
            {
                string second = Founders[(h % (uint)Founders.Length + 1 + (h >> 20) % (uint)(Founders.Length - 1)) % (uint)Founders.Length];
                return founder + " & " + second + " " + trade;
            }
            return founder + " " + trade;
        }
    }
}
