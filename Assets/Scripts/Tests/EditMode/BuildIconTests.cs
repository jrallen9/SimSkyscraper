using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The pictures on the build toolbar (owner's note of 25 December 2026: icons drawn as art, not letters). Every room and
    /// transport that ships has a picture of its own, a blueprint without one falls back to its group's, and every icon's
    /// text reads as shapes that stay on the button.
    /// </summary>
    public sealed class BuildIconTests
    {
        /// <summary>The rooms and transports shipped when the icons were drawn. A blueprint added later may use its group's icon.</summary>
        private static readonly string[] Drawn =
        {
            "room.lobby", "room.sky_lobby", "room.parking_garage", "room.transit_station",
            "room.apartment_small", "room.crew_quarters", "room.technician_studio", "room.professional_suite", "room.research_residence",
            "room.office_small", "room.office_construction", "room.office_civil_engineering", "room.office_software", "room.office_repair",
            "room.office_marketing", "room.lab", "room.office_medical_devices", "room.office_automotive",
            "room.food_counter", "room.shop_provisions", "room.lounge", "room.shop_pharmacy",
            "room.garden", "room.security_post", "room.clinic", "room.maintenance_bay", "room.hydroponics", "room.kitchen",
            "room.sanitation", "room.storage", "room.loading_dock", "room.docking_port", "room.power_plant", "room.water_plant",
            "transport.stairs", "transport.escalator", "transport.elevator_standard", "transport.elevator_express",
            "transport.elevator_service", "transport.elevator_freight",
        };

        [Test]
        public void EveryShippedRoomAndTransportHasAPictureOfItsOwn()
        {
            BlueprintDatabase b = TestBlueprints.Build();
            var shipped = new HashSet<string>();
            foreach (RoomDef r in b.Rooms) shipped.Add(r.Id);
            foreach (TransportDef t in b.Transports) shipped.Add(t.Id);
            foreach (string id in Drawn)
            {
                Assert.IsTrue(shipped.Contains(id), id + " is no longer a blueprint");
                Assert.IsTrue(BuildIcons.HasOwnIcon(id), id);
            }
            foreach (string id in new[] { BuildIcons.Select, BuildIcons.Demolish, BuildIcons.Transport, BuildIcons.Floor, BuildIcons.Infrastructure,
                         BuildIcons.Homes, BuildIcons.Offices, BuildIcons.Shops, BuildIcons.Services, BuildIcons.Utilities })
                Assert.IsTrue(BuildIcons.HasOwnIcon(id), id);
        }

        [Test]
        public void EveryBlueprintShowsAPictureEvenWithoutOneOfItsOwn()
        {
            BlueprintDatabase b = TestBlueprints.Build();
            foreach (RoomDef r in b.Rooms)
            {
                string id = BuildIcons.IconIdFor(r);
                Assert.IsTrue(BuildIcons.HasOwnIcon(id), r.Id);
                if (!BuildIcons.HasOwnIcon(r.Id)) Assert.AreEqual(BuildIcons.GroupIconId(BuildMenu.GroupOf(r)), id, r.Id);
                Assert.Greater(BuildIcons.Shapes(id).Count, 0, r.Id);
            }
            foreach (TransportDef t in b.Transports)
            {
                string id = BuildIcons.IconIdFor(t);
                Assert.IsTrue(BuildIcons.HasOwnIcon(id), t.Id);
                if (!BuildIcons.HasOwnIcon(t.Id)) Assert.AreEqual(BuildIcons.Transport, id, t.Id);
            }
            // An id nobody drew still gives shapes to draw, never a blank button.
            Assert.IsFalse(BuildIcons.HasOwnIcon("room.nobody_drew_this"));
            Assert.Greater(BuildIcons.Shapes("room.nobody_drew_this").Count, 0);
            Assert.Greater(BuildIcons.Shapes(null).Count, 0);
        }

        [Test]
        public void EveryIconReadsAsShapesThatStayOnTheButton()
        {
            var seen = new Dictionary<string, string>();
            int icons = 0;
            foreach (string id in BuildIcons.Ids)
            {
                icons++;
                IReadOnlyList<IconShape> shapes = BuildIcons.Shapes(id);
                Assert.GreaterOrEqual(shapes.Count, 1, id);
                var signature = new System.Text.StringBuilder();
                foreach (IconShape shape in shapes)
                {
                    Assert.IsTrue(BuildIcons.IsColourKey(shape.ColourKey), id);
                    float reach = shape.Kind == IconShapeKind.Line ? shape.Width * 0.5f : shape.Outlined ? BuildIcons.OutlineWidth * 0.5f : 0f;
                    if (shape.Kind == IconShapeKind.Circle)
                    {
                        reach += shape.Points[2];
                        AssertOnButton(id, shape.Points[0], shape.Points[1], reach);
                    }
                    else
                        for (int i = 0; i < shape.Points.Length; i += 2) AssertOnButton(id, shape.Points[i], shape.Points[i + 1], reach);
                    signature.Append((int)shape.Kind).Append(shape.ColourKey);
                    foreach (float v in shape.Points) signature.Append(v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
                }
                string other;
                Assert.IsFalse(seen.TryGetValue(signature.ToString(), out other), id + " is drawn the same as " + other);
                seen[signature.ToString()] = id;
            }
            Assert.GreaterOrEqual(icons, Drawn.Length + 10);
        }

        private static void AssertOnButton(string id, float x, float y, float reach)
        {
            Assert.GreaterOrEqual(x - reach, -0.01f, id);
            Assert.GreaterOrEqual(y - reach, -0.01f, id);
            Assert.LessOrEqual(x + reach, BuildIcons.GridSize + 0.01f, id);
            Assert.LessOrEqual(y + reach, BuildIcons.GridSize + 0.01f, id);
        }

        [Test]
        public void IconTextIsParsedIntoShapesAndBadTextIsRefused()
        {
            IconShape[] shapes = BuildIcons.Parse("R A 2,4 10,6; c W 16,16 3; L K 1.5 1,2 3,4 5,6; p g 0,0 4,0 4,4");
            Assert.AreEqual(4, shapes.Length);
            Assert.AreEqual(IconShapeKind.Polygon, shapes[0].Kind);
            Assert.IsTrue(shapes[0].Outlined);
            CollectionAssert.AreEqual(new[] { 2f, 4f, 12f, 4f, 12f, 10f, 2f, 10f }, shapes[0].Points);
            Assert.AreEqual(IconShapeKind.Circle, shapes[1].Kind);
            Assert.IsFalse(shapes[1].Outlined);
            Assert.AreEqual(IconShapeKind.Line, shapes[2].Kind);
            Assert.AreEqual(1.5f, shapes[2].Width);
            Assert.AreEqual(6, shapes[2].Points.Length);
            Assert.IsFalse(shapes[3].Outlined);

            foreach (string bad in new[] { "", "Q A 1,2 3,4 5,6", "P ? 1,2 3,4 5,6", "P A 1,2 3,4", "R A 1,2,3", "C A 1,2", "L A 2 1,1", "P A 1,2 x,4 5,6" })
                Assert.Throws<FormatException>(() => BuildIcons.Parse(bad), bad);

            // The accent follows the toolbar group's tint, and its shade is darker.
            var accent = new IconColour(200, 100, 50);
            Assert.AreEqual(200, BuildIcons.ColourOf('A', accent).R);
            Assert.Less(BuildIcons.ColourOf('a', accent).R, 200);
        }
    }
}
