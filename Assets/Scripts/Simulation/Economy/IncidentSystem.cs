using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Small incidents (Formulas.md 83; OpenDecisions OD-20 option A), worked out once a day after the breakdowns. A room where people
    /// live or work can have a medical call, any tenant's room a small fire, a shop a theft. The tower's own clinic or security post
    /// answers by how well it reaches the room; what it does not cover the city's services do, for a bill and an unhappy tenant.
    /// Nothing is lost for good: an incident costs money, a little wear after a fire, and satisfaction that comes back in days.
    /// </summary>
    internal sealed class IncidentSystem : ISimSystem
    {
        public string Name { get { return "Incident"; } } // text: not shown

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            float fade = balance.IncidentMemoryDays > 0f ? 1f / balance.IncidentMemoryDays : 1f;
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].IncidentHurt > 0f) rooms[i].IncidentHurt = Math.Max(0f, rooms[i].IncidentHurt - fade);
            if (!IncidentModel.On(sim)) return;

            // The draws come from a stream of their own, started from the saved random state and the day: the same save has the same
            // incidents, and no other draw in the tower moves because incidents exist.
            ulong stream = sim.State.Rng.State ^ (0xD1B54A32D192ED03UL * (ulong)(sim.CurrentDay + 1));
            long cost = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (!IncidentModel.CanHave(room)) continue;
                float medical = IncidentModel.MedicalChance(balance, room);
                float fire = IncidentModel.FireChance(balance, room);
                float theft = IncidentModel.TheftChance(balance, room);
                float draw = SimRandom.NextFloat(ref stream);
                if (draw >= medical + fire + theft) continue;
                IncidentKind kind = draw < medical ? IncidentKind.Medical : draw < medical + fire ? IncidentKind.Fire : IncidentKind.Theft;

                int responder;
                float cover = BreakdownSystem.FacilityReach(sim, room, IncidentModel.AnsweredBy(kind), out responder);
                long bill = IncidentModel.Bill(balance, kind, cover);
                room.IncidentDay = sim.CurrentDay;
                room.IncidentKind = kind;
                room.IncidentCover = cover;
                room.IncidentResponder = responder;
                room.IncidentCost = bill;
                room.IncidentHurt = Math.Max(room.IncidentHurt, balance.IncidentHurtMax * (1f - cover));
                if (kind == IncidentKind.Fire) room.Wear = SimMath.Clamp01(room.Wear + balance.IncidentFireWear * (1f - cover));
                cost += bill;
                sim.Events.Raise(new IncidentHappened { RoomId = room.Id, Kind = kind, Cover = cover, Responder = responder, Cost = bill });
            }
            if (cost != 0) sim.Post(LedgerCategory.Incidents, -cost);
        }
    }

    /// <summary>The numbers of Formulas.md 83 in one place, for the daily run, the inspector and the tests.</summary>
    public static class IncidentModel
    {
        public static bool On(TowerSim sim)
        {
            return sim.Balance.IncidentStartDay >= 0 && sim.CurrentDay >= sim.Balance.IncidentStartDay;
        }

        /// <summary>Only a room with a tenant in it and a way in: not an empty room, a lobby or the tower's own facilities.</summary>
        public static bool CanHave(RoomState room)
        {
            RoomCategory c = room.Def.Category;
            return room.Occupancy == OccupancyState.Occupied && room.HasAccess && !room.Def.ProvidesService &&
                   (c == RoomCategory.Residential || c == RoomCategory.Workplace || c == RoomCategory.Commercial);
        }

        public static float MedicalChance(BalanceDef balance, RoomState room)
        {
            return balance.IncidentMedicalPerPersonDay * (room.OccupantCount + room.Headcount);
        }

        public static float FireChance(BalanceDef balance, RoomState room)
        {
            return balance.IncidentFirePerDay * (1f + balance.IncidentFireWearGain * room.Wear);
        }

        public static float TheftChance(BalanceDef balance, RoomState room)
        {
            return room.Def.Category == RoomCategory.Commercial ? balance.IncidentTheftPerVisit * room.VisitsYesterday : 0f;
        }

        /// <summary>A clinic answers a medical call; a security post answers a fire and a theft.</summary>
        public static ServiceKind AnsweredBy(IncidentKind kind)
        {
            return kind == IncidentKind.Medical ? ServiceKind.Medical : ServiceKind.Security;
        }

        public static long FullCost(BalanceDef balance, IncidentKind kind)
        {
            return kind == IncidentKind.Medical ? balance.IncidentCost_Medical : kind == IncidentKind.Fire ? balance.IncidentCost_Fire : balance.IncidentCost_Theft;
        }

        public static string Name(IncidentKind kind)
        {
            return kind == IncidentKind.Medical ? Loc.T("incident.medical_call") : kind == IncidentKind.Fire ? Loc.T("incident.small_fire") : Loc.T("incident.theft");
        }

        /// <summary>
        /// One line on a room's last incident for the alert row and the inspector: what happened, who answered and how well, and the bill.
        /// responderName is the answering room's name on screen, or null when the city's services came.
        /// </summary>
        public static string Describe(RoomState room, string responderName, int today)
        {
            if (room.IncidentDay < 0) return "";
            int ago = today - room.IncidentDay;
            string when = ago <= 0 ? Loc.T("incident.today") : ago == 1 ? Loc.T("incident.yesterday") : Loc.T("incident.days_ago", ago);
            string who = responderName == null || room.IncidentResponder < 0 || room.IncidentCover <= 0f
                ? Loc.T("incident.nothing_of_the_towers_in_reach")
                : Loc.T("incident.answered_by_the_in_reach", responderName, (room.IncidentCover * 100f).ToString("0"));
            return Loc.T("incident.cost", Name(room.IncidentKind), when, who, Setting.Money(room.IncidentCost));
        }

        /// <summary>What the tower pays: the full cost with no answer, falling evenly to the covered share with a full one.</summary>
        public static long Bill(BalanceDef balance, IncidentKind kind, float cover)
        {
            return SimMath.RoundMoney(FullCost(balance, kind) * (double)SimMath.Lerp(1f, balance.IncidentCoveredCostShare, SimMath.Clamp01(cover)));
        }
    }
}
