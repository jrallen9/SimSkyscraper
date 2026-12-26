using System.Collections.Generic;
using System.Text;
using Game.Presentation.Controllers;
using Game.Simulation.Blueprints;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The build palette: a narrow column of category icons. One click opens a category's flyout of icons, a second click
    /// picks the thing to build, and an info panel then shows what it is, what it costs, and the keys that go with it.
    /// Every button carries a drawn picture from <see cref="BuildIcons"/>, in the cel look of the room art.
    /// It replaces a long list of text buttons that ran off the bottom of small screens (1280 x 800).
    /// </summary>
    public sealed partial class Hud
    {
        private const float IconSize = 44f;
        private const int FlyoutColumns = 3;

        private sealed class PaletteItem
        {
            public string Name, Description;
            /// <summary>The picture on the button, and whether it was drawn for this item or stands in for its whole group.</summary>
            public string IconId;
            public bool OwnIcon = true;
            public ToolKind Kind;
            public string BlueprintId;
            public RoomDef Room;
            public TransportDef Transport;
            public Button Button;
        }

        private sealed class PaletteCategory
        {
            public string Name, IconId, Description;
            public Key HotKey;
            public string HotKeyText;
            public Color Tint;
            public ToolKind DirectTool = ToolKind.Select;
            public bool Direct;
            public readonly List<PaletteItem> Items = new List<PaletteItem>();
            public Button Button;
        }

        private readonly List<PaletteCategory> _categories = new List<PaletteCategory>();
        private PaletteCategory _openCategory;
        private PaletteItem _pickedItem;
        /// <summary>A locked item the player clicked: its details show in the info panel, but it is not the tool in hand.</summary>
        private PaletteItem _lockedItem;
        /// <summary>How many unlocks the tower held when the flyout was last drawn, so research bought since redraws it.</summary>
        private int _paletteUnlockCount = -1;
        private VisualElement _flyout, _infoPanel;
        private Label _infoTitle, _infoBody;
        private ScrollView _infoScroll;

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            { "room.lobby", "The entrance. People arrive and leave here, and every elevator that reaches the street opens in a lobby. Drag sideways to widen it." },
            { "room.sky_lobby", "A second lobby high up. It opens the next block of floors above it and is where express elevators change over." },
            { "room.apartment_small", "A home for anyone. Residents pay rent, travel to work and out to eat, and leave if the building lets them down. Its residents are a mix of every kind of worker, set by its tenant tier." },
            { "room.crew_quarters", "A small, cheap home built for tradespeople. Most of its working residents are tradespeople, more so with low rent, a quick way out to the lobby, garage or station, and construction work within reach. They will live further from their work than anyone else." },
            { "room.technician_studio", "A compact home built for technicians. Most of its working residents are technicians, more so close to the workshops and makers that need them, with fair rent and shops nearby." },
            { "room.professional_suite", "A roomy home built for professionals. Most of its working residents are professionals, more so near their offices, with fast elevators to the way out, and shops and a lounge nearby." },
            { "room.research_residence", "The finest home, built for researchers. Many of its working residents are researchers, more so somewhere quiet and high, right beside the laboratories, with a clinic and a garden close by. They will not live far from their work." },
            { "room.office_small", "A small office. A company rents it, brings workers every work day, and pays rent while it stays." },
            { "room.office_construction", "A construction firm. It buys engineering from a civil engineering office in the tower if one reaches it, and from outside at a higher price if not. Linked staff nearby lift its revenue. Its jobs need tradespeople, who mostly live in plain homes." },
            { "room.office_civil_engineering", "A civil engineering firm. Supplies construction, and buys software and systems the same way: cheaper from a software office in the tower, dearer from outside. Its jobs need professionals, who mostly live in higher-tier homes." },
            { "room.office_software", "A software and systems firm. Supplies civil engineering, marketing and laboratories within reach, up to what its staff can carry. Its income pays the levy on subscriptions. Its jobs need professionals, who mostly live in higher-tier homes." },
            { "room.office_repair", "Repair technicians. They mend broken rooms within reach for a fee, which is their income; cheaper than an outside crew, and they hire as the work comes in. A maintenance bay mends for nothing beyond its upkeep. Its jobs need technicians, who mostly live in mid-tier homes." },
            { "room.office_marketing", "A marketing firm. Supplies vehicle makers within reach and buys software. Its revenue swings hard with the outside economy. Its jobs need professionals, who mostly live in higher-tier homes." },
            { "room.lab", "A laboratory. Supplies medical device makers within reach and buys software. Steady through booms and slumps. Its jobs need researchers, who are scarce outside and live in the best homes." },
            { "room.office_medical_devices", "A medical device maker. Its staff make devices every hour. It needs parts, which come in from outside by freight: with none it makes nothing and lets staff go. Clinics and pharmacies in the tower take the devices, and the rest is exported through a dock or the lobby for a handling fee. Buys laboratory work, cheaper from a lab in the tower. It needs a freight route, or its shelf fills and it earns less. Its jobs need technicians, who mostly live in mid-tier homes." },
            { "room.office_automotive", "A vehicle maker. Its staff turn parts and fittings into vehicles. The parts come from a fabricator bay in the tower or from outside, the fittings from outside, and without either nothing is made. An air taxi deck in the tower takes vehicles for its fleet; the rest are exported through a dock or the lobby for a handling fee four times that of a device. It moves a lot of freight, so give it a dock and a service elevator. Buys marketing, cheaper from a firm in the tower. Its sales pay the levy on goods and swing hard with the outside economy. Its jobs need technicians, who mostly live in mid-tier homes." },
            { "room.food_counter", "A food counter. Workers and residents come to eat here, and it earns rent and sales from the lunch rush. It sells food, from a hydroponics bay or storage room in the tower or from outside." },
            { "room.shop_provisions", "A provisions shop. Residents stop here for food and everyday goods. Without one, that spending leaves the tower." },
            { "room.lounge", "A lounge. People come to relax and spend in the evening and on rest days. It is noisy for its neighbours." },
            { "room.power_plant", "A power plant. It adds power beyond what the site's mains give. Build one when the demand window shows power nearly all in use, or on a high floor the mains do not reach: it serves 15 floors above and below it. It is noisy and shakes its neighbours, so keep it away from homes." },
            { "room.water_plant", "A water plant. It adds water beyond what the site's mains give. Build one when the demand window shows water nearly all in use, or on a high floor the mains do not reach: it serves 15 floors above and below it. It smells, so keep it away from homes and shops." },
            { "room.fabricator", "A fabricator bay. It makes parts in the tower every hour. Medical device makers and vehicle makers take its parts before any from outside, at a lower price, and they pay the tower instead of an outside supplier. That also leaves the dock and lobby free for other freight. It costs upkeep whether the parts are wanted or not, and it is noisy, so build it near the makers and away from homes. Opened by the research that opens medical device makers." },
            { "room.hydroponics", "A hydroponics bay. It grows food in the tower every hour. Its food is cheaper than food from outside, so food counters, provisions shops and storage rooms take it first, and they pay the tower instead of an outside supplier. That also leaves the dock and lobby free for other freight. It costs upkeep whether the food sells or not, so build it once there are four or five food shops to buy it." },
            { "room.shop_pharmacy", "A pharmacy. Residents buy medical devices here for everyday health. Its shelf fills from a medical devices office in the tower, or from outside at a higher price." },
            { "room.kitchen", "A shared kitchen. It cooks the staff meals of every business within reach, up to 400 a day. Each business pays the tower for them, less than it pays a caterer outside, so it keeps more profit too. It uses food, which the tower pays for: a hydroponics bay's food comes first. Worth building once a few hundred people work within reach." },
            { "room.sanitation", "A sanitation room. Its carts fetch waste from shops and storage rooms and deal with it in the tower, so you pay no fee to have it taken away (the fee is 200 a unit of waste) and shops stay clean between deliveries. It smells, so keep it away from homes." },
            { "room.storage", "A storage room. It fills with food from the docks and hydroponics bays in quiet hours, and nearby food counters and provisions shops restock from it instead of waiting for carts from the ground floor. It starts empty." },
            { "room.school", "A trade school. Residents who live close by, on its floor or a short walk away, gain trades and technical skills, up to 60 working residents, and their homes pay more rent. Put it among crew quarters and technician's studios. Its upkeep is high whoever attends." },
            { "room.university", "A university. Residents who live close by gain professional and research skills, up to 80 working residents, their homes pay more rent, and laboratories beside it earn more research. Put it among suites, research residences and laboratories. Its upkeep is very high whoever attends." },
            { "room.docking_port", "A docking port. A shuttle dock from floor 10 up: a second way into the tower at the top, so the upper floors stop depending on the long ride from the lobby. People land a shuttle at a time and pay a landing fee. Goods can come and go here, and exports through it earn double. Its upkeep is very high whether or not anyone uses it." },
            { "room.elevated_rail_station", "An elevated rail station. A maglev stop on floors 5 to 30: a second lobby part way up, so the middle of the tower fills and empties without the ride from the ground. Many outside workers and outside jobs in reach, and a fare on everyone who rides in. People arrive a train at a time. It is noisy and its upkeep is high whether or not anyone uses it." },
            { "room.air_taxi_deck", "An air taxi deck. A landing bay for flying cars from floor 20 up. It carries few people at a high fare, and about half of them are professionals and a third researchers, so put it beside the offices and laboratories that are short of them. Its taxis wear out, so it uses up vehicles, from a vehicle maker in the tower or dearer from outside, and with none left it flies half as often. Its upkeep is fixed whether or not anyone lands." },
            { "room.skybridge", "A skybridge. An enclosed walkway to a neighbouring tower, on floors 15 to 60. People walk across at any moment and pay no fare. It brings that tower's shoppers to the shops near it, counting as three doors for outside visitors, and some of its workers, and your residents can take jobs across it. It is busy, so homes beside it mind the crowd. Its upkeep is fixed whether or not anyone crosses." },
            { "room.transit_station", "A transit station. A rail stop on the ground floor, or a subway stop on any basement level: far more outside workers and outside jobs in reach than a lobby, and a fare on everyone who rides in. People arrive a train at a time, so plan elevators for the surge. Its upkeep is high whether or not anyone uses it." },
            { "room.parking_garage", "A parking garage. A second door into the tower for people who drive: more outside workers can reach your offices and more outside visitors come to the shops. It costs a fixed upkeep and makes a little noise. With the parking fee on, everyone who comes in pays at the gate, but fewer come." },
            { "room.loading_dock", "A loading dock. Goods for the shops come in here and porters cart them through the tower. It sends many more carts an hour than the lobby can. Ground floor only." },
            { "room.garden", "A garden. Tenants nearby are happier, and people visit on rest days." },
            { "room.security_post", "Security. Covers rooms within walking reach, up to a daily limit of calls." },
            { "room.clinic", "A clinic. Treats tenants within reach, up to a daily limit of patients. It uses medical devices, paid for by the tower: cheaper from a maker in the tower than from outside. Short of them it treats fewer people." },
            { "room.maintenance_bay", "Maintenance. Repairs wear on rooms within reach, up to a daily limit of jobs." },
            { "transport.stairs", "One flight of stairs. Slow, free of queues and good for a floor or two. Stack flights to make a stairwell." },
            { "transport.escalator", "An escalator. Faster than stairs for one or two floors and carries a steady stream." },
            { "transport.elevator_standard", "An elevator. Cars carry people between any floors it spans. Add cars and set its schedule to cut waits." },
            { "transport.elevator_freight", "A freight elevator. Goods only, two cells wide, with cars three times the size of a service elevator's. Slow and costly to run: for a tower with many shops above the ground." },
            { "transport.elevator_service", "A service elevator. Only porters carrying goods ride it, so deliveries stop crowding the passenger cars. It opens on every floor, the ground included." },
            { "transport.elevator_express", "An express elevator. Stops only at certain floors, such as sky lobbies. Fast over long climbs." },
        };

        private void BuildPalette(VisualElement middle)
        {
            _categories.Clear();
            _openCategory = null;
            _pickedItem = null;
            _lockedItem = null;
            BlueprintDatabase blueprints = Runner.Sim.Blueprints;

            var select = new PaletteCategory { Name = "Select / inspect", IconId = BuildIcons.Select, HotKey = Key.Q, HotKeyText = "Q", Direct = true, DirectTool = ToolKind.Select, Description = "Click rooms and elevators to see how they are doing." };
            var structure = new PaletteCategory { Name = "Infrastructure", IconId = BuildIcons.Infrastructure, HotKey = Key.F, HotKeyText = "F", Description = "Floor, lobbies and the ways in: the space everything else stands on." };
            var transport = new PaletteCategory { Name = "Transport", IconId = BuildIcons.Transport, HotKey = Key.T, HotKeyText = "T", Description = "Stairs, escalators and elevators that move people between floors." };
            var homes = new PaletteCategory { Name = "Homes", IconId = BuildIcons.Homes, HotKey = Key.H, HotKeyText = "H", Description = "Places to live." };
            var work = new PaletteCategory { Name = "Offices", IconId = BuildIcons.Offices, HotKey = Key.J, HotKeyText = "J", Description = "Places to work." };
            var shops = new PaletteCategory { Name = "Shops", IconId = BuildIcons.Shops, HotKey = Key.C, HotKeyText = "C", Description = "Places to eat and spend." };
            var services = new PaletteCategory { Name = "Services", IconId = BuildIcons.Services, HotKey = Key.V, HotKeyText = "V", Description = "Rooms that serve the tower: security, medical, maintenance, goods handling and amenities." };
            var utilities = new PaletteCategory { Name = "Utilities", IconId = BuildIcons.Utilities, HotKey = Key.U, HotKeyText = "U", Description = "Power and water plants." };
            var demolish = new PaletteCategory { Name = "Demolish", IconId = BuildIcons.Demolish, HotKey = Key.X, HotKeyText = "X", Direct = true, DirectTool = ToolKind.Demolish, Description = "Remove rooms, transport and bare floor." };
            select.Tint = new Color(0.55f, 0.75f, 1f); structure.Tint = new Color(0.8f, 0.8f, 0.85f); transport.Tint = new Color(0.95f, 0.8f, 0.4f);
            homes.Tint = new Color(0.6f, 0.9f, 0.6f); work.Tint = new Color(0.6f, 0.8f, 1f); shops.Tint = new Color(1f, 0.7f, 0.5f);
            services.Tint = new Color(1f, 0.6f, 0.65f); utilities.Tint = new Color(1f, 0.9f, 0.35f); demolish.Tint = new Color(1f, 0.5f, 0.5f);

            structure.Items.Add(new PaletteItem { Name = "Floor", IconId = BuildIcons.Floor, Kind = ToolKind.Floor, Description = "Bare floor, laid by dragging sideways. Rooms and elevators need floor under them." });
            for (int i = 0; i < blueprints.Rooms.Count; i++)
            {
                RoomDef def = blueprints.Rooms[i];
                PaletteCategory home;
                switch (BuildMenu.GroupOf(def))
                {
                    case BuildGroup.Infrastructure: home = structure; break;
                    case BuildGroup.Homes: home = homes; break;
                    case BuildGroup.Offices: home = work; break;
                    case BuildGroup.Shops: home = shops; break;
                    case BuildGroup.Utilities: home = utilities; break;
                    default: home = services; break;
                }
                string name = PlacementTool.DisplayName(def.Id);
                home.Items.Add(new PaletteItem { Name = name, IconId = BuildIcons.IconIdFor(def), OwnIcon = BuildIcons.HasOwnIcon(def.Id), Kind = ToolKind.Room, BlueprintId = def.Id, Room = def });
            }
            for (int i = 0; i < blueprints.Transports.Count; i++)
            {
                TransportDef def = blueprints.Transports[i];
                string name = PlacementTool.DisplayName(def.Id);
                transport.Items.Add(new PaletteItem { Name = name, IconId = BuildIcons.IconIdFor(def), OwnIcon = BuildIcons.HasOwnIcon(def.Id), Kind = ToolKind.Transport, BlueprintId = def.Id, Transport = def });
            }
            _categories.Add(select);
            foreach (PaletteCategory c in new[] { structure, transport, homes, work, shops, services, utilities }) if (c.Items.Count > 0) _categories.Add(c);
            _categories.Add(demolish);

            var column = new VisualElement();
            column.pickingMode = PickingMode.Ignore;
            column.style.alignSelf = Align.FlexStart;
            column.style.maxHeight = new Length(100f, LengthUnit.Percent);
            middle.Add(column);

            var row = new VisualElement();
            row.pickingMode = PickingMode.Ignore;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            column.Add(row);

            var rail = new VisualElement();
            rail.style.backgroundColor = Panel;
            rail.style.paddingLeft = rail.style.paddingRight = rail.style.paddingTop = rail.style.paddingBottom = 4;
            row.Add(rail);
            for (int i = 0; i < _categories.Count; i++)
            {
                PaletteCategory category = _categories[i];
                category.Button = IconButton(rail, "", category.Tint, () => OnCategoryClicked(category));
                AttachIcon(category.Button, category.IconId, category.Tint, false);
                category.Button.tooltip = category.Name + " (" + category.HotKeyText + ")\n" + category.Description;
            }

            _flyout = new VisualElement();
            _flyout.style.backgroundColor = Panel;
            _flyout.style.paddingLeft = _flyout.style.paddingRight = _flyout.style.paddingTop = _flyout.style.paddingBottom = 4;
            _flyout.style.marginLeft = 3;
            _flyout.style.flexDirection = FlexDirection.Row;
            _flyout.style.flexWrap = Wrap.Wrap;
            _flyout.style.width = FlyoutColumns * (IconSize + 6f) + 8f;
            _flyout.style.display = DisplayStyle.None;
            row.Add(_flyout);

            _infoPanel = new VisualElement();
            _infoPanel.style.backgroundColor = Panel;
            _infoPanel.style.marginTop = 3;
            _infoPanel.style.paddingLeft = _infoPanel.style.paddingRight = 8;
            _infoPanel.style.paddingTop = _infoPanel.style.paddingBottom = 6;
            _infoPanel.style.width = 240;
            _infoPanel.style.flexShrink = 1;
            _infoPanel.style.display = DisplayStyle.None;
            column.Add(_infoPanel);
            _infoTitle = Text(_infoPanel, "");
            _infoTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _infoScroll = new ScrollView(ScrollViewMode.Vertical);
            _infoScroll.style.maxHeight = 250;
            _infoPanel.Add(_infoScroll);
            _infoBody = new Label();
            _infoBody.style.whiteSpace = WhiteSpace.Normal;
            _infoBody.style.fontSize = 11;
            _infoBody.style.color = Color.white;
            _infoScroll.Add(_infoBody);
            _toolHint = new Label();
            _toolHint.style.whiteSpace = WhiteSpace.Normal;
            _toolHint.style.fontSize = 11;
            _toolHint.style.color = new Color(0.8f, 0.82f, 0.88f, 1f);
            _toolHint.style.marginTop = 6;
            _infoScroll.Add(_toolHint);
        }

        private Button IconButton(VisualElement parent, string glyph, Color tint, System.Action onClick)
        {
            var button = new Button(onClick) { text = glyph };
            button.style.width = IconSize;
            button.style.height = IconSize;
            button.style.marginLeft = button.style.marginRight = 3;
            button.style.marginTop = button.style.marginBottom = 3;
            button.style.paddingLeft = button.style.paddingRight = button.style.paddingTop = button.style.paddingBottom = 0;
            button.style.backgroundColor = Idle;
            button.style.color = tint;
            button.style.fontSize = glyph.Length > 1 ? 14 : 22;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(button);
            return button;
        }

        /// <summary>
        /// Draws a toolbar picture on a button. Icons are vector shapes, not font characters or image files: symbols such as
        /// the heavy X were not in the UI font and showed as blank buttons, and shapes stay sharp at any screen scale.
        /// A locked item keeps its picture, greyed out, with a laboratory flask in the corner to say research opens it.
        /// </summary>
        private static void AttachIcon(Button button, string iconId, Color tint, bool locked)
        {
            IReadOnlyList<IconShape> shapes = BuildIcons.Shapes(iconId);
            var accent = new IconColour((byte)(Mathf.Clamp01(tint.r) * 255f), (byte)(Mathf.Clamp01(tint.g) * 255f), (byte)(Mathf.Clamp01(tint.b) * 255f));
            button.generateVisualContent += ctx =>
            {
                Painter2D p = ctx.painter2D;
                float k = IconSize / BuildIcons.GridSize;
                Color ink = IconColor(BuildIcons.Ink, false);
                p.lineJoin = LineJoin.Round;
                p.lineCap = LineCap.Round;
                for (int i = 0; i < shapes.Count; i++)
                {
                    IconShape shape = shapes[i];
                    float[] v = shape.Points;
                    Color colour = IconColor(BuildIcons.ColourOf(shape.ColourKey, accent), locked && shape.ColourKey != 'K');
                    p.BeginPath();
                    if (shape.Kind == IconShapeKind.Circle)
                    {
                        p.Arc(new Vector2(v[0] * k, v[1] * k), v[2] * k, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.ClosePath();
                    }
                    else
                    {
                        p.MoveTo(new Vector2(v[0] * k, v[1] * k));
                        for (int n = 2; n < v.Length; n += 2) p.LineTo(new Vector2(v[n] * k, v[n + 1] * k));
                        if (shape.Kind == IconShapeKind.Polygon) p.ClosePath();
                    }
                    if (shape.Kind == IconShapeKind.Line)
                    {
                        p.strokeColor = colour;
                        p.lineWidth = shape.Width * k;
                        p.Stroke();
                        continue;
                    }
                    p.fillColor = colour;
                    p.Fill();
                    if (!shape.Outlined) continue;
                    p.strokeColor = ink;
                    p.lineWidth = BuildIcons.OutlineWidth * k;
                    p.Stroke();
                }
                if (locked) DrawFlaskBadge(p, k);
            };
        }

        /// <summary>An icon colour as Unity sees it. A locked item's colours are drained to a dim grey.</summary>
        private static Color IconColor(IconColour c, bool drained)
        {
            if (!drained) return new Color32(c.R, c.G, c.B, 255);
            float grey = (0.3f * c.R + 0.59f * c.G + 0.11f * c.B) * 0.55f + 38f;
            return new Color(grey / 255f, grey / 255f, Mathf.Min(1f, grey * 1.06f / 255f), 1f);
        }

        /// <summary>
        /// The mark of an item that research has not opened yet: a small laboratory flask on a dark disc in the lower right
        /// corner of its greyed picture.
        /// </summary>
        private static void DrawFlaskBadge(Painter2D p, float k)
        {
            var c = new Vector2(25.5f * k, 25.5f * k);
            p.fillColor = new Color(0.08f, 0.09f, 0.12f, 1f);
            p.BeginPath();
            p.Arc(c, 6.2f * k, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
            p.strokeColor = LockedTint;
            p.fillColor = LockedTint;
            p.lineWidth = 1f * k;
            // The outline: a narrow neck that widens to a flat base.
            p.BeginPath();
            p.MoveTo(c + new Vector2(-1.2f, -3.6f) * k);
            p.LineTo(c + new Vector2(-1.2f, -1f) * k);
            p.LineTo(c + new Vector2(-3.4f, 3f) * k);
            p.LineTo(c + new Vector2(3.4f, 3f) * k);
            p.LineTo(c + new Vector2(1.2f, -1f) * k);
            p.LineTo(c + new Vector2(1.2f, -3.6f) * k);
            p.Stroke();
            // The rim.
            p.BeginPath();
            p.MoveTo(c + new Vector2(-2.2f, -3.6f) * k);
            p.LineTo(c + new Vector2(2.2f, -3.6f) * k);
            p.Stroke();
            // The liquid in the bottom half.
            p.BeginPath();
            p.MoveTo(c + new Vector2(-2.4f, 1.2f) * k);
            p.LineTo(c + new Vector2(2.4f, 1.2f) * k);
            p.LineTo(c + new Vector2(3.4f, 3f) * k);
            p.LineTo(c + new Vector2(-3.4f, 3f) * k);
            p.ClosePath();
            p.Fill();
        }

        /// <summary>
        /// A room with no picture of its own shows its group's picture. Its initials go in the corner so that two such rooms
        /// in one group can still be told apart.
        /// </summary>
        private static void AttachInitials(Button button, string name)
        {
            var label = new Label(Initials(name));
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 1;
            label.style.top = 0;
            label.style.fontSize = 10;
            label.style.color = Color.white;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
            label.style.paddingLeft = label.style.paddingRight = 2;
            label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            button.Add(label);
        }

        private static readonly Color LockedTint = new Color(0.62f, 0.66f, 0.74f, 1f);

        private static string UnlockIdOf(PaletteItem item)
        {
            return item.Room != null ? item.Room.UnlockId : item.Transport != null ? item.Transport.UnlockId : "";
        }

        /// <summary>True while research has not opened this item. The simulation would refuse to build it (RejectReason.Locked).</summary>
        private bool IsLocked(PaletteItem item)
        {
            return Runner.Sim != null && !Runner.Sim.IsUnlocked(UnlockIdOf(item));
        }

        /// <summary>One line naming the research that opens a locked item, for its tooltip and the info panel.</summary>
        private string LockLine(PaletteItem item)
        {
            TechNodeDef node = BuildMenu.NodeGranting(Runner.Sim.Blueprints, UnlockIdOf(item));
            if (node == null) return "Locked: needs research. Open the Research window.";
            return "Locked: needs the research \"" + node.Title + "\" (" + node.ResearchCost.ToString("N0") + " points). Open the Research window.";
        }

        private static string Initials(string name)
        {
            var sb = new StringBuilder();
            foreach (string word in name.Split(' ')) if (word.Length > 0 && sb.Length < 2) sb.Append(char.ToUpperInvariant(word[0]));
            return sb.ToString();
        }

        private void OnCategoryClicked(PaletteCategory category)
        {
            if (category.Direct)
            {
                _openCategory = null;
                _pickedItem = null;
                _lockedItem = null;
                Tool.SetTool(category.DirectTool);
                RefreshPalette();
                return;
            }
            _openCategory = _openCategory == category ? null : category;
            _lockedItem = null;
            RebuildFlyout();
            RefreshPalette();
        }

        private void RebuildFlyout()
        {
            _flyout.Clear();
            _paletteUnlockCount = Runner.Sim != null ? Runner.Sim.State.Unlocked.Count : -1;
            if (_openCategory == null) { _flyout.style.display = DisplayStyle.None; return; }
            _flyout.style.display = DisplayStyle.Flex;
            for (int i = 0; i < _openCategory.Items.Count; i++)
            {
                PaletteItem item = _openCategory.Items[i];
                bool locked = IsLocked(item);
                item.Button = IconButton(_flyout, "", locked ? LockedTint : _openCategory.Tint, () => PickItem(item));
                AttachIcon(item.Button, item.IconId, locked ? LockedTint : _openCategory.Tint, locked);
                if (!item.OwnIcon) AttachInitials(item.Button, item.Name);
                string hot = i < 9 ? "  (Shift+" + (i + 1) + ")" : "";
                if (locked) item.Button.tooltip = item.Name + "\n" + LockLine(item) + "\n" + CostLine(item);
                else item.Button.tooltip = item.Name + hot + "\n" + CostLine(item);
            }
        }

        /// <summary>
        /// Picks the thing to build. A locked item is not picked: the tool in hand goes back to select, so no blueprint the
        /// simulation would refuse follows the pointer, and the info panel says what the item is and which research opens it.
        /// </summary>
        private void PickItem(PaletteItem item)
        {
            if (IsLocked(item))
            {
                _pickedItem = null;
                _lockedItem = item;
                if (Tool.Tool != ToolKind.Select) Tool.SetTool(ToolKind.Select);
                RefreshPalette();
                return;
            }
            _lockedItem = null;
            _pickedItem = item;
            Tool.SetTool(item.Kind, item.BlueprintId);
            RefreshPalette();
        }

        /// <summary>Highlights the open category, the picked item and the active tool, and fills the info panel.</summary>
        private void RefreshPalette()
        {
            if (_categories.Count == 0) return;
            for (int i = 0; i < _categories.Count; i++)
            {
                PaletteCategory c = _categories[i];
                bool on = c == _openCategory || (c.Direct && Tool.Tool == c.DirectTool) ||
                          (!c.Direct && _pickedItem != null && c.Items.Contains(_pickedItem) && Tool.Tool != ToolKind.Select && Tool.Tool != ToolKind.Demolish);
                c.Button.style.backgroundColor = on ? Active : Idle;
            }
            if (_openCategory != null)
                foreach (PaletteItem item in _openCategory.Items)
                    if (item.Button != null) item.Button.style.backgroundColor = item == _pickedItem && Tool.Tool != ToolKind.Select && Tool.Tool != ToolKind.Demolish ? Active : Idle;

            if (Tool.Tool == ToolKind.Select || Tool.Tool == ToolKind.Demolish) _pickedItem = null;
            // A locked item's details stay up only while nothing else has been taken in hand.
            if (Tool.Tool != ToolKind.Select || (_lockedItem != null && !IsLocked(_lockedItem))) _lockedItem = null;
            PaletteCategory direct = Tool.Tool == ToolKind.Select ? _categories[0] : Tool.Tool == ToolKind.Demolish ? _categories[_categories.Count - 1] : null;
            _infoPanel.style.display = DisplayStyle.Flex;
            if (_lockedItem != null)
            {
                _infoTitle.text = _lockedItem.Name + "  (locked)";
                _infoBody.text = ItemInfo(_lockedItem);
            }
            else if (_pickedItem != null)
            {
                _infoTitle.text = _pickedItem.Name;
                _infoBody.text = ItemInfo(_pickedItem);
            }
            else if (direct != null)
            {
                _infoTitle.text = direct.Name + "  (" + direct.HotKeyText + ")";
                _infoBody.text = direct.Description;
            }
            else
            {
                _infoTitle.text = _openCategory != null ? _openCategory.Name : "Build";
                _infoBody.text = _openCategory != null ? _openCategory.Description : "";
            }
        }

        /// <summary>Called when the simulation's state changes: research bought since the flyout was drawn takes the flasks off.</summary>
        private void RefreshPaletteLocks()
        {
            if (_flyout == null || Runner.Sim == null || Runner.Sim.State.Unlocked.Count == _paletteUnlockCount) return;
            RebuildFlyout();
            RefreshPalette();
        }

        private string CostLine(PaletteItem item)
        {
            if (item.Room != null) return "Build " + item.Room.BuildCost.ToString("N0") + "  Upkeep " + item.Room.BaseUpkeep.ToString("N0");
            if (item.Transport != null) return "Build from " + (item.Transport.BuildCostBase + item.Transport.BuildCostPerFloor).ToString("N0");
            return "Build " + Runner.Sim.Balance.FloorBuildCost.ToString("N0") + " a tile";
        }

        private string ItemInfo(PaletteItem item)
        {
            var sb = new StringBuilder();
            bool locked = IsLocked(item);
            if (locked) sb.Append(LockLine(item)).Append("\n\n");
            string description;
            if (item.BlueprintId != null && Descriptions.TryGetValue(item.BlueprintId, out description)) sb.Append(description);
            else if (item.Kind == ToolKind.Floor) sb.Append(item.Description);
            sb.Append("\n\n");
            if (item.Room != null)
            {
                RoomDef r = item.Room;
                sb.Append("Cost to build: ").Append(r.BuildCost.ToString("N0")).Append('\n');
                sb.Append("Operating cost: ").Append(r.BaseUpkeep.ToString("N0")).Append(r.UpkeepIsFixed ? " a day, always" : " a day, less while empty").Append('\n');
                if (r.BaseRent > 0) sb.Append("Rent when let: ").Append(r.BaseRent.ToString("N0")).Append('\n');
                sb.Append("Size: ").Append(r.Width).Append(" wide");
                if (r.MaxWidth > r.Width) sb.Append(", up to ").Append(r.MaxWidth);
                sb.Append('\n');
                if (r.OccupantCapacity > 0) sb.Append("Holds ").Append(r.OccupantCapacity).Append(" people\n");
                if (r.JobSlots > 0) sb.Append("Jobs: ").Append(r.JobSlots).Append('\n');
            }
            else if (item.Transport != null)
            {
                TransportDef t = item.Transport;
                sb.Append("Cost to build: ").Append(t.BuildCostBase.ToString("N0")).Append(" + ").Append(t.BuildCostPerFloor.ToString("N0")).Append(" a floor");
                if (t.BuildCostPerCar > 0) sb.Append(" + ").Append(t.BuildCostPerCar.ToString("N0")).Append(" a car");
                sb.Append('\n');
                sb.Append("Operating cost: ").Append(t.UpkeepBase.ToString("N0")).Append(" + ").Append(t.UpkeepPerFloor.ToString("N0")).Append(" a floor");
                if (t.UpkeepPerCar > 0) sb.Append(" + ").Append(t.UpkeepPerCar.ToString("N0")).Append(" a car");
                sb.Append('\n');
            }
            else
            {
                sb.Append("Cost to build: ").Append(Runner.Sim.Balance.FloorBuildCost.ToString("N0")).Append(" a tile\n");
            }
            sb.Append("\nKeys: ");
            if (_openCategory != null)
            {
                sb.Append(_openCategory.HotKeyText).Append(" opens ").Append(_openCategory.Name);
                int index = _openCategory.Items.IndexOf(item);
                if (index >= 0 && index < 9 && !locked) sb.Append(", Shift+").Append(index + 1).Append(" picks this");
                sb.Append(", ");
            }
            sb.Append("Esc back to select");
            if (item.Transport != null && item.Transport.MaxCars > 0) sb.Append(", - and = change cars");
            return sb.ToString();
        }

        private void HandlePaletteKeys(Keyboard keys)
        {
            if (_categories.Count == 0) return;
            bool shift = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
            if (shift)
            {
                if (_openCategory == null) return;
                Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
                for (int i = 0; i < digits.Length && i < _openCategory.Items.Count; i++)
                    if (keys[digits[i]].wasPressedThisFrame) PickItem(_openCategory.Items[i]);
                return;
            }
            for (int i = 0; i < _categories.Count; i++)
                if (keys[_categories[i].HotKey].wasPressedThisFrame) OnCategoryClicked(_categories[i]);
            if (keys.escapeKey.wasPressedThisFrame && Tool.Tool == ToolKind.Select) { _openCategory = null; _lockedItem = null; RebuildFlyout(); RefreshPalette(); }
        }
    }
}
