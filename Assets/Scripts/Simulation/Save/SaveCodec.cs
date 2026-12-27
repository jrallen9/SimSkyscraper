using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Save
{
    public sealed class SaveSummary
    {
        public int Day;
        public int Population;
        public long Balance;
    }

    public sealed class SaveHeader
    {
        public int SaveFormatVersion;
        public string GameVersion = "";
        public string BlueprintHash = "";
        public string SavedAtUtc = "";
        public string TowerName = "";
        public SaveSummary Summary = new SaveSummary();
    }

    public sealed class SaveFile
    {
        public SaveHeader Header = new SaveHeader();
        public TowerState State;
    }

    /// <summary>
    /// A save is the simulation state plus a header (ADR006). Nothing is read from a scene.
    /// Derived data is not written; TowerSim.TryFromState rebuilds it.
    /// </summary>
    public static class SaveCodec
    {
        /// <summary>Raise by one on any change to save structure or meaning, and add a migration step in Migrate.</summary>
        public const int CurrentFormatVersion = 43;

        /// <summary>savedAtUtc is supplied by the caller: the simulation never reads the wall clock.</summary>
        public static string Save(TowerSim sim, string gameVersion, string towerName, string savedAtUtc)
        {
            int population = 0;
            foreach (RoomState room in sim.State.Rooms) population += room.OccupantCount;
            var file = new SaveFile { State = sim.State };
            file.Header.SaveFormatVersion = CurrentFormatVersion;
            file.Header.GameVersion = gameVersion ?? "";
            file.Header.BlueprintHash = sim.Blueprints.ContentHash;
            file.Header.SavedAtUtc = savedAtUtc ?? "";
            file.Header.TowerName = towerName ?? "";
            file.Header.Summary.Day = sim.CurrentDay;
            file.Header.Summary.Population = population;
            file.Header.Summary.Balance = sim.State.Economy.Balance;
            return SaveJson.Write(file);
        }

        /// <summary>
        /// Loads a save. Returns false with a player-readable message when the file is damaged,
        /// from an unknown format version, or uses content this build does not have. Never throws
        /// for bad input.
        /// </summary>
        public static bool TryLoad(string json, BlueprintDatabase blueprints, out TowerSim sim, out SaveHeader header, out string error)
        {
            sim = null;
            header = null;
            error = null;
            try
            {
                JsonNode root = SaveJson.Parse(json);
                if (root.Kind != JsonKind.Object) { error = "This file is not a tower save."; return false; }
                JsonNode headerNode = root.Get("Header");
                JsonNode versionNode = headerNode == null ? null : headerNode.Get("SaveFormatVersion");
                int version;
                if (versionNode == null || versionNode.Kind != JsonKind.Number ||
                    !int.TryParse(versionNode.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out version))
                {
                    error = "This file is not a tower save: it has no format version.";
                    return false;
                }
                if (version > CurrentFormatVersion)
                {
                    error = "This save was made by a newer version of the game (save format " + version + "; this version reads up to " + CurrentFormatVersion + ").";
                    return false;
                }
                if (version == 1)
                {
                    error = "This save uses the earlier tower layout (deep floors with corridors), which this version of the game cannot read.";
                    return false;
                }
                if (version < 1 || !Migrate(root, version))
                {
                    error = "This save uses format " + version + ", which this version of the game cannot read.";
                    return false;
                }
                SaveFile file = SaveJson.Bind<SaveFile>(root);
                header = file.Header;
                TowerState state = file.State;
                if (state != null && state.Rooms != null && version < 14)
                    foreach (RoomState room in state.Rooms)
                    {
                        RoomDef def;
                        if (room != null && blueprints.TryGetRoom(room.BlueprintId, out def)) room.Stock = def.StockCapacity;
                    }
                if (state != null && state.Rooms != null && state.Economy != null && version >= 15 && version < 19)
                    foreach (RoomState room in state.Rooms)
                    {
                        // A clinic from before devices existed starts with a full shelf, counted as bought.
                        RoomDef def;
                        if (room == null || !blueprints.TryGetRoom(room.BlueprintId, out def) || def.GoodsPerHour <= 0f || def.StockCapacity <= room.Stock) continue;
                        if (state.Economy.Goods != null) state.Economy.Goods.Bought += def.StockCapacity - room.Stock;
                        room.Stock = def.StockCapacity;
                    }
                if (state != null && state.Rooms != null && state.Economy != null && version >= 15 && state.GoodsRules < 1)
                    foreach (RoomState room in state.Rooms)
                    {
                        // From before a second input and a fleet existed (Formulas.md 84): a maker's second shelf and an entrance's fleet start full, counted as bought.
                        RoomDef def;
                        if (room == null || !blueprints.TryGetRoom(room.BlueprintId, out def)) continue;
                        if (def.NeedsInput2 && room.Occupancy == OccupancyState.Occupied && room.InputStock2 < def.Input2Capacity)
                        {
                            if (state.Economy.Goods != null) state.Economy.Goods.Bought += def.Input2Capacity - room.InputStock2;
                            room.InputStock2 = def.Input2Capacity;
                        }
                        if (def.Category == RoomCategory.Entrance && def.UsesGoods && room.Stock < def.StockCapacity)
                        {
                            if (state.Economy.Goods != null) state.Economy.Goods.Bought += def.StockCapacity - room.Stock;
                            room.Stock = def.StockCapacity;
                        }
                    }
                if (state != null) state.GoodsRules = 1;
                if (state != null && state.Rooms != null && state.Economy != null && version < 20)
                    foreach (RoomState room in state.Rooms)
                    {
                        // A maker from before inputs existed starts with a full input shelf, counted as bought (before format 15 the goods ledger is rebuilt below from what is held).
                        RoomDef def;
                        if (room == null || !blueprints.TryGetRoom(room.BlueprintId, out def) || !def.NeedsInput || room.Occupancy != OccupancyState.Occupied) continue;
                        if (state.Economy.Goods != null && version >= 15) state.Economy.Goods.Bought += def.InputCapacity;
                        room.InputStock = def.InputCapacity;
                    }
                if (state != null && state.Economy != null && version < 15)
                {
                    double held = 0.0;
                    if (state.Rooms != null) foreach (RoomState room in state.Rooms) if (room != null) held += room.Stock + room.InputStock;
                    if (state.Batches != null)
                        foreach (BatchState b in state.Batches)
                            if (b != null && b.CohortRoomId == VisitorState.FreightCohort && !b.Returning) held += b.Count * (double)blueprints.Balance.CartLoad;
                    state.Economy.Goods = new GoodsLedger { Bought = held };
                }
                if (state != null && state.Economy != null)
                {
                    UtilityState u = state.Economy.Utilities;
                    if (u == null || u.Buffer.Length != UtilityState.Count || u.Ratio.Length != UtilityState.Count || u.Grant.Length != UtilityState.Count) { error = "The save has a damaged utilities section."; return false; }
                    if (state.Economy.RentSliders.Length != 4 || state.Economy.LevyRates.Length != 4) { error = "The save has a damaged economy section."; return false; }
                    // A save from before the fee list grew (maintenance and security, then parking) keeps the switches it has and reads the rest as off.
                    if (state.Economy.FeesOn == null || state.Economy.FeesOn.Length != FeeKinds.Count)
                    {
                        var fees = new bool[FeeKinds.Count];
                        if (state.Economy.FeesOn != null) Array.Copy(state.Economy.FeesOn, fees, Math.Min(fees.Length, state.Economy.FeesOn.Length));
                        state.Economy.FeesOn = fees;
                    }
                    // A save from before policies, or before the list grew, keeps the switches it has and reads the rest as off (Formulas.md 55).
                    if (state.Economy.PoliciesOn == null || state.Economy.PoliciesOn.Length != PolicyKinds.Count)
                    {
                        var policies = new bool[PolicyKinds.Count];
                        if (state.Economy.PoliciesOn != null) Array.Copy(state.Economy.PoliciesOn, policies, Math.Min(policies.Length, state.Economy.PoliciesOn.Length));
                        state.Economy.PoliciesOn = policies;
                    }
                    if (state.Economy.PolicyCost == null || state.Economy.PolicyCost.Length != PolicyKinds.Count) state.Economy.PolicyCost = new long[PolicyKinds.Count];
                    // Before format 12 there were no levies: start every rate at the default.
                    if (version < 12) for (int i = 0; i < state.Economy.LevyRates.Length; i++) state.Economy.LevyRates[i] = blueprints.Balance.LevyDefaultRate;
                    foreach (LedgerDay day in state.Economy.LedgerDays)
                    {
                        if (day == null || day.Amounts.Length > (int)LedgerCategory.Count || day.Amounts.Length < 7) { error = "The save has a damaged ledger."; return false; }
                        // Ledger lines added since the save was made start at nothing.
                        if (day.Amounts.Length < (int)LedgerCategory.Count) Array.Resize(ref day.Amounts, (int)LedgerCategory.Count);
                    }
                    if (state.Transports != null)
                        foreach (TransportState t in state.Transports)
                        {
                            if (t == null) continue;
                            if (t.RidersFromEntry.Length != 24 || t.RidersToEntry.Length != 24 || t.RidersBetween.Length != 24 ||
                                t.RidersFromEntryYesterday.Length != 24 || t.RidersToEntryYesterday.Length != 24 || t.RidersBetweenYesterday.Length != 24)
                            { error = "The save has a damaged elevator record."; return false; }
                            foreach (CarState car in t.Cars)
                            {
                                if (car == null || car.WorkDayPlan.Length != 24 || car.RestDayPlan.Length != 24 || car.WorkDayDispatch.Length != 24 || car.RestDayDispatch.Length != 24) { error = "The save has a damaged elevator schedule."; return false; }
                                for (int h = 0; h < 24; h++)
                                    if (car.WorkDayPlan[h] < 0 || car.WorkDayPlan[h] > (int)TrafficMode.Random || car.RestDayPlan[h] < 0 || car.RestDayPlan[h] > (int)TrafficMode.Random)
                                    { error = "The save has a damaged elevator schedule."; return false; }
                                for (int h = 0; h < 24; h++)
                                    if (car.WorkDayDispatch[h] < 0 || car.WorkDayDispatch[h] > (int)DispatchType.Destination || car.RestDayDispatch[h] < 0 || car.RestDayDispatch[h] > (int)DispatchType.Destination)
                                    { error = "The save has a damaged elevator schedule."; return false; }
                            }
                        }
                }
                if (!TowerSim.TryFromState(blueprints, state, out sim, out error)) return false;
                // A tower from before power and water existed gets a connection sized to it, so nothing in it goes short (Formulas.md 39).
                if (version < 16) Game.Simulation.Economy.UtilitySystem.GrantForExistingTower(sim);
                else if (version < 17) Game.Simulation.Economy.UtilitySystem.KeepExistingFloorsReached(sim);
                // A tower from before rooms were earned through research keeps every room it could build (Formulas.md 54).
                if (version < 28) ResearchRoster.GrantRooms(blueprints, sim.State.Unlocked);
                return true;
            }
            catch (SaveFormatException e)
            {
                error = e.Message;
                return false;
            }
            catch (Exception e)
            {
                error = "The save could not be read (" + e.GetType().Name + ").";
                sim = null;
                return false;
            }
        }

        /// <summary>
        /// The migration chain: one step per format version, each upgrading the parsed JSON to the next version,
        /// run in order until the save is at <see cref="CurrentFormatVersion"/>. A version with no step cannot be read.
        /// Every format bump adds its step here and a fixture save in <c>SaveFixtures/</c> (ADR006).
        /// Format 1 (deep floors with corridors) is refused before this point: the side-on model of format 2
        /// has one row per floor and no corridors, so those towers cannot be carried over.
        /// </summary>
        private static bool Migrate(JsonNode root, int fromVersion)
        {
            // The header keeps the version the file was written in, so the game can say where a save came from.
            for (int version = fromVersion; version < CurrentFormatVersion; version++)
            {
                switch (version)
                {
                    // 2 to 3 (17 December 2026): elevator schedules per car. The new fields keep their defaults: every car on Automatic.
                    case 2: break;
                    // 3 to 4: hourly plans, riders-per-hour counts and the surcharge ledger line. Plans default to two-way;
                    // the ledger gets its new line when the state is checked after binding.
                    case 3: break;
                    // 4 to 5 (19 December 2026): hourly dispatch types. Defaults to selective collective.
                    case 4: break;
                    // 5 to 6: the plot grows from 40 to 130 floors. An older tower keeps what it built and gains room above.
                    case 5: RaiseMaxFloor(root); break;
                    // 6 to 7: each room's tenant tier and its progress. Older rooms read as tier 1.
                    case 6: break;
                    // 7 to 8 (20 December 2026): each room's wear. Older rooms read as unworn.
                    case 7: break;
                    // 8 to 9 (22 December 2026): each room's service and amenity scores as of the top of the hour.
                    // Older rooms read as having none until the next hour starts.
                    case 8: break;
                    // 9 to 10 (22 December 2026): the unlock list and destination control. Older saves have nothing unlocked.
                    case 9: break;
                    // 10 to 11 (22 December 2026): the Debug ledger line and a command's Amount. An older ledger day
                    // gets the new line at zero when the state is checked after binding.
                    case 10: break;
                    // 11 to 12 (24 December 2026): each business's unhired share and the Business levy ledger line.
                    // Older rooms read as fully hired; an older ledger day gets the new line at zero when the state is checked after binding.
                    case 11: break;
                    // 12 to 13: the outside cycle's two starting phases (Formulas.md 31). An older save reads 0 for both.
                    case 12: break;
                    // 13 to 14: shop stock and goods on order (Formulas.md 34). A shop from an older save starts with full shelves, set after binding.
                    case 13: break;
                    // 14 to 15: goods made in the tower, waste, what shops pay for goods, and the goods ledger (Formulas.md 37).
                    // An older save has no waste; its goods ledger starts from what is on the shelves and with porters, set after binding.
                    case 14: break;
                    // 15 to 16: power and water (Formulas.md 39). An older tower gets a connection sized to what it draws, set once the tower is rebuilt from the save.
                    case 15: break;
                    // 16 to 17: floor bands (Formulas.md 40). The floors an older tower already has stay fully reached, set once the tower is rebuilt from the save.
                    case 16: break;
                    // 17 to 18: sanitation rooms and the waste disposal fee (Formulas.md 42). The new fields start at zero and the ledger gains a column on reading.
                    case 17: break;
                    // 18 to 19: medical devices as a kind of goods (Formulas.md 43). A facility that now uses goods (a clinic) starts with a full shelf, filled after binding below.
                    case 18: break;
                    // 19 to 20: parts, vehicles and food as kinds of goods (Formulas.md 44). A maker that now needs an input starts with a full input shelf, filled below.
                    case 19: break;
                    // 20 to 21 (25 December 2026): faults in rooms and the Repairs ledger line (Formulas.md 46). An older room reads as working; an older ledger day gets the new line at zero when the state is checked after binding.
                    case 20: break;
                    // 21 to 22 (25 December 2026): elevator car wear and faults (Formulas.md 48). An older car reads as unworn and running.
                    case 21: break;
                    // 22 to 23: kept for the parking work in another thread, which lands first.
                    case 22: break;
                    // 23 to 24: the shared kitchen (Formulas.md 51): RoomState.MealsYesterday, zero in an older save.
                    case 23: break;
                    // 24 to 25 (25 December 2026): each entrance counts the people who came in today for the parking fee (Formulas.md 49), and the fee list gains parking.
                    // An older entrance reads 0; an older save's fee switches keep their place and parking starts off, set when the economy is checked after binding.
                    case 24: break;
                    // 25 to 26 (25 December 2026): solvency and the Loan ledger line (Formulas.md 52). An older save reads as solvent with no loan; an older ledger day gets the new line at zero on reading.
                    case 25: break;
                    // 26 to 27 (25 December 2026): research points (Formulas.md 53). An older save has none, and keeps whatever it had unlocked.
                    case 26: break;
                    // 27 to 28 (25 December 2026): rooms earned through research (Formulas.md 54). A tower from before keeps every room it could build: it is handed their unlocks once rebuilt from the save.
                    case 27: break;
                    // 28 to 29 (25 December 2026): policies and the Policies ledger line (Formulas.md 55). An older save has every policy off, set when the economy is checked after binding.
                    case 28: break;
                    // 29 to 30 (25 December 2026): sector focus (Formulas.md 56). An older save has none.
                    case 29: break;
                    // 30 to 31 (25 December 2026): the transit fares ledger line (Formulas.md 57). Older days read nothing on it.
                    case 30: break;
                    // 31 to 32 (25 December 2026): the scenario being played and the swing of the outside cycle (Formulas.md 66).
                    // An older save reads as a sandbox with the cycle as tuned (a swing of 0 means 1), so nothing is rewritten.
                    case 31: break;
                    // 32 to 33 (Formulas.md 68): levels of standing programmes; an older save has none.
                    case 32: break;
                    // 33 to 34 (Formulas.md 69): the owner's holdings and two ledger lines; an older save holds nothing and its ledger days gain the lines at zero.
                    case 33: break;
                    // 34 to 35 belongs to the loose ends of milestones 1 to 4 (the list of saves); nothing of the estate changes in it.
                    case 34: break;
                    // 35 to 36 (Formulas.md 71): the estate gains its precious resources. An older save holds none.
                    case 35: break;
                    // 36 to 37 (Formulas.md 73): credit drawn on the bank, and one more ledger line; an older save has drawn nothing.
                    case 36: break;
                    // 37 to 38 (Formulas.md 82 to 84): a business's count of losses, a room's last incident and the incidents ledger line, a second
                    // input shelf. An older save has no losses and no incidents. Its second shelves and fleets are filled after loading, above,
                    // by the state's own mark and not by this number, because saves were written at 39 before this step reached them.
                    case 37: break;
                    // 38 to 39 (Formulas.md 74): Seawall bonds held, and one more ledger line; an older save holds none.
                    case 38: break;
                    // 39 to 40 (Formulas.md 75): the sector funds' lists; an older save backs nothing and its sectors start their smoothing afresh.
                    case 39: break;
                    // 40 to 41: commissions (Formulas.md 77). An older save has no open orders.
                    case 40: break;
                    // 41 to 42: racks of compute (Formulas.md 78). An older save has none.
                    case 41: break;
                    // 42 to 43: training runs (Formulas.md 79). An older save has done none.
                    case 42: break;
                    default: return false;
                }
            }
            return fromVersion >= 2;
        }

        private static void RaiseMaxFloor(JsonNode root)
        {
            JsonNode state = root.Get("State");
            JsonNode grid = state == null ? null : state.Get("Grid");
            JsonNode max = grid == null ? null : grid.Get("MaxFloor");
            int floor;
            if (max == null || max.Kind != JsonKind.Number) return;
            if (int.TryParse(max.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out floor) && floor >= 0 && floor < SimSettings.DefaultMaxFloor)
                max.Text = SimSettings.DefaultMaxFloor.ToString(CultureInfo.InvariantCulture);
        }

        // ---- Files ----

        /// <summary>Writes compressed, to a temporary file first, so a crash cannot damage an existing save.</summary>
        public static void WriteFile(string path, string json)
        {
            string temp = path + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                gzip.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public static string ReadFile(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }
}
