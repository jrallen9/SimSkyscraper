using Game.Presentation.Views;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Floor numbers beside a shaft that reaches below ground. Their outline was once held at ground
    /// level, which stretched a dark shape from the ground down to every label under it.
    /// </summary>
    public sealed class ShaftLabelTests
    {
        [Test]
        public void LabelBelowGroundStaysTheSizeOfALabel()
        {
            const float height = 0.5f;
            var painter = new CelRooms.ShaftLabelPainter();
            var below = new Mesh();
            var above = new Mesh();
            try
            {
                float y = WorldSpace.FloorY(-3) + 0.72f;
                painter.Begin();
                painter.AddFloorNumber(-3, 2f, y, height);
                painter.End(below);

                painter.Begin();
                painter.AddFloorNumber(-3, 2f, WorldSpace.FloorY(3) + 0.72f, height);
                painter.End(above);

                Assert.Less(below.bounds.max.y, y + height * 2f, "the label reaches up towards the ground");
                Assert.AreEqual(above.bounds.size.x, below.bounds.size.x, 0.001f, "the label is wider below ground");
                Assert.AreEqual(above.bounds.size.y, below.bounds.size.y, 0.001f, "the label is taller below ground");
            }
            finally
            {
                Object.DestroyImmediate(below);
                Object.DestroyImmediate(above);
            }
        }

        [Test]
        public void CarMarkerBelowGroundStaysTheSizeOfAMarker()
        {
            const float size = 0.7f;
            var painter = new CelRooms.ShaftLabelPainter();
            var mesh = new Mesh();
            try
            {
                float y = WorldSpace.FloorY(-2) + 0.18f;
                painter.Begin();
                painter.AddCarMarker(0, 1f, y, size, 2f, 4f);
                painter.End(mesh);
                Assert.Less(mesh.bounds.max.y, y + size * 1.5f, "the marker reaches up towards the ground");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
