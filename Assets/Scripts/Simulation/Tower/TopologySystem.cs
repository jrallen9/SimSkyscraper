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
                if (live) sim.Events.Raise(new TopologyChanged { Floor = dirty[i] });
            }
            sim.Graph.RebuildNodes();

            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
                if (sim.FloorDirty[rooms[i].Floor - grid.MinFloor]) FindAccess(sim, rooms[i]);

            if (live)
            {
                UpdateReachability(sim);
                sim.Routes.InvalidateFloors(sim.FloorDirty, sim.FloorTransportDirty);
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

        /// <summary>A room's access cell is the first walkable cell one of its doors opens onto. A walkable room is its own access.</summary>
        private static void FindAccess(TowerSim sim, RoomState room)
        {
            if (room.Def.Walkable)
            {
                room.HasAccess = true;
                room.AccessColumn = room.Column;
                room.AccessRow = room.Row;
                return;
            }
            room.HasAccess = false;
            List<DoorDef> doors = room.Def.Doors;
            for (int i = 0; i < doors.Count; i++)
            {
                int dc, dr, sc, sr;
                Footprint.Door(room.Def, room.Rotation, doors[i], out dc, out dr, out sc, out sr);
                int c = room.Column + dc + sc, r = room.Row + dr + sr;
                if (!sim.Grid.IsWalkableAt(c, r, room.Floor)) continue;
                room.HasAccess = true;
                room.AccessColumn = c;
                room.AccessRow = r;
                return;
            }
        }


        /// <summary>
        /// A room is reachable when a door touches a region that connects, through transports,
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
                    if (t.Closing) continue;
                    bool any = false, all = true;
                    for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                    {
                        if (connected.Contains(grid.Region[grid.Index(t.Column, t.Row, f)])) any = true;
                        else all = false;
                    }
                    if (!any || all) continue;
                    for (int f = t.BottomFloor; f <= t.TopFloor; f++) connected.Add(grid.Region[grid.Index(t.Column, t.Row, f)]);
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
