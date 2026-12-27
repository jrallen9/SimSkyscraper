using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>The roof crown's shapes (Formulas.md 79): what is drawn for each crown rank, and where on the tower it stands.</summary>
    public sealed class CrownArtTests
    {
        [Test]
        public void EachRankDrawsMoreAndReachesHigherAndStaysOverItsRoof()
        {
            var shapes = new List<CrownShape>();
            CrownArt.Shapes(0, 22f, shapes);
            Assert.AreEqual(0, shapes.Count, "Below the third rank of standing the roof is bare.");
            foreach (float width in new[] { 2f, 5f, 8f, 22f, 60f })
            {
                int last = 0; float lastTop = 0f;
                for (int rank = 1; rank <= 3; rank++)
                {
                    CrownArt.Shapes(rank, width, shapes);
                    Assert.Greater(shapes.Count, last, "rank " + rank + " on " + width);
                    last = shapes.Count;
                    float top = 0f; bool lit = false;
                    foreach (CrownShape shape in shapes)
                    {
                        Assert.That(shape.Points.Length == 6 || shape.Points.Length == 8, "Triangles and four-sided shapes only: the view draws nothing else.");
                        lit |= shape.Lit;
                        for (int i = 0; i < shape.Points.Length; i += 2)
                        {
                            Assert.GreaterOrEqual(shape.Points[i + 1], 0f, "Nothing hangs below the roof.");
                            // The sunburst and the caps may stand a little proud of a narrow roof, never by more than the roof's own width.
                            Assert.That(shape.Points[i], Is.InRange(-width, 2f * width));
                            if (shape.Points[i + 1] > top) top = shape.Points[i + 1];
                        }
                    }
                    Assert.Greater(top, lastTop, "A higher rank stands taller.");
                    Assert.LessOrEqual(top, CrownArt.Height(rank, width) + 0.001f);
                    Assert.AreEqual(rank >= 2, lit, "Only the lit crown and the great crown carry lamps.");
                    lastTop = top;
                }
            }
            CrownArt.Shapes(9, 22f, shapes);
            Assert.AreEqual(last3(shapes), shapes.Count, "A rank past the third draws the great crown.");
        }

        private static int last3(List<CrownShape> shapes)
        {
            var great = new List<CrownShape>();
            CrownArt.Shapes(3, 22f, great);
            return great.Count;
        }

        [Test]
        public void TheCrownStandsOnTheWidestRunOfTheHighestFloor()
        {
            TowerSim sim = TestTower.NewSim();
            int floor, from, to;
            Assert.IsFalse(CrownArt.Find(sim.Grid, out floor, out from, out to), "An empty plot has no roof.");
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 20, 1));
            Assert.IsFalse(CrownArt.Find(sim.Grid, out floor, out from, out to), "The crown wants a floor above the ground.");
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, 20, 1));
            TestTower.Do(sim, Command.PlaceFloor(2, 0, 2, 4, 1));
            TestTower.Do(sim, Command.PlaceFloor(9, 0, 2, 7, 1));
            Assert.IsTrue(CrownArt.Find(sim.Grid, out floor, out from, out to));
            Assert.AreEqual(2, floor);
            Assert.AreEqual(9, from);
            Assert.AreEqual(16, to);
        }
    }
}
