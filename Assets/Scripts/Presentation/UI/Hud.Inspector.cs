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
        private static readonly LocList NuisanceNames = new LocList("inspector.noise", "inspector.odour", "inspector.vibration", "inspector.crowd");
        private readonly System.Collections.Generic.List<NuisanceSource> _nuisanceSources = new System.Collections.Generic.List<NuisanceSource>();
        private static readonly LocList ServiceNames = new LocList("inspector.security", "inspector.medical", "inspector.maintenance");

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
                    _text.Append(Loc.T("inspector.the_last_business_here_lost_money"));
                    if (let < 1f) _text.Append(Loc.T("inspector.the_room_lets_slowly_for_days", b0.LossVacancyDays.ToString("0"), Percent(let)));
                    else _text.Append(Loc.T("inspector.it_lets_as_any_other_room"));
                    _text.Append(Loc.T("inspector.a_lower_rent_or_levy_a"));
                }
                else
                {
                _text.Append(Loc.T("inspector.the_last_tenant_left_unhappy_a", Percent(prospect)));
                if (let <= 0f) _text.Append(Loc.T("inspector.nobody_will_take_it_until_that", Percent(b0.MoveOutThreshold)));
                else if (let < 1f) _text.Append(Loc.T("inspector.it_lets_slowly_of_the_usual", Percent(let), Percent(b0.RecoverThreshold)));
                else _text.Append(Loc.T("inspector.the_problem_looks_fixed_it_lets"));
                }
            }

            if (hasDesirability)
            {
                DesirabilityParts parts = DesirabilityParts.Of(room);
                _text.Append(Loc.T("inspector.desirability_heading_to", Percent(room.Desirability), Percent(room.DesirabilityTarget)));
                AppendPart(Loc.T("inspector.height"), room.HeightScore, wH, parts.TotalWeight);
                AppendPart(Loc.T("inspector.access"), room.AccessScore, wA, parts.TotalWeight);
                AppendPart(Loc.T("inspector.quiet"), room.QuietScore, wQ, parts.TotalWeight);
                // A facility only ever helps: its score is counted where it raises the result, and left out where it would lower it.
                if (parts.HasService) AppendFacilityPart(Loc.T("inspector.services"), room.ServiceScore, parts.ServiceWeight, parts.TotalWeight, parts.ServiceCounted);
                if (parts.HasAmenity) AppendFacilityPart(Loc.T("inspector.amenities"), room.AmenityScore, parts.AmenityWeight, parts.TotalWeight, parts.AmenityCounted);
            }

            // Service cover, kind by kind, for the kinds this tenant needs and the tower has.
            if (room.HasServiceScore)
            {
                for (int k = 0; k < ServiceKinds.Count; k++)
                {
                    if (def.ServiceNeed[k] <= 0f || !room.CoverageCounts[k]) continue;
                    _text.Append(Loc.T("inspector.cover", ServiceNames[k], Percent(room.Coverage[k])));
                }
            }

            // Breakdown (Formulas.md 46): why the room is out of order and what is mending it.
            if (room.Fault > 0f)
            {
                RepairDay rd = room.Repair;
                _text.Append(Loc.T("inspector.out_of_order_of_days_of", room.Fault.ToString("0.0"), room.FaultWork.ToString("0.0"), room.FaultDays.ToString("0"), room.FaultDays == 1f ? Loc.T("inspector.day") : Loc.T("inspector.days")));
                _text.Append(Loc.T("inspector.it_earns_and_supplies_nothing_sells"));
                // Who can mend it, in the order they are used, so the player knows what to build (Formulas.md 46).
                int bayId;
                float bayReach = sim.MaintenanceReach(room, out bayId);
                RoomState bay = bayId > 0 ? sim.FindRoom(bayId) : null;
                if (bay != null && bayReach >= 0.999f) _text.Append(Loc.T("inspector.maintenance_bay_on_floor_is_mending", bay.Floor, sim.Balance.BayRepairPerDay.ToString("0.#")));
                else if (bay != null) _text.Append(Loc.T("inspector.maintenance_bay_on_floor_is_far", bay.Floor, Percent(bayReach)));
                else _text.Append(Loc.T("inspector.no_working_maintenance_bay_reaches_this"));
                RoomState tech = rd.Technician > 0 ? sim.FindRoom(rd.Technician) : null;
                if (tech != null) _text.Append(Loc.T("inspector.repair_technicians_on_floor_are_helping", tech.Floor));
                if (rd.FromBay > 0f) _text.Append(Loc.T("inspector.maintenance_bay_did_yesterday", rd.FromBay.ToString("0.0")));
                if (rd.FromTech > 0f) _text.Append(Loc.T("inspector.repair_technicians_did_yesterday", rd.FromTech.ToString("0.0")));
                if (rd.FromOutside > 0f) _text.Append(Loc.T("inspector.outside_crew_did_yesterday", rd.FromOutside.ToString("0.0")));
                if (rd.Fee > 0) _text.Append(Loc.T("inspector.repair_bill_yesterday", SignedMoney(-rd.Fee)));
                if (bay == null && tech == null && rd.FromOutside <= 0f) _text.Append(Loc.T("inspector.an_outside_crew_comes_after_the", sim.Balance.OutsideCallDays, sim.Balance.OutsideCallDays == 1 ? Loc.T("inspector.day_2") : Loc.T("inspector.days_2"), sim.Balance.OutsideFeeMult.ToString("0.#")));
            }
            if (def.RepairWorkPerStaff > 0f && room.Occupancy == OccupancyState.Occupied)
                _text.Append(Loc.T("inspector.repairs_paid_by_the_tower_yesterday", SignedMoney(room.Business.Repairs)));

            // Wear (Formulas.md 24): what it is, and what it costs.
            if (room.Wear > 0.0005f)
            {
                BalanceDef b = sim.Balance;
                _text.Append(Loc.T("inspector.wear_upkeep", Percent(room.Wear), Percent(b.WearUpkeepFactor * room.Wear)));
                if (room.Wear > b.WearNuisanceStart) _text.Append(Loc.T("inspector.it_is_lowering_the_quiet_score"));
                if (room.Fault <= 0f && room.Wear >= b.BreakdownWearStart) _text.Append(Loc.T("inspector.worn_enough_to_break_down_a"));
                _text.Append('\n');
            }

            // Makers (Formulas.md 43, 44): what a maker makes, holds and sends out, the parts it needs, and what a clinic has to work with.
            if (def.IsProducer && def.RevenuePerStaff > 0)
            {
                BalanceDef b = sim.Balance;
                string goods = GoodsKindName(def.StockKind);
                _text.Append(Loc.T("inspector.makes_up_to_an_hour_at", def.ProducePerHour.ToString("0.#"), goods, room.Stock.ToString("0"), def.StockCapacity.ToString("0"), def.StockKind == GoodsKind.Devices ? Loc.T("inspector.clinics_and_pharmacies_in_the_tower") : Loc.T("inspector.what_is_above"), Percent(b.ExportAboveShare)));
                if (room.ExportedYesterday > 0f) _text.Append(Loc.T("inspector.yesterday_earning_the_tower_a_handling", room.ExportedYesterday.ToString("0")));
                _text.Append(".\n");
                if (def.NeedsInput)
                {
                    for (int slot = 0; slot < def.InputCount; slot++)
                    {
                        string input = GoodsKindName(def.InputKindOf(slot));
                        float held = room.InputStockOf(slot);
                        _text.Append(Loc.T("inspector.on_hand_of", char.ToUpperInvariant(input[0]), input.Substring(1), held.ToString("0"), def.InputCapacityOf(slot).ToString("0"), def.InputPerUnitOf(slot).ToString("0.#"), def.InputKindOf(slot) == GoodsKind.Parts
                                 ? Loc.T("inspector.used_for_each_one_made_a")
                                 : Loc.T("inspector.used_for_each_one_made_they")));
                        if (held < def.InputPerUnitOf(slot)) _text.Append(Loc.T("inspector.it_is_out_of_so_it", input));
                    }
                }
                float output = room.OutputFactor(b);
                if (room.CouldMakeYesterday > 0f)
                    _text.Append(Loc.T("inspector.yesterday_it_made_of_the_its", room.MadeYesterday.ToString("0"), room.CouldMakeYesterday.ToString("0")));
                if (output < 1f)
                    _text.Append(Loc.T("inspector.it_made_less_than_its_staff", goods, Percent(output)));
            }
            // The shared kitchen (Formulas.md 51): the meals it cooked, the food it holds and what it earns.
            if (def.IsKitchen)
            {
                BalanceDef b = sim.Balance;
                _text.Append(Loc.T("inspector.cooked_of_up_to_staff_meals", room.MealsYesterday.ToString("0"), def.MealsPerDay, b.CateringInsidePerStaff, b.CateringOutsidePerStaff));
                _text.Append(Loc.T("inspector.food_on_the_shelf_of_the", room.Stock.ToString("0"), def.StockCapacity.ToString("0")));
                if (room.StockFactor(b) < 1f) _text.Append(Loc.T("inspector.it_is_running_short_so_it"));
                _text.Append('\n');
            }
            // The data relay (Formulas.md 89): the links it carried, what it can carry and what it earns.
            if (def.IsRelay)
            {
                BalanceDef b = sim.Balance;
                float canCarry = room.LinkCapacityYesterday > 0f ? room.LinkCapacityYesterday : def.LinkCapacity;
                _text.Append(Loc.T("inspector.carried_of_up_to_data_links", room.LinksYesterday.ToString("0"), canCarry.ToString("0"), b.DataInsidePerLink, b.DataOutsidePerLink));
                if (room.OpsLinksYesterday > 0f) _text.Append(Loc.T("inspector.of_those_are_added_by_systems_operations", room.OpsLinksYesterday.ToString("0")));
                _text.Append('\n');
            }
            if (def.GoodsPerHour > 0f && def.StockCapacity > 0f && !def.IsKitchen)
            {
                BalanceDef b = sim.Balance;
                if (def.StockKind == GoodsKind.Vehicles)
                {
                    // An entrance with a fleet of its own (Formulas.md 84).
                    float flying = SimMath.Lerp(b.FleetShortShare, 1f, room.StockFactor(b));
                    _text.Append(Loc.T("inspector.vehicles_in_its_fleet_of_wearing", room.Stock.ToString("0"), def.StockCapacity.ToString("0"), (def.GoodsPerHour * 24f).ToString("0.#"), b.VehiclesInsidePrice, b.VehiclesOutsidePrice));
                    if (flying < 1f) _text.Append(Loc.T("inspector.it_is_running_short_so_it_2", Percent(flying)));
                }
                else
                {
                    float supplied = SimMath.Lerp(b.ClinicNoDevicesShare, 1f, room.StockFactor(b));
                    _text.Append(Loc.T("inspector.devices_on_the_shelf_of_using", room.Stock.ToString("0"), def.StockCapacity.ToString("0"), def.GoodsPerHour.ToString("0.#"), b.DevicesInsidePrice, b.DevicesOutsidePrice));
                    if (supplied < 1f) _text.Append(Loc.T("inspector.it_is_running_short_so_it_3", Percent(supplied)));
                }
                _text.Append('\n');
            }
            if (def.IsSanitation)
                _text.Append(Loc.T("inspector.sends_up_to_carts_an_hour", def.WasteCartsPerHour, sim.Balance.WasteDisposalFee));

            // Power and water (Formulas.md 39): what the room draws or supplies, and a shortfall when there is one.
            if (def.PowerSupply > 0f || def.WaterSupply > 0f)
                _text.Append(Loc.T("inspector.supplies_to_the_tower_and_reaches", def.PowerSupply > 0f ? Loc.T("inspector.power", def.PowerSupply.ToString("0")) : Loc.T("inspector.water", def.WaterSupply.ToString("0")), def.UtilityReachFloors));
            if (def.PowerDemand > 0f || def.WaterDemand > 0f)
            {
                UtilityState utilities = sim.State.Economy.Utilities;
                _text.Append(Loc.T("inspector.draws_power_water", def.PowerDemand.ToString("0"), def.WaterDemand.ToString("0")));
                float met = utilities.RatioFor(def, room.Floor, sim.Balance);
                float reach = 1f;
                if (def.PowerDemand > 0f) reach = System.Math.Min(reach, utilities.Cover(0, room.Floor));
                if (def.WaterDemand > 0f) reach = System.Math.Min(reach, utilities.Cover(1, room.Floor));
                if (reach < 1f) _text.Append(Loc.T("inspector.this_floor_is_beyond_the_reach", Percent(met)));
                else if (met < 1f) _text.Append(Loc.T("inspector.the_tower_is_short_this_room", Percent(met)));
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
                _bizGrid.Stat(SignedMoney(room.Business.Revenue), 1f, Loc.T("inspector.sales_yesterday"), Loc.T("inspector.what_the_shop_took"));
                _bizGrid.Stat(SignedMoney(-room.Business.Levy), -room.Business.Levy, Loc.T("inspector.levy"), Loc.T("inspector.the_towers_cut_of_the_sales"));
                if (def.GoodsPerVisit > 0f && def.StockCapacity > 0f)
                {
                    // Goods (Formulas.md 34): what is on the shelves, what is on its way, and what low stock does.
                    float share = room.Stock / def.StockCapacity;
                    float low = sim.Balance.LowStockShare;
                    string state = room.Stock < def.GoodsPerVisit ? Loc.T("inspector.the_shelves_are_empty_so_nobody")
                                 : share < low ? Loc.T("inspector.the_shelves_are_thin_which_puts")
                                 : Loc.T("inspector.enough_on_the_shelves");
                    _bizGrid.Stat(Percent(share), share < low ? -1f : 1f, Loc.T("inspector.stock"), Loc.T("inspector.of_units", room.Stock.ToString("0"), def.StockCapacity.ToString("0"), state));
                    _bizGrid.Fact(room.OnOrder.ToString("0"), Loc.T("inspector.on_its_way"), room.OnOrder > 0f ? Loc.T("inspector.units_with_porters_coming_from_a")
                                  : share < sim.Balance.ReorderShare ? Loc.T("inspector.nothing_coming_no_dock_or_lobby") : Loc.T("inspector.it_orders_again_below", Percent(sim.Balance.ReorderShare)));
                    // Formulas.md 37: what the goods cost, how much of the shelf was made in the tower, what spoils, and the waste waiting.
                    _bizGrid.Stat(SignedMoney(-room.Business.Supplies), -room.Business.Supplies, Loc.T("inspector.goods_bought"), Loc.T("inspector.paid_for_yesterdays_deliveries_goods_made"));
                    if (room.Stock > 0f && room.StockInside > 0f) _bizGrid.Fact(Percent(room.StockInside / room.Stock), Loc.T("inspector.made_in_the_tower"), Loc.T("inspector.share_of_the_shelf_that_came"));
                    if (def.SpoilPerDay > 0f) _bizGrid.Fact(Percent(def.SpoilPerDay), Loc.T("inspector.spoils_a_day"), Loc.T("inspector.share_of_the_shelf_lost_each"));
                    if (def.WasteCapacity > 0f)
                    {
                        float dirt = room.Waste / def.WasteCapacity;
                        float clean = room.CleanFactor(sim.Balance);
                        _bizGrid.Stat(room.Waste.ToString("0"), clean < 1f ? -1f : 1f, Loc.T("inspector.waste_waiting"), Loc.T("inspector.of_units_it_can_hold_tidily", def.WasteCapacity.ToString("0"), (clean < 1f ? Loc.T("inspector.the_mess_is_putting_off_of", Percent(1f - clean)) : dirt > 0f ? Loc.T("inspector.carts_that_bring_goods_take_it") : Loc.T("inspector.none"))));
                    }
                    _bizGrid.Stat(SignedMoney(room.Business.Profit), room.Business.Profit, Loc.T("inspector.left_for_the_tenant"), Loc.T("inspector.sales_less_goods_rent_and_levy"));
                }
                _bizGrid.End();
            }

            else if (def.IsStorage || def.IsProducer)
            {
                // Storage (Formulas.md 36): what it holds and what is coming up from the docks.
                _bizSplit = _text.Length;
                _bizGrid.Begin();
                float share = room.Stock / def.StockCapacity;
                _bizGrid.Stat(Percent(share), share <= 0f ? -1f : 1f, Loc.T("inspector.goods_held"), Loc.T("inspector.of_units_shops_nearer_to_this", room.Stock.ToString("0"), def.StockCapacity.ToString("0")));
                if (def.IsProducer)
                    _bizGrid.Fact(def.ProducePerHour.ToString("0"), Loc.T("inspector.made_an_hour"), room.Stock >= def.StockCapacity - 0.5f ? Loc.T("inspector.units_it_is_full_so_nothing") : Loc.T("inspector.units_each_sold_to_a_shop", sim.Balance.GoodsInsidePrice.ToString("#,##0")));
                else
                    _bizGrid.Fact(room.OnOrder.ToString("0"), Loc.T("inspector.on_its_way"), room.OnOrder > 0f ? Loc.T("inspector.units_with_porters_coming_up_from")
                                  : share < sim.Balance.ReorderShare ? Loc.T("inspector.nothing_coming_the_shops_took_every") : Loc.T("inspector.it_orders_again_below", Percent(sim.Balance.ReorderShare)));
                if (def.SpoilPerDay > 0f) _bizGrid.Fact(Percent(def.SpoilPerDay), Loc.T("inspector.spoils_a_day"), def.IsProducer ? Loc.T("inspector.share_of_the_goods_held_that") : Loc.T("inspector.share_of_the_goods_held_that_2"));
                if (room.Waste >= 0.5f) _bizGrid.Fact(room.Waste.ToString("0"), Loc.T("inspector.waste_waiting"), Loc.T("inspector.units_taken_out_by_the_next"));
                _bizGrid.Fact(def.FreightPerHour.ToString(), Loc.T("inspector.carts_an_hour"), Loc.T("inspector.the_most_it_can_send_out", sim.Balance.CartLoad.ToString("0")));
                _bizGrid.End();
            }

            // Nuisance: how much of each kind reaches the room, and the load that bothers this tenant.
            bool bothered = false;
            for (int k = 0; k < NuisanceKinds.Count; k++) if (def.Sensitivity[k] > 0f) bothered = true;
            if (bothered || room.NuisanceLoad > 0f)
            {
                _text.Append(Loc.T("inspector.nuisance_load", hasDesirability ? "" : "\n", Percent(room.NuisanceLoad)));
                for (int k = 0; k < NuisanceKinds.Count; k++)
                {
                    float value = room.Nuisance[k];
                    if (value <= 0.0005f && def.Sensitivity[k] <= 0f) continue;
                    _text.Append("  ").Append(NuisanceNames[k]).Append(' ').Append(Percent(value));
                    if (def.Sensitivity[k] > 0f) _text.Append(Loc.T("inspector.bothers_them", def.Sensitivity[k].ToString("0.0#")));
                    else _text.Append(Loc.T("inspector.does_not_bother_them"));
                    _text.Append('\n');
                }
                // Where it comes from, strongest first, so the player knows what to move.
                sim.NuisanceSources(room, _nuisanceSources);
                for (int i = 0; i < _nuisanceSources.Count && i < 3; i++)
                {
                    NuisanceSource source = _nuisanceSources[i];
                    int floors = source.Room.Floor - room.Floor;
                    _text.Append(i == 0 ? Loc.T("inspector.mostly_from") : Loc.T("inspector.then")).Append(Game.Presentation.Controllers.PlacementTool.DisplayName(source.Room.Def.Id)).Append(" (").Append(NuisanceNames[(int)source.Kind].ToLowerInvariant())
                         .Append(source.Hours == NuisanceHours.Day ? Loc.T("inspector.by_day") : source.Hours == NuisanceHours.Night ? Loc.T("inspector.in_the_evening_and_at_night") : "").Append("), ");
                    if (floors == 0) _text.Append(Loc.T("inspector.on_this_floor"));
                    else _text.Append(System.Math.Abs(floors)).Append(System.Math.Abs(floors) == 1 ? Loc.T("inspector.floor") : Loc.T("inspector.floors")).Append(floors > 0 ? Loc.T("inspector.above") : Loc.T("inspector.below"));
                    _text.Append('\n');
                }
                if (room.NuisanceLoadDay != room.NuisanceLoadNight)
                    _text.Append(Loc.T("inspector.by_day_at_night", Percent(room.NuisanceLoadDay), Percent(room.NuisanceLoadNight), def.Category == RoomCategory.Residential ? Loc.T("inspector.a_home_minds_the_night_in") : def.Category == RoomCategory.Workplace ? Loc.T("inspector.a_workplace_minds_the_day_in") : ".\n"));
                float pastBearing = Game.Simulation.Population.QuietModel.Unbearable(sim.Balance, room.NuisanceLoad);
                if (pastBearing > 0f && room.Occupancy == OccupancyState.Occupied)
                    _text.Append(pastBearing >= 0.5f ? Loc.T("inspector.this_is_more_than_a_tenant")
                                                     : Loc.T("inspector.this_is_close_to_more_than"));
                if (_nuisanceSources.Count > 0) _text.Append(Loc.T("inspector.a_floor_between_costs_it_more"));
            }

            AppendResidents(sim, room);

            // Tenant tier (Formulas.md 20): where it is, and how far along toward the next one.
            int max = def.MaxTenantTier;
            if (max > 1 && room.Occupancy != OccupancyState.Vacant)
            {
                BalanceDef balance = sim.Balance;
                int tier = room.Tier;
                _text.Append(Loc.T("inspector.tenant_tier_of", tier, max));
                int days = room.TierProgressDays;
                if (room.Occupancy == OccupancyState.MovingOut) _text.Append(Loc.T("inspector.moving_out_no_tier_change"));
                else if (days > 0)
                    _text.Append(Loc.T("inspector.rising_of_days_toward_tier", days, balance.TierDwellDays, tier + 1));
                else if (days < 0)
                    _text.Append(Loc.T("inspector.slipping_of_days_toward_tier", -days, balance.TierDwellDays, tier - 1));
                else _text.Append(Loc.T("inspector.steady"));
                if (tier < max)
                    _text.Append(Loc.T("inspector.up_to_tier_desirability_above_and", tier + 1, Percent(balance.TierUp(tier)), Percent(balance.RecoverThreshold), balance.TierDwellDays));
                else _text.Append(Loc.T("inspector.highest_tier_for_this_room"));
                if (tier > 1)
                    _text.Append(Loc.T("inspector.down_to_tier_desirability_below_for", tier - 1, Percent(balance.TierDown(tier)), balance.TierDwellDays));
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
            g.Heading("", 0f, Loc.T("inspector.business_yesterday"));
            g.Fact(biz.Staffed.ToString("0.#") + " / " + def.JobSlots, Loc.T("inspector.jobs_worked"), Loc.T("inspector.hired", room.Headcount.ToString("0.#")));
            // Worker types (Formulas.md 50): who its jobs need, and what it loses when others do them.
            if (def.WorkerType != WorkerType.General)
            {
                string type = WorkerTypeName(def.WorkerType);
                if (biz.Study > 0f) g.Stat(SignedPercent(biz.Study), biz.Study, Loc.T("inspector.university"), Loc.T("inspector.extra_research_from_a_university_within"));
                if (biz.Research > 0f || def.ResearchPerStaff > 0f) g.Fact(biz.Research.ToString("0.#"), Loc.T("inspector.research_points_earned_today"), Loc.T("inspector.from_its_staff_at_work_spend"));
                if (biz.SkillOutput < 0.995f)
                    g.Stat(SignedPercent(biz.SkillOutput - 1f), biz.SkillOutput - 1f, Loc.T("inspector.short_of", type), Loc.T("inspector.its_jobs_need_the_tower_and", type, Percent(bb.UnskilledOutput), WorkerTypeRemedy(def.WorkerType)));
                else
                    g.Fact(Loc.T("inspector.all"), Loc.T("inspector.jobs_done_by", type), Loc.T("inspector.its_jobs_need_and_enough_live", type));
            }

            g.Heading("", 0f, Loc.T("inspector.inside_the_tower"));
            g.Stat(SignedMoney(biz.Revenue), biz.Revenue, Loc.T("inspector.earned"), Loc.T("inspector.what_the_business_took_in"));
            g.Stat(SignedMoney(-biz.Wages), -biz.Wages, Loc.T("inspector.wages"), Loc.T("inspector.paid_to_staff"));
            g.Stat(SignedMoney(-biz.Supplies), -biz.Supplies, Loc.T("inspector.supplies"), Loc.T("inspector.bought_to_keep_working"));
            g.Stat(SignedMoney(-biz.Rent), -biz.Rent, Loc.T("inspector.rent"), Loc.T("inspector.paid_to_the_tower"));
            g.Stat(SignedMoney(-biz.Levy), -biz.Levy, Loc.T("inspector.levy"), Loc.T("inspector.the_towers_cut_of_the_revenue"));
            g.Stat(SignedMoney(biz.Profit), biz.Profit, Loc.T("inspector.kept"), Loc.T("inspector.of_what_it_earned", Percent(biz.Margin)));
            if (Game.Simulation.Economy.LossModel.Applies(sim.Balance, def) && (room.Losses > 0f || room.ProfitTrend < 0f))
                g.Stat(Loc.T("inspector.of", room.Losses.ToString("0.0"), sim.Balance.LossGraceDays.ToString("0")), -1f, Loc.T("inspector.days_of_losses"), Loc.T("inspector.its_profit_averaged_over_a_few", SignedMoney((long)room.ProfitTrend), sim.Balance.LossGraceDays.ToString("0"), sim.Balance.LossRecoveryPerDay.ToString("0.0")));
            if (def.Sector != SectorKind.None)
            {
                g.Fact("", Loc.T("inspector.sector", SectorName(def.Sector)), null);
                if (def.InputSector != SectorKind.None)
                {
                    RoomState supplier = biz.Supplier >= 0 ? sim.State.Rooms.Find(candidate => candidate.Id == biz.Supplier) : null;
                    g.Stat(SignedMoney(-biz.InputCost), -biz.InputCost, Loc.T("inspector.input_cost", SectorName(def.InputSector)),
                           Loc.T("inspector.bought_inside_the_tower_at_a", Percent(biz.InsideShare), (supplier != null ? Loc.T("inspector.from_room", supplier.Id) : ""), def.InputInsidePerStaff.ToString("N0")));
                }
                g.Stat(SignedPercent(biz.Cluster), biz.Cluster, Loc.T("inspector.cluster"), Loc.T("inspector.extra_revenue_from_linked_staff_nearby", biz.LinkedStaff.ToString("0.#"), bb.ClusterFullStaff.ToString("0")));
            }
            // Staff who live nearby (Formulas.md 59).
            if (def.WorkerType != WorkerType.General)
                g.Stat(SignedPercent(biz.Local), biz.Local, Loc.T("inspector.staff_living_nearby"), Loc.T("inspector.live_within_their_reach_of_this", biz.LocalStaff.ToString("0.#"), WorkerTypeName(def.WorkerType), Percent(bb.LocalStaffBonus), Percent(bb.LocalStaffFullShare)));
            if (biz.Focus != 0f)
                g.Stat(SignedPercent(biz.Focus), biz.Focus, Loc.T("inspector.sector_focus"), def.Sector == sim.State.Economy.Focus.Sector
                    ? Loc.T("inspector.extra_revenue_because_the_tower_leads", sim.State.Economy.Focus.Days, bb.FocusRampDays)
                    : biz.Focus > 0f ? Loc.T("inspector.extra_revenue_because_the_towers_focus", SectorName(sim.State.Economy.Focus.Sector))
                    : Loc.T("inspector.less_revenue_because_the_tower_leads", SectorName(sim.State.Economy.Focus.Sector)));
            if (biz.BankCover > 0f)
                g.Fact(Percent(biz.BankCover), Loc.T("inspector.working_capital"), EstateText.WorkingCapitalLine(sim, biz.BankCover));
            if (def.ManagedSectors > 0)
                g.Fact(def.ManagedSectors.ToString(), Loc.T("inspector.funds_managed"), FundText.HouseRoomLines(sim, room));
            if (biz.Kitchen >= 0 && biz.Catered > 0f)
                g.Stat(SignedMoney(biz.CateringSaved), biz.CateringSaved, Loc.T("inspector.staff_meals"), Loc.T("inspector.cooked_by_the_towers_kitchen_room", Percent(biz.Catered), biz.Kitchen));
            if (biz.Relay >= 0 && biz.Linked > 0f)
                g.Stat(SignedMoney(biz.DataSaved), biz.DataSaved, Loc.T("inspector.data_links"), Loc.T("inspector.carried_by_the_towers_relay_room", Percent(biz.Linked), biz.Relay));
            g.Fact(Percent(biz.FullMargin), Loc.T("inspector.margin_if_fully_hired"), Loc.T("inspector.it_hires_above_and_lets_staff", Percent(bb.MarginHireLow), Percent(bb.MarginFireHigh)));

            bool outsideInputs = def.Sector != SectorKind.None && def.InputSector != SectorKind.None;
            bool cycle = def.CycleSensitivity > 0f && sim.State.Economy.Outside.Valid;
            if (outsideInputs || cycle)
            {
                g.Heading("", 0f, Loc.T("inspector.from_the_outside_economy"));
                if (outsideInputs)
                    g.Fact(Percent(1f - biz.InsideShare), Loc.T("inspector.input_bought_outside"), Loc.T("inspector.at_a_job_and_the_price", def.InputOutsidePerStaff.ToString("N0")));
                if (cycle)
                {
                    float now = sim.State.Economy.Outside.Cycle;
                    g.Stat(SignedPercent(def.CycleSensitivity * now), now, Loc.T("inspector.revenue_from_the_cycle"),
                           Loc.T("inspector.revenue_moves_as_far_as_the", Percent(def.CycleSensitivity), now.ToString("+0.00;-0.00;0.00")));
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
            if (counted) _text.Append(Loc.T("inspector.weight", Percent(weight / totalWeight)));
            else _text.Append(Loc.T("inspector.not_counted_it_would_lower_the"));
        }

        private void AppendPart(string name, float score, float weight, float totalWeight)
        {
            if (weight <= 0f) return;
            _text.Append(Loc.T("inspector.weight_2", name, Percent(score), Percent(weight / totalWeight)));
        }
    
        internal static string WorkerTypeName(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return Loc.T("inspector.tradespeople");
                case WorkerType.Technical: return Loc.T("inspector.technicians");
                case WorkerType.Professional: return Loc.T("inspector.professionals");
                case WorkerType.Research: return Loc.T("inspector.researchers");
                default: return Loc.T("inspector.general_staff");
            }
        }

        private static readonly LocList ResidentWantNames = new LocList(
            "inspector.quiet",
            "inspector.height",
            "inspector.quick_exit",
            "inspector.low_rent",
            "inspector.work_nearby",
            "inspector.clinic",
            "inspector.garden",
            "inspector.shops",
            "inspector.lounge");
        private static readonly LocList WorkerTypeColumns = new LocList("", "inspector.trades", "inspector.tech", "inspector.prof", "inspector.research");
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
            _text.Append(Loc.T("inspector.who_lives_here_working_residents"));
            if (def.HousesType != WorkerType.General)
                _text.Append(Loc.T("inspector.built_for_more_of_them_at", WorkerTypeName(def.HousesType)));
            // The tables sit between the text above and the text below. A home has no business grid, so the split is free.
            if (_bizSplit < 0) _bizSplit = _text.Length;

            StatTable t = _residentTable;
            t.Header(Loc.T("inspector.worker_type"), Loc.T("inspector.here"), Loc.T("inspector.usual"), Loc.T("inspector.fit"));
            for (int k = 1; k < WorkerTypes.Count; k++)
            {
                string name = WorkerTypeName((WorkerType)k);
                t.Row(char.ToUpperInvariant(name[0]) + name.Substring(1));
                t.Cell(1, Percent(p.Share[k]), UnityEngine.Color.white);
                t.Cell(2, Percent(p.BaseShare[k]), GridNeutral);
                t.Cell(3, Loc.T("inspector.x", p.Multiplier[k].ToString("0.00")), StatGrid.SignColour(p.Multiplier[k] - 1f));
            }
            t.Row(Loc.T("inspector.general_staff_2"));
            t.Cell(1, Percent(p.Share[0]), UnityEngine.Color.white);
            t.Caption(Loc.T("inspector.here_share_of_this_homes_working"));

            StatTable w = _wantsTable;
            w.Header(Loc.T("inspector.they_want"), WorkerTypeColumns[1], WorkerTypeColumns[2], WorkerTypeColumns[3], WorkerTypeColumns[4]);
            for (int want = 0; want < ResidentWants.Count; want++)
            {
                w.Row(ResidentWantNames[want]);
                for (int k = 1; k < WorkerTypes.Count; k++)
                {
                    if (balance.WantsOf((WorkerType)k)[want] <= 0f) continue;
                    bool enough = p.Score[k][want] >= 0.6f;
                    if (enough && p.Offered[k][want]) w.Cell(k, Loc.T("inspector.has"), Gain);
                    else if (!enough) w.Cell(k, p.Offered[k][want] ? Loc.T("inspector.lacks") : Loc.T("inspector.none"), Loss);
                }
            }
            w.Caption(Loc.T("inspector.has_this_home_gives_them_enough"));

            // Education (Formulas.md 63): what a school or university within reach adds, or that there is one but it does not reach here.
            if (room.TaughtVocational > 0f) _text.Append(Loc.T("inspector.trade_school_in_reach_trades_and", Percent(room.TaughtVocational)));
            if (room.TaughtHigher > 0f) _text.Append(Loc.T("inspector.university_in_reach_professional_and_research", Percent(room.TaughtHigher)));
            if (room.TaughtRentPremium > 0f) _text.Append(Loc.T("inspector.rent_premium_for_the_school_or", Percent(room.TaughtRentPremium)));
            // A home built for one kind of worker counts in full toward a cluster; the mixed apartment counts a share (Formulas.md 59).
            bool mixedHome = def.HousesType == WorkerType.General;
            float clusterCounts = mixedHome ? balance.ClusterMixedHomeShare : 1f;
            _text.Append(Loc.T("inspector.rent_premium_of_them_have_matching", Percent(balance.NearWorkRentPremium * p.NearWorkShare * clusterCounts), Percent(p.NearWorkShare), Percent(balance.NearWorkRentPremium * clusterCounts)));
            if (mixedHome) _text.Append(Loc.T("inspector.a_mixed_home_counts_of_what", Percent(clusterCounts)));
            _text.Append('\n');
            if (def.Patience > 1f)
                _text.Append(Loc.T("inspector.its_residents_accept_trips_longer_and", Percent(def.Patience - 1f)));
            _text.Append(Loc.T("inspector.work_nearby_counts_for_every_home"));
        }

        private static string WorkerTypeRemedy(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return Loc.T("inspector.crew_quarters_house_them_most_of");
                case WorkerType.Technical: return Loc.T("inspector.technicians_studios_house_them_most_of");
                case WorkerType.Research: return Loc.T("inspector.research_residences_house_them_most_of");
                default: return Loc.T("inspector.professional_suites_house_them_most_of");
            }
        }

        private static string GoodsKindName(GoodsKind kind)
        {
            switch (kind)
            {
                case GoodsKind.Devices: return Loc.T("inspector.devices");
                case GoodsKind.Parts: return Loc.T("inspector.parts");
                case GoodsKind.Vehicles: return Loc.T("inspector.vehicles");
                case GoodsKind.Food: return Loc.T("inspector.food");
                default: return Loc.T("inspector.goods");
            }
        }

        private static string SectorName(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return Loc.T("inspector.construction");
                case SectorKind.CivilEngineering: return Loc.T("inspector.civil_engineering");
                case SectorKind.Software: return Loc.T("inspector.software_and_systems");
                case SectorKind.Marketing: return Loc.T("inspector.marketing");
                case SectorKind.Laboratory: return Loc.T("inspector.laboratory_work");
                case SectorKind.MedicalDevices: return Loc.T("inspector.medical_devices");
                case SectorKind.Automotive: return Loc.T("inspector.vehicles");
                case SectorKind.Repair: return Loc.T("inspector.repairs");
                case SectorKind.Finance: return Loc.T("inspector.finance");
                default: return Loc.T("inspector.none");
            }
        }
}
}
