using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Tower
{
    /// <summary>
    /// Runs only when a command marked something dirty. Rebuilds the regions of dirty floors,
    /// patches the transport graph, revalidates room access and reachability, and invalidates
    /// the cached routes and travelling batches that the change can affect (ADR004, anti-pattern A6).
    /// </summary>
    internal sealed class TopologySystem : ISimSystem
    {
        public string Name { get { return "Topology"; } }

        public void Run(TowerSim sim)
        {
            if (sim.DirtyFloors.Count == 0 && !sim.TransportsDirty) return;
            Rebuild(sim, true);
        }

        /// <summary>Used after a load: rebuilds every derived structure without raising events or touching saved state.</summary>
        public static void RebuildAll(TowerSim sim)
        {
            for (int f = sim.Grid.MinFloor; f <= sim.Grid.MaxFloor; f++) sim.MarkFloorDirty(f);
            sim.TransportsDirty = true;
            Rebuild(sim, false);
        }

        private static void Rebuild(TowerSim sim, bool live)
        {
            TowerGrid grid = sim.Grid;
            List<int> dirty = sim.DirtyFloors;
            for (int i = 0; i < dirty.Count; i++)
            {
                grid.RebuildRegions(dirty[i]);
                sim.Graph.InvalidateFloor(dirty[i]);
                sim.FreightGraph.InvalidateFloor(dirty[i]);
                if (live) sim.Events.Raise(new TopologyChanged { Floor = dirty[i] });
            }
            sim.Graph.RebuildNodes();
            sim.FreightGraph.RebuildNodes();

            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
                if (sim.FloorDirty[rooms[i].Floor - grid.MinFloor]) FindAccess(sim, rooms[i]);

            if (live)
            {
                UpdateReachability(sim);
                sim.Routes.InvalidateFloors(sim.FloorDirty, sim.FloorTransportDirty);
                sim.FreeFlowRoutes.InvalidateFloors(sim.FloorDirty, sim.FloorTransportDirty);
                sim.FreightRoutes.InvalidateFloors(sim.FloorDirty, sim.FloorTransportDirty);
                FlagBatches(sim);
            }

            for (int i = 0; i < dirty.Count; i++)
            {
                sim.FloorDirty[dirty[i] - grid.MinFloor] = false;
                sim.FloorTransportDirty[dirty[i] - grid.MinFloor] = false;
            }
            dirty.Clear();
            sim.TransportsDirty = false;
        }

        /// <summary>
        /// A room is entered from the floor in front of it. Its access cell is the cell of its
        /// first door, or its first cell if the blueprint names no door. A room always stands on
        /// plate, so it always has access; whether that floor connects to an entrance is reachability.
        /// </summary>
        private static void FindAccess(TowerSim sim, RoomState room)
        {
            room.HasAccess = true;
            room.AccessColumn = room.Column;
            room.AccessRow = room.Row;
            List<DoorDef> doors = room.Def.Doors;
            if (doors.Count == 0) return;
            int dc, dr, sc, sr;
            Footprint.Door(room.Def, room.Rotation, doors[0], out dc, out dr, out sc, out sr, room.Mirrored);
            room.AccessColumn = room.Column + dc;
            room.AccessRow = room.Row + dr;
        }


        /// <summary>
        /// A room is reachable when the run of floor it stands on connects, through transports,
        /// to an entrance. Region count is small, so this runs over the whole tower, once per build command.
        /// </summary>
        private static void UpdateReachability(TowerSim sim)
        {
            TowerGrid grid = sim.Grid;
            HashSet<int> connected = sim.Graph.ConnectedRegions;
            connected.Clear();
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                RoomState e = sim.Entrances[i];
                connected.Add(grid.Region[grid.Index(e.Column, e.Row, e.Floor)]);
            }
            List<TransportState> transports = sim.State.Transports;
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < transports.Count; i++)
                {
                    TransportState t = transports[i];
                    if (t.Closing || t.Def.ServiceOnly) continue; // a service elevator does not make a floor reachable for people
                    bool any = false, all = true;
                    for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                    {
                        if (!Transport.TransportGraph.OpensAt(sim, t, f)) continue;
                        if (connected.Contains(grid.Region[grid.Index(t.Column, t.Row, f)])) any = true;
                        else all = false;
                    }
                    if (!any || all) continue;
                    for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                        if (Transport.TransportGraph.OpensAt(sim, t, f)) connected.Add(grid.Region[grid.Index(t.Column, t.Row, f)]);
                    changed = true;
                }
            }
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                bool reachable = room.Def.Category == RoomCategory.Entrance ||
                                 (room.HasAccess && connected.Contains(grid.Region[grid.Index(room.AccessColumn, room.AccessRow, room.Floor)]));
                if (reachable == room.Reachable) continue;
                room.Reachable = reachable;
                sim.Events.Raise(new RoomReachabilityChanged { RoomId = room.Id, Reachable = reachable });
            }
        }

        /// <summary>Batches whose remaining legs touch a changed floor re-plan from where they are.</summary>
        private static void FlagBatches(TowerSim sim)
        {
            int min = sim.Grid.MinFloor;
            List<BatchState> batches = sim.State.Batches;
            for (int i = 0; i < batches.Count; i++)
            {
                BatchState b = batches[i];
                if (b.NeedsReplan) continue;
                if (b.Phase == BatchPhase.Stranded) continue;
                for (int l = b.LegIndex; l < b.Legs.Count; l++)
                {
                    RouteLeg leg = b.Legs[l];
                    if (sim.FloorDirty[leg.FromFloor - min] || sim.FloorDirty[leg.ToFloor - min]) { b.NeedsReplan = true; break; }
                }
            }
        }
    }
}
