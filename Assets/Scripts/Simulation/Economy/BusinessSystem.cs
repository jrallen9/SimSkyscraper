using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Tenant businesses (Formulas.md 29), worked out once a day before demand and the ledger. An office has revenue, wages,
    /// supplies, rent and the tower's levy, and from its margin it hires or lets staff go. A shop's day is its sales, which
    /// the levy on sales is taken from. The results are derived, kept in <see cref="RoomState.Business"/> for the inspector and the ledger;
    /// only the headcount a business has settled at (<see cref="RoomState.Unhired"/>) is saved.
    /// </summary>
    /// <summary>
    /// A business that loses money leaves its room (Formulas.md 82). Counted here once a day from the day's books; the
    /// warning and the move-out are raised with every other move-out, in the occupancy pass.
    /// </summary>
    public static class LossModel
    {
        public static bool Applies(BalanceDef balance, RoomDef def) { return balance.LossGraceDays > 0f && def.RevenuePerStaff > 0; }

        /// <summary>The business is far enough into its losses to be warned about.</summary>
        public static bool Warned(BalanceDef balance, RoomState room)
        {
            return Applies(balance, room.Def) && room.Losses >= balance.WarningShare * balance.LossGraceDays;
        }

        public static bool Leaves(BalanceDef balance, RoomState room)
        {
            return Applies(balance, room.Def) && room.Losses >= balance.LossGraceDays;
        }

        internal static void Count(BalanceDef balance, RoomState room, BusinessDay day)
        {
            if (!Applies(balance, room.Def)) return;
            // The trend moves toward the day's profit; a tenant's first day starts from nothing, so it cannot be judged on one day.
            float tau = Math.Max(1f, balance.LossTrendDays);
            room.ProfitTrend += (day.Profit - room.ProfitTrend) / tau;
            if (room.ProfitTrend < 0f && day.Rent > 0)
                room.Losses += Math.Min(1f, -room.ProfitTrend / day.Rent);
            else if (room.ProfitTrend >= 0f)
                room.Losses = Math.Max(0f, room.Losses - balance.LossRecoveryPerDay);
        }

        /// <summary>
        /// What the chance of letting a room is multiplied by after a business failed in it: nothing on the day it left,
        /// rising smoothly to the usual chance over LossVacancyDays. 1 for any other room.
        /// </summary>
        public static float LetFactor(TowerSim sim, RoomState room)
        {
            if (room.Occupancy != OccupancyState.Vacant || room.TopFactor != FactorId.Losses || room.VacatedOnDay < 0) return 1f;
            float wait = sim.Balance.LossVacancyDays;
            return wait <= 0f ? 1f : SimMath.Smoothstep(0f, wait, sim.CurrentDay - room.VacatedOnDay);
        }
    }

    internal sealed class BusinessSystem : ISimSystem
    {
        public string Name { get { return "Business"; } }

        // Per room, by index in the room list, for the day's run (Formulas.md 30). Derived, never saved.
        private float[] _staffed = new float[0];
        private float[] _inside = new float[0];
        private float[] _cluster = new float[0];
        private float[] _linked = new float[0];
        private int[] _supplier = new int[0];
        private float[] _load = new float[0];
        private float[] _catered = new float[0];
        private int[] _kitchen = new int[0];
        private float[] _meals = new float[0];
        private float[] _bank = new float[0];
        private float[] _data = new float[0];
        private int[] _relay = new int[0];
        private float[] _links = new float[0];

        /// <summary>
        /// Sector inputs and clusters (Formulas.md 30). A business buys its input from the supplier in the tower that reaches it
        /// best; a supplier with too many buyers serves each worse; whatever is not served inside is bought outside at the higher price.
        /// Nothing stops: a missing supplier only costs more.
        /// </summary>
        private void ComputeSectors(TowerSim sim, float fill)
        {
            List<RoomState> rooms = sim.State.Rooms;
            BalanceDef balance = sim.Balance;
            int n = rooms.Count;
            if (_staffed.Length < n)
            {
                _staffed = new float[n]; _inside = new float[n]; _cluster = new float[n]; _linked = new float[n];
                _supplier = new int[n]; _load = new float[n];
                _catered = new float[n]; _kitchen = new int[n]; _meals = new float[n]; _bank = new float[n];
                _data = new float[n]; _relay = new int[n]; _links = new float[n];
            }
            for (int i = 0; i < n; i++)
            {
                RoomState r = rooms[i];
                _inside[i] = 0f; _cluster[i] = 0f; _linked[i] = 0f; _supplier[i] = -1; _load[i] = 0f;
                _staffed[i] = r.Occupancy == OccupancyState.Occupied && r.Def.RevenuePerStaff > 0 && r.HasAccess && r.Fault <= 0f ? r.Headcount * fill : 0f;
            }
            // Which supplier each buyer uses, and how much each supplier is asked to supply.
            for (int i = 0; i < n; i++)
            {
                RoomDef buyer = rooms[i].Def;
                if (_staffed[i] <= 0f || buyer.InputSector == SectorKind.None) continue;
                float best = 0f;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || _staffed[j] <= 0f) continue;
                    RoomDef supplier = rooms[j].Def;
                    if (supplier.Sector != buyer.InputSector || supplier.SupplyPerStaff <= 0f) continue;
                    float reach = Reach(sim, rooms[j], rooms[i]);
                    if (reach > best) { best = reach; _supplier[i] = j; }
                }
                if (_supplier[i] >= 0) _load[_supplier[i]] += _staffed[i];
            }
            for (int i = 0; i < n; i++)
            {
                int j = _supplier[i];
                if (j < 0) continue;
                float capacity = _staffed[j] * rooms[j].Def.SupplyPerStaff;
                float served = Math.Min(1f, capacity / Math.Max(_load[j], 1e-6f));
                _inside[i] = Reach(sim, rooms[j], rooms[i]) * served;
            }
            // Staff meals (Formulas.md 51): each business is fed by the shared kitchen it reaches best, as far as the kitchen's
            // capacity and food go round. The kitchen's capacity is shared in proportion among the staff that ask.
            for (int i = 0; i < n; i++) { _catered[i] = 0f; _kitchen[i] = -1; _meals[i] = 0f; }
            for (int i = 0; i < n; i++)
            {
                if (_staffed[i] <= 0f) continue;
                float best = 0f;
                for (int j = 0; j < n; j++)
                {
                    RoomState k = rooms[j];
                    if (!k.Def.IsKitchen || !k.HasAccess || k.Fault > 0f) continue;
                    float reach = Reach(sim, k, rooms[i]);
                    if (reach > best) { best = reach; _kitchen[i] = j; }
                }
                if (_kitchen[i] >= 0) _meals[_kitchen[i]] += _staffed[i] * best;
            }
            for (int i = 0; i < n; i++)
            {
                int j = _kitchen[i];
                if (j < 0) continue;
                float capacity = rooms[j].Def.MealsPerDay * rooms[j].StockFactor(balance);
                float served = Math.Min(1f, capacity / Math.Max(_meals[j], 1e-6f));
                _catered[i] = Reach(sim, rooms[j], rooms[i]) * served;
            }
            for (int j = 0; j < n; j++)
                if (rooms[j].Def.IsKitchen) rooms[j].MealsYesterday = Math.Min(_meals[j], rooms[j].Def.MealsPerDay * rooms[j].StockFactor(balance));
            ComputeLinks(sim, n);
            // The cluster: staff of the sectors a business buys from or sells to, within reach.
            for (int i = 0; i < n; i++)
            {
                RoomDef def = rooms[i].Def;
                if (_staffed[i] <= 0f || def.Sector == SectorKind.None) continue;
                float linked = 0f;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || _staffed[j] <= 0f) continue;
                    RoomDef other = rooms[j].Def;
                    if (other.Sector == SectorKind.None || (other.Sector != def.InputSector && other.InputSector != def.Sector)) continue;
                    linked += _staffed[j] * Reach(sim, rooms[j], rooms[i]);
                }
                _linked[i] = linked;
                _cluster[i] = balance.ClusterBonus * SimMath.Smoothstep(0f, balance.ClusterFullStaff, linked);
            }
        }

        /// <summary>
        /// Data links (Formulas.md 89): each business that uses data is carried by the relay that reaches its floor best, as far as
        /// the relay's capacity goes round. Systems operations staff on floors the relay reaches add to what it carries.
        /// </summary>
        private void ComputeLinks(TowerSim sim, int n)
        {
            List<RoomState> rooms = sim.State.Rooms;
            BalanceDef balance = sim.Balance;
            for (int i = 0; i < n; i++) { _data[i] = 0f; _relay[i] = -1; _links[i] = 0f; }
            bool any = false;
            for (int j = 0; j < n; j++)
            {
                RoomState relay = rooms[j];
                if (!relay.Def.IsRelay) continue;
                relay.LinksYesterday = 0f; relay.LinkCapacityYesterday = 0f; relay.OpsLinksYesterday = 0f;
                if (!relay.HasAccess || relay.Fault > 0f) continue;
                any = true;
                float ops = 0f;
                for (int i = 0; i < n; i++)
                    if (_staffed[i] > 0f && rooms[i].Def.OpsLinksPerStaff > 0f) ops += _staffed[i] * rooms[i].Def.OpsLinksPerStaff * FloorReach(relay, rooms[i]);
                relay.OpsLinksYesterday = Math.Min(ops, relay.Def.LinkCapacity * balance.OpsLinkGainMax);
                relay.LinkCapacityYesterday = relay.Def.LinkCapacity + relay.OpsLinksYesterday;
            }
            if (!any) return;
            for (int i = 0; i < n; i++)
            {
                if (_staffed[i] <= 0f || rooms[i].Def.DataPerStaff <= 0f) continue;
                float best = 0f;
                for (int j = 0; j < n; j++)
                {
                    RoomState relay = rooms[j];
                    if (relay.LinkCapacityYesterday <= 0f || !relay.Def.IsRelay) continue;
                    float reach = FloorReach(relay, rooms[i]);
                    if (reach > best) { best = reach; _relay[i] = j; }
                }
                if (_relay[i] >= 0) _links[_relay[i]] += _staffed[i] * rooms[i].Def.DataPerStaff * best;
            }
            for (int i = 0; i < n; i++)
            {
                int j = _relay[i];
                if (j < 0) continue;
                float served = Math.Min(1f, rooms[j].LinkCapacityYesterday / Math.Max(_links[j], 1e-6f));
                _data[i] = FloorReach(rooms[j], rooms[i]) * served;
            }
            for (int j = 0; j < n; j++)
                if (rooms[j].Def.IsRelay) rooms[j].LinksYesterday = Math.Min(_links[j], rooms[j].LinkCapacityYesterday);
        }

        /// <summary>How well a relay reaches a room, by floors alone: 1 on its own floor, falling evenly to 0 one floor past its reach (Formulas.md 89).</summary>
        internal static float FloorReach(RoomState relay, RoomState room)
        {
            return SimMath.Clamp01(1f - Math.Abs(relay.Floor - room.Floor) / (relay.Def.UtilityReachFloors + 1f));
        }

        internal static float Reach(TowerSim sim, RoomState from, RoomState to)
        {
            float reachTicks = sim.Balance.InputReachTicks;
            if (!from.HasAccess || !to.HasAccess || reachTicks <= 0f) return 0f;
            RouteEntry route = sim.Routes.Get(from, to);
            if (!route.Found) return 0f;
            return 1f - SimMath.Smoothstep(sim.Balance.ReachSoftStart * reachTicks, reachTicks, route.Cost);
        }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            float jobs = 0f, residentWorkers = 0f;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied) continue;
                jobs += room.Headcount;
                if (room.Def.Category == RoomCategory.Residential && room.Cohort != null)
                    residentWorkers += room.OccupantCount * room.Cohort.WorkersPerOccupant;
            }
            LabourMarket labour = LabourMarketModel.Compute(sim, jobs, residentWorkers);
            // Jobs that nobody comes to do earn nothing, and the business still pays its rent.
            float fill = jobs > 0f ? (labour.FilledByResidents + labour.FilledByOutside) / jobs : 0f;
            SkillMarket[] skills = sim.State.Demand.Skills = SkillMarketModel.Compute(sim, labour, sim.State.Demand.Skills);
            float[] sliders = sim.State.Economy.RentSliders;
            float[] levies = sim.State.Economy.LevyRates;
            ComputeSectors(sim, fill);
            // Working capital from the bank branches in reach (Formulas.md 73).
            FinanceModel.Cover(sim, _staffed, _bank);
            OutsideCycleModel.Refresh(sim);
            OutsideEconomy outside = sim.State.Economy.Outside;
            float cycle = outside.Cycle;
            double outsidePrice = 1.0 + balance.OutsidePriceCycleGain * cycle;
            double inputOutside = 0.0, inputAll = 0.0, revenueAll = 0.0, revenueSwing = 0.0, mealIncome = 0.0;
            float researchToday = 0f;
            float focusBonus = sim.FocusBonus;
            SectorKind focusSector = sim.State.Economy.Focus.Sector, focusLinked = sim.FocusLinkedSector;
            bool focusAtWork = false;
            // Standing programmes (Formulas.md 68): markets lift every business's revenue, methods every laboratory's research.
            float marketsGain = sim.ProgrammeGain(ProgrammeKind.Markets), methodsGain = sim.ProgrammeGain(ProgrammeKind.Methods);
            float computeGain = balance.ComputeResearchGain * sim.State.Estate.ComputeCover;

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                room.Business = default(BusinessDay);
                if (room.Occupancy != OccupancyState.Occupied) continue;
                if (def.RevenuePerStaff > 0)
                {
                    double tier = balance.TierRentMult(room.Tier);
                    // A room out of order earns nothing, but its staff are still paid (Formulas.md 42).
                    float paid = room.Headcount * fill;
                    float staffed = room.Fault > 0f ? 0f : paid;
                    float inside = _inside[i];
                    double inputPerStaff = def.InputSector == SectorKind.None ? 0.0
                        : (inside * def.InputInsidePerStaff + (1f - inside) * def.InputOutsidePerStaff * outsidePrice) * tier;
                    // The cluster and the outside cycle both scale what a staffed job earns (Formulas.md 30, 31).
                    // A maker with nowhere to put its goods earns less (Formulas.md 43).
                    double clusterMult = (1.0 + _cluster[i]) * Math.Max(0.0, 1.0 + def.CycleSensitivity * cycle) * room.OutputFactor(balance);
                    // Jobs done by people without the skill they need earn less (Formulas.md 50).
                    float skillOutput = skills[(int)def.WorkerType].Output;
                    clusterMult *= skillOutput;
                    // The tower's sector focus (Formulas.md 56): the focused sector earns more, the sector it buys from a share of that, and every other sector a little less.
                    float focusGain = def.Sector == SectorKind.None ? 0f : def.Sector == focusSector ? focusBonus : def.Sector == focusLinked ? focusBonus * balance.FocusLinkedShare : -focusBonus * balance.FocusOtherCut;
                    clusterMult *= 1.0 + focusGain;
                    if (def.Sector == focusSector && staffed > 0f) focusAtWork = true;
                    // Staff who live nearby (Formulas.md 59): skilled residents of this room's type within their reach of it.
                    float localShare = def.WorkerType == WorkerType.General || staffed <= 0f ? 0f : SimMath.Clamp01(room.LocalStaff / (staffed * balance.LocalStaffFullShare));
                    float localGain = balance.LocalStaffBonus * localShare;
                    clusterMult *= 1.0 + localGain;
                    clusterMult *= 1.0 + marketsGain;
                    BusinessDay day;
                    day.Valid = true;
                    day.Staffed = staffed;
                    day.Repairs = room.Repair.Earned;
                    day.Commission = 0;
                    day.Revenue = SimMath.RoundMoney(staffed * (double)def.RevenuePerStaff * tier * clusterMult) + day.Repairs;
                    day.Wages = SimMath.RoundMoney(paid * (double)def.WagePerStaff * tier);
                    day.InputCost = SimMath.RoundMoney(staffed * inputPerStaff);
                    // A maker also pays for the parts delivered to it that day (Formulas.md 44).
                    day.Supplies = SimMath.RoundMoney(staffed * (double)def.SuppliesPerStaff * tier) + day.InputCost + room.GoodsCostYesterday;
                    // Meals from a shared kitchen cost the business less than the caterer outside, and the tower is paid for them (Formulas.md 51).
                    float catered = _catered[i];
                    day.Catered = catered;
                    day.Kitchen = _kitchen[i] >= 0 ? rooms[_kitchen[i]].Id : -1;
                    day.CateringSaved = Math.Min(day.Supplies, SimMath.RoundMoney(staffed * (double)catered * (balance.CateringOutsidePerStaff - balance.CateringInsidePerStaff)));
                    day.Supplies -= day.CateringSaved;
                    mealIncome += staffed * (double)catered * balance.CateringInsidePerStaff;
                    // Data links over a relay in the tower cost the business less than a carrier outside, and the tower is paid for them (Formulas.md 89).
                    double linksCarried = staffed * (double)def.DataPerStaff * _data[i];
                    day.Linked = _data[i];
                    day.Relay = _relay[i] >= 0 ? rooms[_relay[i]].Id : -1;
                    day.DataSaved = Math.Min(day.Supplies, SimMath.RoundMoney(linksCarried * (balance.DataOutsidePerLink - balance.DataInsidePerLink)));
                    day.Supplies -= day.DataSaved;
                    mealIncome += linksCarried * balance.DataInsidePerLink;
                    if (def.InputSector != SectorKind.None)
                    {
                        inputAll += staffed * inputPerStaff;
                        inputOutside += staffed * (1f - inside) * def.InputOutsidePerStaff * outsidePrice * tier;
                    }
                    revenueAll += day.Revenue;
                    revenueSwing += day.Revenue * (double)def.CycleSensitivity;
                    day.InsideShare = inside;
                    day.Supplier = _supplier[i] >= 0 ? rooms[_supplier[i]].Id : -1;
                    day.Cluster = _cluster[i];
                    day.SkillOutput = skillOutput;
                    day.Focus = focusGain;
                    day.Local = localGain;
                    day.LocalStaff = room.LocalStaff;
                    // Research (Formulas.md 53): points from the staff at work, fewer when the jobs are done by people without the skill.
                    day.Study = def.ResearchPerStaff > 0f ? room.StudyGain : 0f;
                    // A tower that leads with the research sector earns more points, and one that leads with another a little fewer (Formulas.md 56).
                    // Laboratories whose compute the owner's racks cover research faster (Formulas.md 78).
                    day.Research = staffed * def.ResearchPerStaff * skillOutput * (1f + localGain) * (1f + day.Study) * (1f + focusGain) * (1f + methodsGain) * (1f + computeGain);
                    researchToday += day.Research;
                    day.LinkedStaff = _linked[i];
                    day.BankCover = _bank[i];
                    // The focus's rent premium (Formulas.md 56) is rent the business pays, so it comes off its profit.
                    day.Rent = SimMath.RoundMoney((double)def.BaseRent * tier * sliders[(int)def.Category] * (1.0 + sim.FocusRentPremiumOf(def)));
                    day.Levy = SimMath.RoundMoney(day.Revenue * (double)levies[(int)def.LevyKind]);
                    day.Profit = day.Revenue - day.Wages - day.Supplies - day.Rent - day.Levy;
                    day.Margin = day.Revenue > 0 ? (float)((double)day.Profit / day.Revenue) : -1f;
                    double levyRate = levies[(int)def.LevyKind];
                    double fullRevenue = def.JobSlots * (double)fill * def.RevenuePerStaff * tier * clusterMult;
                    double fullProfit = fullRevenue * (1.0 - levyRate) - def.JobSlots * (double)fill * ((def.WagePerStaff + def.SuppliesPerStaff) * tier + inputPerStaff - catered * (double)(balance.CateringOutsidePerStaff - balance.CateringInsidePerStaff)
                        - def.DataPerStaff * (double)_data[i] * (balance.DataOutsidePerLink - balance.DataInsidePerLink)) - day.Rent;
                    day.FullMargin = fullRevenue > 0.0 ? (float)(fullProfit / fullRevenue) : -1f;
                    room.Business = day;

                    // Hire when the business would do well fully staffed, let go when it would not, and change nothing in the band between.
                    float hire = balance.HireStepPerDay * SimMath.Smoothstep(balance.MarginHireLow, balance.MarginHireHigh, day.FullMargin);
                    float fire = balance.FireStepPerDay * (1f - SimMath.Smoothstep(balance.MarginFireLow, balance.MarginFireHigh, day.FullMargin));
                    // A business a bank branch keeps in working capital rides out a slump: it lets staff go more slowly (Formulas.md 73).
                    fire *= 1f - balance.WorkingCapitalRelief * day.BankCover;
                    room.Unhired = Math.Max(0f, Math.Min(1f - balance.MinHeadcountShare, room.Unhired - hire + fire));
                    LossModel.Count(balance, room, day);
                }
                else if (def.Category == RoomCategory.Commercial && def.SpendPerVisit > 0)
                {
                    BusinessDay day = default(BusinessDay);
                    day.Valid = true;
                    day.Revenue = SimMath.RoundMoney(room.VisitsYesterday * (double)def.SpendPerVisit * Math.Max(0.0, 1.0 + balance.SpendCycleGain * cycle));
                    day.Levy = SimMath.RoundMoney(day.Revenue * (double)levies[(int)def.LevyKind]);
                    // What the shop paid for goods delivered that day (Formulas.md 37), and what it has left.
                    day.Supplies = room.GoodsCostYesterday;
                    day.Rent = SimMath.RoundMoney((double)def.BaseRent * balance.TierRentMult(room.Tier) * sliders[(int)def.Category]);
                    day.Profit = day.Revenue - day.Supplies - day.Rent - day.Levy;
                    day.Margin = day.Revenue > 0 ? (float)((double)day.Profit / day.Revenue) : 0f;
                    room.Business = day;
                }
            }
            // The owner's commissions (Formulas.md 77) are a day's revenue for the sector that is making them.
            CommissionModel.Work(sim);
            // What the businesses paid the tower's kitchens for their staff's meals: the tower's own goods, sold.
            // A day with the focused sector at work counts toward the bonus; a day without one does not, and takes nothing away.
            if (focusSector != SectorKind.None && focusAtWork && sim.State.Economy.Focus.Days < balance.FocusRampDays) sim.State.Economy.Focus.Days++;
            ResearchState research = sim.State.Research;
            research.PerDay = researchToday;
            research.Points += researchToday;
            research.Earned += researchToday;
            long meals = SimMath.RoundMoney(mealIncome);
            if (meals > 0) sim.Post(LedgerCategory.GoodsSales, meals);
            float filled = labour.FilledByResidents + labour.FilledByOutside;
            outside.JobsFilledFromOutside = filled > 0f ? labour.FilledByOutside / filled : 0f;
            outside.ResidentsWorkingOutside = labour.ResidentWorkers > 0f ? labour.WorkOutside / labour.ResidentWorkers : 0f;
            outside.InputsBoughtOutside = inputAll > 0.0 ? (float)(inputOutside / inputAll) : 0f;
            outside.RevenueSensitivity = revenueAll > 0.0 ? (float)(revenueSwing / revenueAll) : 0f;
        }
    }
}
