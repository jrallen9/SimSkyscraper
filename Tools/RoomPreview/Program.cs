using System;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Presentation.Views;
using UnityEngine;

/// <summary>
/// Writes the triangles of room pictures as JSON for RenderRoomSheet.py. Each line of the list file is
/// id:width:interior:state:lit:mirrored:people, for example room.gym:5:0:Occupied:1:0:6.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: RoomPreview <list file> <out.json>"); return 1; }
        var sb = new StringBuilder("[");
        var painter = new CelRooms.ActivityPainter();
        bool first = true;
        foreach (string line in File.ReadAllLines(args[0]))
        {
            if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
            string[] f = line.Trim().Split(':');
            int width = int.Parse(f[1]), interior = int.Parse(f[2]), people = int.Parse(f[6]);
            var state = (CelState)Enum.Parse(typeof(CelState), f[3]);
            bool lit = f[4] == "1", mirrored = f[5] == "1";
            if (!CelRooms.Draws(f[0])) { Console.Error.WriteLine(f[0] + " has no drawn look."); return 1; }
            Mesh room = CelRooms.MeshFor(f[0], interior, state, lit, width, WorldSpace.FloorHeight - WorldSpace.SlabThickness - 0.06f, mirrored);
            var figures = new Mesh();
            painter.Begin();
            if (people > 0) painter.AddRoom(f[0], 7, 0, 0, width, mirrored, people, lit, 3.3f);
            painter.End(figures);
            if (!first) sb.Append(",");
            first = false;
            sb.Append("{\"id\":\"" + f[0] + "\",\"width\":" + width + ",\"tris\":");
            Dump(sb, room);
            sb.Append(",\"people\":");
            Dump(sb, figures);
            sb.Append("}");
        }
        sb.Append("]");
        File.WriteAllText(args[1], sb.ToString());
        return 0;
    }

    private static void Dump(StringBuilder sb, Mesh mesh)
    {
        sb.Append("[");
        for (int i = 0; i + 2 < mesh.T.Count; i += 3)
        {
            if (i > 0) sb.Append(",");
            Color32 c = mesh.C[mesh.T[i]];
            sb.Append("[" + c.r + "," + c.g + "," + c.b);
            for (int k = 0; k < 3; k++)
            {
                Vector3 v = mesh.V[mesh.T[i + k]];
                sb.Append("," + v.x.ToString("0.####", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.####", CultureInfo.InvariantCulture));
            }
            sb.Append("]");
        }
        sb.Append("]");
    }
}
