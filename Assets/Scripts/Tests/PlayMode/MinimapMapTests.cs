using Game.Presentation.UI;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    /// <summary>The minimap's plot-to-pixel mapping: the plot keeps its shape, and a click maps back to the world point under it.</summary>
    public sealed class MinimapMapTests
    {
        [Test]
        public void PlotIsFittedCentredAndKeepsItsShape()
        {
            // An 84 by 60 plot in a 168 by 150 box is limited by width, and centred up and down.
            MinimapMap map = MinimapMap.Fit(0f, -15f, 84f, 60f, 168f, 150f);
            Assert.AreEqual(2f, map.Scale, 1e-4f);
            Assert.AreEqual(0f, map.OffsetX, 1e-4f);
            Assert.AreEqual(15f, map.OffsetY, 1e-4f);
            // The top of the plot is the top of the map, the bottom the bottom.
            Assert.AreEqual(15f, map.WorldToMap(42f, 45f).y, 1e-4f);
            Assert.AreEqual(135f, map.WorldToMap(42f, -15f).y, 1e-4f);
        }

        [Test]
        public void MapToWorldInvertsWorldToMapAndClampsToThePlot()
        {
            MinimapMap map = MinimapMap.Fit(0f, -15f, 96f, 45f, 168f, 150f);
            Vector2 world = new Vector2(30f, 12f);
            Vector2 back = map.MapToWorld(map.WorldToMap(world.x, world.y));
            Assert.AreEqual(world.x, back.x, 1e-3f);
            Assert.AreEqual(world.y, back.y, 1e-3f);
            Vector2 far = map.MapToWorld(new Vector2(-500f, 900f));
            Assert.AreEqual(0f, far.x, 1e-4f);
            Assert.AreEqual(-15f, far.y, 1e-4f);
        }
    }
}
