using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using Game.Simulation.Population;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The room inspector's lines about the neighbourhood (Formulas.md 19 and 20): desirability with
    /// the parts it is made from, the nuisance reaching the room, and the tenant tier with its
    /// progress. All numbers are read from room state; nothing is hidden behind a formula the
    /// player cannot see.
    /// </summary>
    public sealed partial class Hud
    {
        private static readonly string[] NuisanceNames = { "Noise", "Odour", "Vibration", "Crowd" };
        private readonly System.Collections.Generic.List<NuisanceSource> _nuisanceSources = new System.Collections.Generic.List<NuisanceSource>();
        private static readonly string[] ServiceNames = { "Security", "Medical", "Maintenance" };

        private void DescribeSurroundings(TowerSim sim, RoomState room)
        {
            RoomDef def = room.Def;
            float wH = def.HeightWeight, wA = def.AccessWeight, wQ = def.QuietWeight;
            bool hasDesirability = wH + wA + wQ > 0f;

            // A room a tenant gave up: say plainly why nobody is taking it, and what would change that.
            if (TenantProspect.Abandoned(room))
            {
                BalanceDef b0 = sim.Balance;
                float prospect = TenantProspect.Satisfaction(sim, room);
                float let = TenantProspect.LetFactor(sim, room);
                if (room.TopFactor == FactorId.Losses)
                {
                    // A business that failed (Formulas.md 82): the room stands empty a while, then lets as any other.
                    _text.Append("\nThe last business here lost money for too long and gave up the room. What it paid in rent, levy, wages and supplies was more than it earned.\n");
                    if (let < 1f) _text.Append("  The room lets slowly for ").Append(b0.LossVacancyDays.ToString("0")).Append(" days after a failure (").Append(Percent(let)).Append(" of the usual chance today).\n");
                    else _text.Append("  It lets as any other room now.\n");
                    _text.Append("  A lower rent or levy, a supplier or a kitchen within reach, or more workers of the kind it needs would help the next one.\n");
                }
                else
                {
                _text.Append("\nThe last tenant left unhappy. A new one would expect satisfaction of ").Append(Percent(prospect)).Append(" here today.\n");
                if (let <= 0f) _text.Append("  Nobody will take it until that is above ").Append(Percent(b0.MoveOutThreshold)).Append(". Fix what drove the last tenant out.\n");
                else if (let < 1f) _text.Append("  It lets slowly (").Append(Percent(let)).Append(" of the usual chance) until that reaches ").Append(Percent(b0.RecoverThreshold)).Append(".\n");
                else _text.Append("  The problem looks fixed: it lets as any other room.\n");
                }
            }

            if (hasDesirability)
            {
                DesirabilityParts parts = DesirabilityParts.Of(room);
                _text.Append("\nDesirability ").Append(Percent(room.Desirability)).Append("  (heading to ").Append(Percent(room.DesirabilityTarget)).Append(")\n");
                AppendPart("Height", room.HeightScore, wH, parts.TotalWeight);
                AppendPart("Access", room.AccessScore, wA, parts.TotalWeight);
                AppendPart("Quiet", room.QuietScore, wQ, parts.TotalWeight);
                // A facility only ever helps: its score is counted where it raises the result, and left out where it would lower it.
                if (parts.HasService) AppendFacilityPart("Services", room.ServiceScore, parts.ServiceWeight, parts.TotalWeight, parts.ServiceCounted);
                if (parts.HasAmenity) AppendFacilityPart("Amenities", room.AmenityScore, parts.AmenityWeight, parts.TotalWeight, parts.AmenityCounted);
            }

            // Service cover, kind by kind, for the kinds this tenant needs and the tower has.
            if (room.HasServiceScore)
            {
                for (int k = 0; k < ServiceKinds.Count; k++)
                {
                    if (def.ServiceNeed[k] <= 0f || !room.CoverageCounts[k]) continue;
                    _text.Append("  ").Append(ServiceNames[k]).Append(" cover ").Append(Percent(room.Coverage[k])).Append('\n');
                }
            }

            // Breakdown (Formulas.md 46): why the room is out of order and what is mending it.
            if (room.Fault > 0f)
            {
                RepairDay rd = room.Repair;
                _text.Append("OUT OF ORDER  ").Append(room.Fault.ToString("0.0")).Append(" of ").Append(room.FaultWork.ToString("0.0")).Append(" days of repair work left, broken ").Append(room.FaultDays.ToString("0")).Append(room.FaultDays == 1f ? " day\n" : " days\n");
                _text.Append("  It earns and supplies nothing, sells nothing and counts against the tenants' satisfaction until it is mended.\n");
                // Who can mend it, in the order they are used, so the player knows what to build (Formulas.md 46).
                int bayId;
                float bayReach = sim.MaintenanceReach(room, out bayId);
                RoomState bay = bayId > 0 ? sim.FindRoom(bayId) : null;
                if (bay != null && bayReach >= 0.999f) _text.Append("  Maintenance bay on floor ").Append(bay.Floor).Append(" is mending it: up to ").Append(sim.Balance.BayRepairPerDay.ToString("0.#")).Append(" days of work a day, free\n");
                else if (bay != null) _text.Append("  Maintenance bay on floor ").Append(bay.Floor).Append(" is far away and works at ").Append(Percent(bayReach)).Append(" speed. Build one nearer.\n");
                else _text.Append("  No working maintenance bay reaches this room. A bay within reach mends it in about a day, free.\n");
                RoomState tech = rd.Technician > 0 ? sim.FindRoom(rd.Technician) : null;
                if (tech != null) _text.Append("  Repair technicians on floor ").Append(tech.Floor).Append(" are helping, for a fee\n");
                if (rd.FromBay > 0f) _text.Append("  Maintenance bay did ").Append(rd.FromBay.ToString("0.0")).Append(" yesterday\n");
                if (rd.FromTech > 0f) _text.Append("  Repair technicians did ").Append(rd.FromTech.ToString("0.0")).Append(" yesterday\n");
                if (rd.FromOutside > 0f) _text.Append("  Outside crew did ").Append(rd.FromOutside.ToString("0.0")).Append(" yesterday\n");
                if (rd.Fee > 0) _text.Append("  Repair bill yesterday: ").Append(SignedMoney(-rd.Fee)).Append('\n');
                if (bay == null && tech == null && rd.FromOutside <= 0f) _text.Append("  An outside crew comes ").Append(sim.Balance.OutsideCallDays).Append(sim.Balance.OutsideCallDays == 1 ? " day" : " days").Append(" after the fault and charges ").Append(sim.Balance.OutsideFeeMult.ToString("0.#")).Append(" times the technicians' fee.\n");
            }
            if (def.RepairWorkPerStaff > 0f && room.Occupancy == OccupancyState.Occupied)
                _text.Append("Repairs paid by the tower yesterday ").Append(SignedMoney(room.Business.Repairs)).Append(" (part of its revenue)\n");

            // Wear (Formulas.md 24): what it is, and what it costs.
            if (room.Wear > 0.0005f)
            {
                BalanceDef b = sim.Balance;
                _text.Append("Wear ").Append(Percent(room.Wear)).Append("  (upkeep +").Append(Percent(b.WearUpkeepFactor * room.Wear)).Append(')');
                if (room.Wear > b.WearNuisanceStart) _text.Append("  It is lowering the quiet score.");
                if (room.Fault <= 0f && room.Wear >= b.BreakdownWearStart) _text.Append("  Worn enough to break down. A maintenance bay in reach brings wear down.");
                _text.Append('\n');
            }

            // Makers (Formulas.md 43, 44): what a maker makes, holds and sends out, the parts it needs, and what a clinic has to work with.
            if (def.IsProducer && def.RevenuePerStaff > 0)
            {
                BalanceDef b = sim.Balance;
                string goods = GoodsKindName(def.StockKind);
                _text.Append("Makes up to ").Append(def.ProducePerHour.ToString("0.#")).Append(' ').Append(goods).Append(" an hour at full staff. On its shelf: ").Append(room.Stock.ToString("0")).Append(" of ").Append(def.StockCapacity.ToString("0"))
                     .Append(def.StockKind == GoodsKind.Devices ? ". Clinics and pharmacies in the tower take them first; what is above " : ". What is above ")
                     .Append(Percent(b.ExportAboveShare)).Append(" of the shelf goes out through a dock or the lobby");
                if (room.ExportedYesterday > 0f) _text.Append(" (").Append(room.ExportedYesterday.ToString("0")).Append(" yesterday, earning the tower a handling fee)");
                _text.Append(".\n");
                if (def.NeedsInput)
                {
                    for (int slot = 0; slot < def.InputCount; slot++)
                    {
                        string input = GoodsKindName(def.InputKindOf(slot));
                        float held = room.InputStockOf(slot);
                        _text.Append(char.ToUpperInvariant(input[0])).Append(input.Substring(1)).Append(" on hand: ").Append(held.ToString("0")).Append(" of ").Append(def.InputCapacityOf(slot).ToString("0")).Append(", ")
                             .Append(def.InputPerUnitOf(slot).ToString("0.#")).Append(def.InputKindOf(slot) == GoodsKind.Parts
                                 ? " used for each one made. A fabricator bay in the tower supplies them first, at a lower price; otherwise they come in from outside by freight. It pays for them.\n"
                                 : " used for each one made. They come in from outside by freight, and it pays for them.\n");
                        if (held < def.InputPerUnitOf(slot)) _text.Append("It is out of ").Append(input).Append(", so it makes nothing. It needs a freight route from a dock or the lobby with carts to spare.\n");
                    }
                }
                float output = room.OutputFactor(b);
                if (room.CouldMakeYesterday > 0f)
                    _text.Append("Yesterday it made ").Append(room.MadeYesterday.ToString("0")).Append(" of the ").Append(room.CouldMakeYesterday.ToString("0")).Append(" its staff could have.\n");
                if (output < 1f)
                    _text.Append("It made less than its staff could, because its shelf was full of unsold ").Append(goods).Append(" or it was short of parts, so it earns ").Append(Percent(output))
                         .Append(" of what it could. If that goes on it lets staff go. It needs a freight route to a dock or the lobby, both to send goods out and to bring parts in.\n");
            }
            // The shared kitchen (Formulas.md 51): the meals it cooked, the food it holds and what it earns.
            if (def.IsKitchen)
            {
                BalanceDef b = sim.Balance;
                _text.Append("Cooked ").Append(room.MealsYesterday.ToString("0")).Append(" of up to ").Append(def.MealsPerDay).Append(" staff meals yesterday for businesses within reach. Each pays the tower ")
                     .Append(b.CateringInsidePerStaff).Append(" a meal in place of ").Append(b.CateringOutsidePerStaff).Append(" to a caterer outside.\n");
                _text.Append("Food on the shelf: ").Append(room.Stock.ToString("0")).Append(" of ").Append(def.StockCapacity.ToString("0")).Append(". The tower pays for it, and a hydroponics bay's food comes first.");
                if (room.StockFactor(b) < 1f) _text.Append(" It is running short, so it cooks fewer meals. It needs a freight route.");
                _text.Append('\n');
            }
            if (def.GoodsPerHour > 0f && def.StockCapacity > 0f && !def.IsKitchen)
            {
                BalanceDef b = sim.Balance;
                if (def.StockKind == GoodsKind.Vehicles)
                {
                    // An entrance with a fleet of its own (Formulas.md 84).
                    float flying = SimMath.Lerp(b.FleetShortShare, 1f, room.StockFactor(b));
                    _text.Append("Vehicles in its fleet: ").Append(room.Stock.ToString("0")).Append(" of ").Append(def.StockCapacity.ToString("0")).Append(", wearing out ").Append((def.GoodsPerHour * 24f).ToString("0.#"))
                         .Append(" a day. The tower pays for them: ").Append(b.VehiclesInsidePrice).Append(" each from a vehicle maker in the tower, ").Append(b.VehiclesOutsidePrice).Append(" from outside.");
                    if (flying < 1f) _text.Append(" It is running short, so it flies ").Append(Percent(flying)).Append(" as often as it could. It needs a freight route.");
                }
                else
                {
                    float supplied = SimMath.Lerp(b.ClinicNoDevicesShare, 1f, room.StockFactor(b));
                    _text.Append("Devices on the shelf: ").Append(room.Stock.ToString("0")).Append(" of ").Append(def.StockCapacity.ToString("0")).Append(", using ").Append(def.GoodsPerHour.ToString("0.#"))
                         .Append(" an hour. The tower pays for them: ").Append(b.DevicesInsidePrice).Append(" each from a maker in the tower, ").Append(b.DevicesOutsidePrice).Append(" from outside.");
                    if (supplied < 1f) _text.Append(" It is running short, so it can care for ").Append(Percent(supplied)).Append(" of the people it could. It needs a freight route.");
                }
                _text.Append('\n');
            }
            if (def.IsSanitation)
                _text.Append("Sends up to ").Append(def.WasteCartsPerHour).Append(" carts an hour to fetch waste from shops and storage rooms it can reach by a freight route. Waste it takes in costs no disposal fee (").Append(sim.Balance.WasteDisposalFee).Append(" a unit through a dock or the lobby).\n");

            // Power and water (Formulas.md 39): what the room draws or supplies, and a shortfall when there is one.
            if (def.PowerSupply > 0f || def.WaterSupply > 0f)
                _text.Append("Supplies ").Append(def.PowerSupply > 0f ? def.PowerSupply.ToString("0") + " power" : def.WaterSupply.ToString("0") + " water").Append(" to the tower, and reaches ").Append(def.UtilityReachFloors).Append(" floors above and below it in full\n");
            if (def.PowerDemand > 0f || def.WaterDemand > 0f)
            {
                UtilityState utilities = sim.State.Economy.Utilities;
                _text.Append("Draws ").Append(def.PowerDemand.ToString("0")).Append(" power, ").Append(def.WaterDemand.ToString("0")).Append(" water");
                float met = utilities.RatioFor(def, room.Floor, sim.Balance);
                float reach = 1f;
                if (def.PowerDemand > 0f) reach = System.Math.Min(reach, utilities.Cover(0, room.Floor));
                if (def.WaterDemand > 0f) reach = System.Math.Min(reach, utilities.Cover(1, room.Floor));
                if (reach < 1f) _text.Append("  This floor is beyond the reach of the mains and of every plant room, so the room gets ").Append(Percent(met)).Append(". Build a power plant and a water plant on a floor near it. The Power and Water overlays show the bands.");
                else if (met < 1f) _text.Append("  The tower is short: this room gets ").Append(Percent(met)).Append(". See the demand window.");
                _text.Append('\n');
            }

            // Tenant business (Formulas.md 29): yesterday's books, and why it is hiring or letting staff go.
            if (room.Business.Valid && def.RevenuePerStaff > 0)
            {
                _bizSplit = _text.Length;
                FillBusinessGrid(sim, room);
            }
            else if (room.Business.Valid && (room.Business.Revenue > 0 || def.GoodsPerVisit > 0f))
            {
                _bizSplit = _text.Length;
                _bizGrid.Begin();
                _bizGrid.Stat(SignedMoney(room.Business.Revenue), 1f, "Sales yesterday", "what the shop took");
                _bizGrid.Stat(SignedMoney(-room.Business.Levy), -room.Business.Levy, "Levy", "the tower's cut of the sales");
                if (def.GoodsPerVisit > 0f && def.StockCapacity > 0f)
                {
                    // Goods (Formulas.md 34): what is on the shelves, what is on its way, and what low stock does.
                    float share = room.Stock / def.StockCapacity;
                    float low = sim.Balance.LowStockShare;
                    string state = room.Stock < def.GoodsPerVisit ? "the shelves are empty, so nobody comes until a delivery arrives"
                                 : share < low ? "the shelves are thin, which puts some customers off"
                                 : "enough on the shelves";
                    _bizGrid.Stat(Percent(share), share < low ? -1f : 1f, "Stock", room.Stock.ToString("0") + " of " + def.StockCapacity.ToString("0") + " units; " + state);
                    _bizGrid.Fact(room.OnOrder.ToString("0"), "On its way", room.OnOrder > 0f ? "units with porters coming from a dock, a storage room or the lobby"
                                  : share < sim.Balance.ReorderShare ? "nothing coming: no dock or lobby has carts to spare, or none can reach this shop" : "it orders again below " + Percent(sim.Balance.ReorderShare));
                    // Formulas.md 37: what the goods cost, how much of the shelf was made in the tower, what spoils, and the waste waiting.
                    _bizGrid.Stat(SignedMoney(-room.Business.Supplies), -room.Business.Supplies, "Goods bought", "paid for yesterday's deliveries; goods made in the tower are paid to the tower, the rest outside at the outside price");
                    if (room.Stock > 0f && room.StockInside > 0f) _bizGrid.Fact(Percent(room.StockInside / room.Stock), "Made in the tower", "share of the shelf that came from a room in the tower");
                    if (def.SpoilPerDay > 0f) _bizGrid.Fact(Percent(def.SpoilPerDay), "Spoils a day", "share of the shelf lost each day; it becomes waste");
                    if (def.WasteCapacity > 0f)
                    {
                        float dirt = room.Waste / def.WasteCapacity;
                        float clean = room.CleanFactor(sim.Balance);
                        _bizGrid.Stat(room.Waste.ToString("0"), clean < 1f ? -1f : 1f, "Waste waiting", "of " + def.WasteCapacity.ToString("0") + " units it can hold tidily; "
                            + (clean < 1f ? "the mess is putting off " + Percent(1f - clean) + " of customers until carts take it away" : dirt > 0f ? "carts that bring goods take it out" : "none"));
                    }
                    _bizGrid.Stat(SignedMoney(room.Business.Profit), room.Business.Profit, "Left for the tenant", "sales less goods, rent and levy");
                }
                _bizGrid.End();
            }

            else if (def.IsStorage || def.IsProducer)
            {
                // Storage (Formulas.md 36): what it holds and what is coming up from the docks.
                _bizSplit = _text.Length;
                _bizGrid.Begin();
                float share = room.Stock / def.StockCapacity;
                _bizGrid.Stat(Percent(share), share <= 0f ? -1f : 1f, "Goods held", room.Stock.ToString("0") + " of " + def.StockCapacity.ToString("0") + " units; shops nearer to this room than to a dock restock from here");
                if (def.IsProducer)
                    _bizGrid.Fact(def.ProducePerHour.ToString("0"), "Made an hour", room.Stock >= def.StockCapacity - 0.5f ? "units; it is full, so nothing more is made until shops take some" : "units, each sold to a shop for " + sim.Balance.GoodsInsidePrice.ToString("#,##0") + " paid to the tower");
                else
                    _bizGrid.Fact(room.OnOrder.ToString("0"), "On its way", room.OnOrder > 0f ? "units with porters coming up from a dock or the lobby"
                                  : share < sim.Balance.ReorderShare ? "nothing coming: the shops took every cart the docks had this hour, or no dock can reach this room" : "it orders again below " + Percent(sim.Balance.ReorderShare));
                if (def.SpoilPerDay > 0f) _bizGrid.Fact(Percent(def.SpoilPerDay), "Spoils a day", def.IsProducer ? "share of the goods held that is lost each day; the bay composts it itself" : "share of the goods held that is lost each day");
                if (room.Waste >= 0.5f) _bizGrid.Fact(room.Waste.ToString("0"), "Waste waiting", "units, taken out by the next carts that come here");
                _bizGrid.Fact(def.FreightPerHour.ToString(), "Carts an hour", "the most it can send out to shops, " + sim.Balance.CartLoad.ToString("0") + " units a cart");
                _bizGrid.End();
            }

            // Nuisance: how much of each kind reaches the room, and the load that bothers this tenant.
            bool bothered = false;
            for (int k = 0; k < NuisanceKinds.Count; k++) if (def.Sensitivity[k] > 0f) bothered = true;
            if (bothered || room.NuisanceLoad > 0f)
            {
                _text.Append(hasDesirability ? "" : "\n").Append("Nuisance load ").Append(Percent(room.NuisanceLoad)).Append('\n');
                for (int k = 0; k < NuisanceKinds.Count; k++)
                {
                    float value = room.Nuisance[k];
                    if (value <= 0.0005f && def.Sensitivity[k] <= 0f) continue;
                    _text.Append("  ").Append(NuisanceNames[k]).Append(' ').Append(Percent(value));
                    if (def.Sensitivity[k] > 0f) _text.Append("  (bothers them ").Append(def.Sensitivity[k].ToString("0.0#")).Append(')');
                    else _text.Append("  (does not bother them)");
                    _text.Append('\n');
                }
                // Where it comes from, strongest first, so the player knows what to move.
                sim.NuisanceSources(room, _nuisanceSources);
                for (int i = 0; i < _nuisanceSources.Count && i < 3; i++)
                {
                    NuisanceSource source = _nuisanceSources[i];
                    int floors = source.Room.Floor - room.Floor;
                    _text.Append(i == 0 ? "  Mostly from: " : "  Then: ").Append(Game.Presentation.Controllers.PlacementTool.DisplayName(source.Room.Def.Id)).Append(" (").Append(NuisanceNames[(int)source.Kind].ToLowerInvariant())
                         .Append(source.Hours == NuisanceHours.Day ? ", by day" : source.Hours == NuisanceHours.Night ? ", in the evening and at night" : "").Append("), ");
                    if (floors == 0) _text.Append("on this floor");
                    else _text.Append(System.Math.Abs(floors)).Append(System.Math.Abs(floors) == 1 ? " floor " : " floors ").Append(floors > 0 ? "above" : "below");
                    _text.Append('\n');
                }
                if (room.NuisanceLoadDay != room.NuisanceLoadNight)
                    _text.Append("  By day ").Append(Percent(room.NuisanceLoadDay)).Append(", at night ").Append(Percent(room.NuisanceLoadNight))
                         .Append(def.Category == RoomCategory.Residential ? ". A home minds the night in full and the day by half.\n" : def.Category == RoomCategory.Workplace ? ". A workplace minds the day in full and the night hardly at all: few are in.\n" : ".\n");
                float pastBearing = Game.Simulation.Population.QuietModel.Unbearable(sim.Balance, room.NuisanceLoad);
                if (pastBearing > 0f && room.Occupancy == OccupancyState.Occupied)
                    _text.Append(pastBearing >= 0.5f ? "  This is more than a tenant will live with: by itself it is enough to make them leave. Move or remove what causes it.\n"
                                                     : "  This is close to more than a tenant will live with. A little more and it alone would make them leave.\n");
                if (_nuisanceSources.Count > 0) _text.Append("  A floor between costs it more reach than a few rooms along the corridor. A tenant of a higher tier minds it more.\n");
            }

            AppendResidents(sim, room);

            // Tenant tier (Formulas.md 20): where it is, and how far along toward the next one.
            int max = def.MaxTenantTier;
            if (max > 1 && room.Occupancy != OccupancyState.Vacant)
            {
                BalanceDef balance = sim.Balance;
                int tier = room.Tier;
                _text.Append("\nTenant tier ").Append(tier).Append(" of ").Append(max).Append('\n');
                int days = room.TierProgressDays;
                if (room.Occupancy == OccupancyState.MovingOut) _text.Append("  Moving out: no tier change.\n");
                else if (days > 0)
                    _text.Append("  Rising: ").Append(days).Append(" of ").Append(balance.TierDwellDays).Append(" days toward tier ").Append(tier + 1).Append('\n');
                else if (days < 0)
                    _text.Append("  Slipping: ").Append(-days).Append(" of ").Append(balance.TierDwellDays).Append(" days toward tier ").Append(tier - 1).Append('\n');
                else _text.Append("  Steady.\n");
                if (tier < max)
                    _text.Append("  Up to tier ").Append(tier + 1).Append(": desirability above ").Append(Percent(balance.TierUp(tier)))
                         .Append(" and satisfaction above ").Append(Percent(balance.RecoverThreshold)).Append(" for ").Append(balance.TierDwellDays).Append(" days\n");
                else _text.Append("  Highest tier for this room.\n");
                if (tier > 1)
                    _text.Append("  Down to tier ").Append(tier - 1).Append(": desirability below ").Append(Percent(balance.TierDown(tier))).Append(" for ").Append(balance.TierDwellDays).Append(" days\n");
            }
        }

        /// <summary>
        /// A tenant business as a grid (Formulas.md 29 to 31): its own books and sector links, then how the outside
        /// economy reaches it. Same numbers as ever; each is a figure (red when it costs, green when it earns) and a reason.
        /// </summary>
        private void FillBusinessGrid(TowerSim sim, RoomState room)
        {
            RoomDef def = room.Def;
            BusinessDay biz = room.Business;
            BalanceDef bb = sim.Balance;
            StatGrid g = _bizGrid;
            g.Begin();
            g.Heading("", 0f, "Business, yesterday");
            g.Fact(biz.Staffed.ToString("0.#") + " / " + def.JobSlots, "Jobs worked", room.Headcount.ToString("0.#") + " hired");
            // Worker types (Formulas.md 50): who its jobs need, and what it loses when others do them.
            if (def.WorkerType != WorkerType.General)
            {
                string type = WorkerTypeName(def.WorkerType);
                if (biz.Study > 0f) g.Stat(SignedPercent(biz.Study), biz.Study, "University", "extra research from a university within reach");
                if (biz.Research > 0f || def.ResearchPerStaff > 0f) g.Fact(biz.Research.ToString("0.#"), "Research points earned today", "from its staff at work; spend them in the Research window");
                if (biz.SkillOutput < 0.995f)
                    g.Stat(SignedPercent(biz.SkillOutput - 1f), biz.SkillOutput - 1f, "Short of " + type, "its jobs need " + type + "; the tower and the outside have too few, so others do some of the work at " + Percent(bb.UnskilledOutput) + " of the output. " + WorkerTypeRemedy(def.WorkerType));
                else
                    g.Fact("All", "Jobs done by " + type, "its jobs need " + type + ", and enough live in the tower or come in from outside");
            }

            g.Heading("", 0f, "Inside the tower");
            g.Stat(SignedMoney(biz.Revenue), biz.Revenue, "Earned", "what the business took in");
            g.Stat(SignedMoney(-biz.Wages), -biz.Wages, "Wages", "paid to staff");
            g.Stat(SignedMoney(-biz.Supplies), -biz.Supplies, "Supplies", "bought to keep working");
            g.Stat(SignedMoney(-biz.Rent), -biz.Rent, "Rent", "paid to the tower");
            g.Stat(SignedMoney(-biz.Levy), -biz.Levy, "Levy", "the tower's cut of the revenue");
            g.Stat(SignedMoney(biz.Profit), biz.Profit, "Kept", Percent(biz.Margin) + " of what it earned");
            if (Game.Simulation.Economy.LossModel.Applies(sim.Balance, def) && (room.Losses > 0f || room.ProfitTrend < 0f))
                g.Stat(room.Losses.ToString("0.0") + " of " + sim.Balance.LossGraceDays.ToString("0"), -1f, "Days of losses", "its profit averaged over a few days is " + SignedMoney((long)room.ProfitTrend)
                    + "; a loss the size of its rent counts a full day, and at " + sim.Balance.LossGraceDays.ToString("0") + " the business gives up the room. A day in profit takes " + sim.Balance.LossRecoveryPerDay.ToString("0.0") + " back");
            if (def.Sector != SectorKind.None)
            {
                g.Fact("", "Sector: " + SectorName(def.Sector), null);
                if (def.InputSector != SectorKind.None)
                {
                    RoomState supplier = biz.Supplier >= 0 ? sim.State.Rooms.Find(candidate => candidate.Id == biz.Supplier) : null;
                    g.Stat(SignedMoney(-biz.InputCost), -biz.InputCost, "Input cost: " + SectorName(def.InputSector),
                           Percent(biz.InsideShare) + " bought inside the tower" + (supplier != null ? " from room " + supplier.Id : "")
                           + " at " + def.InputInsidePerStaff.ToString("N0") + " a job");
                }
                g.Stat(SignedPercent(biz.Cluster), biz.Cluster, "Cluster", "extra revenue from " + biz.LinkedStaff.ToString("0.#") + " linked staff nearby (best at " + bb.ClusterFullStaff.ToString("0") + ")");
            }
            // Staff who live nearby (Formulas.md 59).
            if (def.WorkerType != WorkerType.General)
                g.Stat(SignedPercent(biz.Local), biz.Local, "Staff living nearby", biz.LocalStaff.ToString("0.#") + " " + WorkerTypeName(def.WorkerType) + " live within their reach of this room; the full "
                       + Percent(bb.LocalStaffBonus) + " comes when they cover " + Percent(bb.LocalStaffFullShare) + " of its jobs. Build their homes close by.");
            if (biz.Focus != 0f)
                g.Stat(SignedPercent(biz.Focus), biz.Focus, "Sector focus", def.Sector == sim.State.Economy.Focus.Sector
                    ? "extra revenue because the tower leads with this sector (day " + sim.State.Economy.Focus.Days + " of " + bb.FocusRampDays + ")"
                    : biz.Focus > 0f ? "extra revenue because the tower's focus, " + SectorName(sim.State.Economy.Focus.Sector) + ", buys from this sector"
                    : "less revenue because the tower leads with " + SectorName(sim.State.Economy.Focus.Sector) + ", not this sector");
            if (biz.BankCover > 0f)
                g.Fact(Percent(biz.BankCover), "Working capital", EstateText.WorkingCapitalLine(sim, biz.BankCover));
            if (def.ManagedSectors > 0)
                g.Fact(def.ManagedSectors.ToString(), "Funds managed", FundText.HouseRoomLines(sim, room));
            if (biz.Kitchen >= 0 && biz.Catered > 0f)
                g.Stat(SignedMoney(biz.CateringSaved), biz.CateringSaved, "Staff meals", Percent(biz.Catered) + " cooked by the tower's kitchen (room " + biz.Kitchen + "), cheaper than the caterer outside; already taken off its supplies");
            g.Fact(Percent(biz.FullMargin), "Margin if fully hired", "it hires above " + Percent(bb.MarginHireLow) + " and lets staff go below " + Percent(bb.MarginFireHigh));

            bool outsideInputs = def.Sector != SectorKind.None && def.InputSector != SectorKind.None;
            bool cycle = def.CycleSensitivity > 0f && sim.State.Economy.Outside.Valid;
            if (outsideInputs || cycle)
            {
                g.Heading("", 0f, "From the outside economy");
                if (outsideInputs)
                    g.Fact(Percent(1f - biz.InsideShare), "Input bought outside", "at " + def.InputOutsidePerStaff.ToString("N0") + " a job, and the price follows the cycle");
                if (cycle)
                {
                    float now = sim.State.Economy.Outside.Cycle;
                    g.Stat(SignedPercent(def.CycleSensitivity * now), now, "Revenue from the cycle",
                           "revenue moves " + Percent(def.CycleSensitivity) + " as far as the cycle, which is at " + now.ToString("+0.00;-0.00;0.00") + " now");
                }
            }
            g.End();
        }

        /// <summary>UI Toolkit drops spaces at the start of a line, so sub-lines lose their indent. Non-breaking spaces keep it.</summary>
        private static string KeepIndent(string text)
        {
            return text.Replace("\n  ", "\n\u00A0\u00A0\u00A0\u00A0");
        }

        private void AppendFacilityPart(string name, float score, float weight, float totalWeight, bool counted)
        {
            _text.Append("  ").Append(name).Append(' ').Append(Percent(score));
            if (counted) _text.Append("  (weight ").Append(Percent(weight / totalWeight)).Append(")\n");
            else _text.Append("  (not counted: it would lower the result)\n");
        }

        private void AppendPart(string name, float score, float weight, float totalWeight)
        {
            if (weight <= 0f) return;
            _text.Append("  ").Append(name).Append(' ').Append(Percent(score)).Append("  (weight ").Append(Percent(weight / totalWeight)).Append(")\n");
        }
    
        internal static string WorkerTypeName(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return "tradespeople";
                case WorkerType.Technical: return "technicians";
                case WorkerType.Professional: return "professionals";
                case WorkerType.Research: return "researchers";
                default: return "general staff";
            }
        }

        private static readonly string[] ResidentWantNames = { "Quiet", "Height", "Quick exit", "Low rent", "Work nearby", "Clinic", "Garden", "Shops", "Lounge" };
        private static readonly string[] WorkerTypeColumns = { "", "Trades", "Tech", "Prof", "Research" };
        private readonly Game.Simulation.Economy.HomeProfile _homeProfile = new Game.Simulation.Economy.HomeProfile();

        /// <summary>
        /// Who lives in a home and why (Formulas.md 58), as two tables. The first has a row for each worker type: its
        /// share of the home's working residents, what the home's kind and tier alone would give, and how well the
        /// home suits it. The second has a row for each thing residents want and a column for each type: whether the
        /// home has it, lacks it, or the tower has none. The lines after the tables stay as text.
        /// </summary>
        private void AppendResidents(TowerSim sim, RoomState room)
        {
            RoomDef def = room.Def;
            if (def.Category != RoomCategory.Residential || room.Occupancy != OccupancyState.Occupied) return;
            Game.Simulation.Economy.HomeProfile p = sim.HomeProfileOf(room, _homeProfile);
            if (p == null) return;
            BalanceDef balance = sim.Balance;
            _text.Append("\nWho lives here (working residents)\n");
            if (def.HousesType != WorkerType.General)
                _text.Append("  Built for ").Append(WorkerTypeName(def.HousesType)).Append(". More of them at a higher tenant tier.\n");
            // The tables sit between the text above and the text below. A home has no business grid, so the split is free.
            if (_bizSplit < 0) _bizSplit = _text.Length;

            StatTable t = _residentTable;
            t.Header("Worker type", "Here", "Usual", "Fit");
            for (int k = 1; k < WorkerTypes.Count; k++)
            {
                string name = WorkerTypeName((WorkerType)k);
                t.Row(char.ToUpperInvariant(name[0]) + name.Substring(1));
                t.Cell(1, Percent(p.Share[k]), UnityEngine.Color.white);
                t.Cell(2, Percent(p.BaseShare[k]), GridNeutral);
                t.Cell(3, "x" + p.Multiplier[k].ToString("0.00"), StatGrid.SignColour(p.Multiplier[k] - 1f));
            }
            t.Row("General staff");
            t.Cell(1, Percent(p.Share[0]), UnityEngine.Color.white);
            t.Caption("Here: share of this home's working residents. Usual: what a home of this kind and tier draws. Fit: how it suits them; above x1.00 draws more of them, below draws fewer.");

            StatTable w = _wantsTable;
            w.Header("They want", WorkerTypeColumns[1], WorkerTypeColumns[2], WorkerTypeColumns[3], WorkerTypeColumns[4]);
            for (int want = 0; want < ResidentWants.Count; want++)
            {
                w.Row(ResidentWantNames[want]);
                for (int k = 1; k < WorkerTypes.Count; k++)
                {
                    if (balance.WantsOf((WorkerType)k)[want] <= 0f) continue;
                    bool enough = p.Score[k][want] >= 0.6f;
                    if (enough && p.Offered[k][want]) w.Cell(k, "has", Gain);
                    else if (!enough) w.Cell(k, p.Offered[k][want] ? "lacks" : "none", Loss);
                }
            }
            w.Caption("has: this home gives them enough of it. lacks: they would like more. none: the tower has nothing of the kind. Blank: it does not matter to them.");

            // Education (Formulas.md 63): what a school or university within reach adds, or that there is one but it does not reach here.
            if (room.TaughtVocational > 0f) _text.Append("Trade school in reach: trades and technical skills +").Append(Percent(room.TaughtVocational)).Append('\n');
            if (room.TaughtHigher > 0f) _text.Append("University in reach: professional and research skills +").Append(Percent(room.TaughtHigher)).Append('\n');
            if (room.TaughtRentPremium > 0f) _text.Append("Rent premium +").Append(Percent(room.TaughtRentPremium)).Append(" for the school or university close by\n");
            // A home built for one kind of worker counts in full toward a cluster; the mixed apartment counts a share (Formulas.md 59).
            bool mixedHome = def.HousesType == WorkerType.General;
            float clusterCounts = mixedHome ? balance.ClusterMixedHomeShare : 1f;
            _text.Append("Rent premium +").Append(Percent(balance.NearWorkRentPremium * p.NearWorkShare * clusterCounts)).Append(": ").Append(Percent(p.NearWorkShare))
                 .Append(" of them have matching work within reach (up to +").Append(Percent(balance.NearWorkRentPremium * clusterCounts)).Append(")");
            if (mixedHome) _text.Append(". A mixed home counts ").Append(Percent(clusterCounts)).Append(" of what a home built for one kind of worker would");
            _text.Append('\n');
            if (def.Patience > 1f)
                _text.Append("Its residents accept trips ").Append(Percent(def.Patience - 1f)).Append(" longer and go that much further for a shop.\n");
            _text.Append("Work nearby counts for every home once the tower has a workplace for that type. A clinic, garden, shop or lounge can only raise how a home suits someone, never lower it.\n");
        }

        private static string WorkerTypeRemedy(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return "Crew quarters house them, most of all near their work and a quick way out.";
                case WorkerType.Technical: return "Technician's studios house them, most of all close to the workplaces that need them.";
                case WorkerType.Research: return "Research residences house them, most of all somewhere quiet and high beside the laboratories.";
                default: return "Professional suites house them, most of all near their offices, shops and a lounge.";
            }
        }

        private static string GoodsKindName(GoodsKind kind)
        {
            switch (kind)
            {
                case GoodsKind.Devices: return "devices";
                case GoodsKind.Parts: return "parts";
                case GoodsKind.Vehicles: return "vehicles";
                case GoodsKind.Food: return "food";
                default: return "goods";
            }
        }

        private static string SectorName(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return "construction";
                case SectorKind.CivilEngineering: return "civil engineering";
                case SectorKind.Software: return "software and systems";
                case SectorKind.Marketing: return "marketing";
                case SectorKind.Laboratory: return "laboratory work";
                case SectorKind.MedicalDevices: return "medical devices";
                case SectorKind.Automotive: return "vehicles";
                case SectorKind.Repair: return "repairs";
                case SectorKind.Finance: return "finance";
                default: return "none";
            }
        }
}
}
