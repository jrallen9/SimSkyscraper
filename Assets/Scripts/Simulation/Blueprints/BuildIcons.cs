using System;
using System.Collections.Generic;
using System.Globalization;

namespace Game.Simulation.Blueprints
{
    public enum IconShapeKind
    {
        /// <summary>A closed, filled shape. Points holds x, y pairs.</summary>
        Polygon = 0,
        /// <summary>A filled disc. Points holds centre x, centre y, radius.</summary>
        Circle = 1,
        /// <summary>An open line with round ends. Points holds x, y pairs, and Width its thickness.</summary>
        Line = 2,
    }

    /// <summary>One flat-coloured shape of a toolbar icon, on a 32 by 32 grid with y running down.</summary>
    public sealed class IconShape
    {
        public IconShapeKind Kind;
        /// <summary>Which colour of the icon palette fills the shape. See <see cref="BuildIcons.ColourOf"/>.</summary>
        public char ColourKey;
        /// <summary>True if the shape carries the dark ink outline of the cel look.</summary>
        public bool Outlined;
        public float Width;
        public float[] Points;
    }

    public struct IconColour
    {
        public byte R, G, B;
        public IconColour(byte r, byte g, byte b) { R = r; G = g; B = b; }
    }

    /// <summary>
    /// The pictures on the build toolbar: one drawn icon for every room, transport and toolbar group, in place of the
    /// initials the buttons used to show. Each icon is a short list of flat-coloured shapes with a dark ink outline, the
    /// same cel look as the room art, written as text so that it needs no image files and stays sharp at any size.
    /// It lives with the blueprints, not the HUD, so the headless tests can check that every shipped room has a picture.
    ///
    /// An icon is shapes separated by semicolons, on a 32 by 32 grid. Each shape is a letter, a colour key and numbers:
    ///   P key x y x y ...   a filled polygon with an ink outline (p: no outline)
    ///   R key x y w h       a rectangle with an ink outline (r: no outline)
    ///   C key x y radius    a disc with an ink outline (c: no outline)
    ///   L key width x y ... an open line with round ends
    /// A room with no icon of its own shows the icon of its toolbar group, so a new blueprint is never a blank button.
    /// To give a new room a picture, add one line to <see cref="Icons"/> under the blueprint's id.
    /// </summary>
    public static class BuildIcons
    {
        /// <summary>The side of the square grid icons are drawn on.</summary>
        public const float GridSize = 32f;
        /// <summary>The thickness of the ink outline, in grid units.</summary>
        public const float OutlineWidth = 1.3f;

        public const string Select = "toolbar.select";
        public const string Demolish = "toolbar.demolish";
        public const string Transport = "toolbar.transport";
        public const string Floor = "toolbar.floor";
        public const string Infrastructure = "toolbar.infrastructure";
        public const string Homes = "toolbar.homes";
        public const string Offices = "toolbar.offices";
        public const string Shops = "toolbar.shops";
        public const string Services = "toolbar.services";
        public const string Utilities = "toolbar.utilities";

        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            // The toolbar's own buttons. The six group icons double as the fallback for a room with no picture of its own.
            { Select, "P W 8,4 8,25 13,20 17,28 20.5,26.5 16.5,19 24,19" },
            { Demolish, "L K 7.6 8,8 24,24; L K 7.6 24,8 8,24; L R 5 8,8 24,24; L R 5 24,8 8,24" },
            { Transport, "P A 10,3 16.5,11 12.5,11 12.5,20 7.5,20 7.5,11 3.5,11; P a 22,29 28.5,21 24.5,21 24.5,12 19.5,12 19.5,21 15.5,21" },
            { Floor, "L w 1.6 6,15 6,6 26,6 26,15; R A 3,18 26,7.5; r a 3.7,22.4 24.6,2.4" },
            { Infrastructure, "R g 6,9 3,8; R g 23,9 3,8; R g 6,18 3,8; R g 23,18 3,8; R A 3,6 26,3.5; R A 3,15 26,3.5; R A 3,24 26,3.5" },
            { Homes, "R W 6,14.5 20,14.5; P A 16,2.5 30,14.5 2,14.5; R t 13,20 6,9" },
            { Offices, "R A 7,3.5 18,25.5; r a 7.7,24 16.6,4.3; r W 10,7 4,4; r W 18,7 4,4; r W 10,14 4,4; r W 18,14 4,4; R d 13.5,22 5,7" },
            { Shops, "R W 5,13.5 22,15; P A 3,14 6,5 26,5 29,14; p W 10,5.7 14,5.7 13.4,13.3 8.4,13.3; p W 18,5.7 22,5.7 23.6,13.3 18.6,13.3; R C 8,18 7,10.5; R C 18,18 7,6" },
            { Services, "P A 5,22 6,15 10,10 16,8 22,10 26,15 27,22; p a 19,9.4 22,10.6 25.4,15.2 26.3,21.3 22,21.3 21.5,15; R w 3,22 26,4.5; C A 16,6 2.3" },
            { Utilities, "P Y 18,2 7,18 14.5,18 12,30 25,12 17,12" },

            // Infrastructure.
            { "room.lobby", "R w 4,9 24,20; R C 9,13 6.5,16; R C 16.5,13 6.5,16; R A 2,5 28,5" },
            { "room.sky_lobby", "R w 5,15 22,14; R C 10,18.5 5.5,10.5; R C 16.5,18.5 5.5,10.5; R A 3,12.5 26,4; c K 11,7 4.9; c K 16.5,5.8 5.3; c K 21.5,7.5 4.3; c W 11,7 3.8; c W 16.5,5.8 4.2; c W 21.5,7.5 3.2" },
            { "room.parking_garage", "R B 4,4 24,24; r b 4.7,24 22.6,3.3; L W 3.6 12.5,23.5 12.5,9.5 18,9.5 20.5,12 20.5,14.5 18,17 12.5,17" },
            { "room.transit_station", "L g 2 9,24 6,29.5; L g 2 23,24 26,29.5; L g 2 5,27.5 27,27.5; P B 9,4 23,4 26,7 26,24 6,24 6,7; r b 6.7,20 18.6,3.3; R C 9,7.5 14,7.5; c Y 10.5,20 1.8; c Y 21.5,20 1.8" },

            // Homes: one house, marked with the kind of worker it is built for.
            { "room.apartment_small", "R W 6,14.5 20,14.5; P A 16,2.5 30,14.5 2,14.5; R t 9,20 5,9; R C 17,18.5 6,5.5" },
            { "room.crew_quarters", "R W 6,14.5 20,14.5; P A 16,2.5 30,14.5 2,14.5; P Y 10,25 10,22 12,19 16,18 20,19 22,22 22,25; R Y 8,24.5 16,2.6" },
            { "room.technician_studio", "R W 6,14.5 20,14.5; P A 16,2.5 30,14.5 2,14.5; L K 4.2 11,26 18.5,19.5; L g 2.2 11,26 18.5,19.5; C g 19.5,19 3.2; p W 19.5,19 21.5,15.3 23.4,17.2" },
            { "room.professional_suite", "R W 6,14.5 20,14.5; P A 16,2.5 30,14.5 2,14.5; L K 1.5 13.5,20 13.5,17.8 18.5,17.8 18.5,20; R t 10,20 12,7.5; r Y 15,22.3 2,2.4" },
            { "room.research_residence", "R W 6,14.5 20,14.5; P A 16,2.5 30,14.5 2,14.5; P C 14.5,16.8 17.5,16.8 17.5,20.5 21,27.3 11,27.3 14.5,20.5; p P 12.7,24 19.3,24 20.2,26.6 11.8,26.6" },

            // Offices.
            { "room.office_small", "R T 3,21 26,3.2; r t 6,24.2 2.6,5; r t 23.4,24.2 2.6,5; r g 14.7,17 2.6,4; R g 11.5,19 9,2; R d 8,4.5 16,12.5; r C 9.6,6.1 12.8,9.3" },
            { "room.office_construction", "P Y 5,21 5,17 8,11 13,8 19,8 24,11 27,17 27,21; p O 14.3,8.4 17.7,8.4 17.7,20 14.3,20; R Y 2,20 28,4.2" },
            { "room.office_civil_engineering", "r d 5.5,22 3.4,7; r d 23.1,22 3.4,7; L K 4 4,19.5 9,12 16,9 23,12 28,19.5; L A 2.2 4,19.5 9,12 16,9 23,12 28,19.5; L A 1.5 9,12 9,20; L A 1.5 16,9 16,20; L A 1.5 23,12 23,20; R w 2,19.5 28,3.4" },
            { "room.office_software", "R d 3,5 26,22; r A 3.7,5.7 24.6,4; c W 6.6,7.7 1; c W 9.6,7.7 1; L G 2 11,14 7.5,18 11,22; L G 2 21,14 24.5,18 21,22; L W 2 17.5,13.5 14.5,22.5" },
            { "room.office_systems_ops", "R d 6,4 20,24; r g 8,6.5 16,4.5; r g 8,13 16,4.5; r g 8,19.5 16,4.5; c G 10.5,8.7 1.1; c G 10.5,15.2 1.1; c Y 10.5,21.7 1.1; L W 1.4 14,8.7 21,8.7; L W 1.4 14,15.2 21,15.2; L W 1.4 14,21.7 21,21.7" },
            { "room.office_repair", "L K 6.6 8,25 20,13; C w 22,10 6; L w 4.4 8,25 20,13; p K 21.5,10.5 25.5,2.5 30.5,7.5; c O 8,25 1.7" },
            { "room.office_marketing", "P g 8,19 12.5,19 13.5,26.5 9.5,26.5; P A 5,13 13,13 25,6 25,26 13,19 5,19; p a 13,16 25,16 25,25 13,18.6; R w 2.5,13 3.5,6; L Y 1.8 27.5,11 30,9; L Y 1.8 28,16 31,16; L Y 1.8 27.5,21 30,23" },
            { "room.lab", "P C 13,3.5 19,3.5 19,11 27,27.5 5,27.5 13,11; p G 9.9,19 22.1,19 25.6,26.3 6.4,26.3; R w 11.5,2 9,2.6; c W 14,22.5 1.2; c W 18.3,21 0.9" },
            { "room.office_medical_devices", "P R 16,28 4,16 4,10 7,6 12,6 16,10 20,6 25,6 28,10 28,16; L W 2 5.8,15.5 11,15.5 13.5,10.5 17,20.5 19.5,15.5 26.2,15.5" },
            { "room.office_automotive", "P A 2,22 2,17 7,16 11,10 21,10 25,16 30,17.5 30,22; p C 12,11.5 16,11.5 16,16 9.2,16; p C 17.5,11.5 20.3,11.5 23,16 17.5,16; C d 9,23 3.5; C d 23,23 3.5; c w 9,23 1.3; c w 23,23 1.3" },

            // Shops.
            { "room.food_counter", "P T 5,14 7,8 12,5 20,5 25,8 27,14; c W 12,8.5 0.8; c W 16.5,7.5 0.8; c W 21,9 0.8; P T 5,21 27,21 26,26.5 6,26.5; R t 5,17 22,4; R G 3.5,14 25,3" },
            { "room.shop_provisions", "L K 2 11.5,14 11.5,7.5 14,4.5 18,4.5 20.5,7.5 20.5,14; P T 6,11 26,11 28,29 4,29; p t 4.6,25.5 27.4,25.5 27.7,28.4 4.3,28.4; c R 16,20 3.6; L G 1.7 16,16.6 17.6,14.6" },
            { "room.lounge", "L K 3.4 16,17 16,27; L w 1.6 16,17 16,27; R w 10,26.5 12,2.6; P C 5,6 27,6 16,18; p O 8.6,9.5 23.4,9.5 16,17; c G 20,8 2.1" },
            { "room.market_hall", "R T 4,15 24,13; P R 2,6 9.3,6 9.3,14 2,14; p W 9.3,6 16,6 16,14 9.3,14; p R 16,6 22.7,6 22.7,14 16,14; p W 22.7,6 30,6 30,14 22.7,14; L K 1.3 2,6 30,6 30,14 2,14 2,6; c R 10,22 2.6; c Y 16,22 2.6; c G 22,22 2.6" },
            { "room.shop_outfitter", "L K 2 16,4 16,8; P B 12,7 20,7 29,13 25.5,18 22,16 22,28 10,28 10,16 6.5,18 3,13; p b 13,7 19,7 16,11" },
            { "room.shop_books", "P W 4,8 15,6 15,26 4,28; P W 28,8 17,6 17,26 28,28; R t 15,5.5 2,21.5; L g 1.2 6.5,12 12.5,11; L g 1.2 6.5,16 12.5,15; L g 1.2 6.5,20 12.5,19; L g 1.2 19.5,11 25.5,12; L g 1.2 19.5,15 25.5,16; L g 1.2 19.5,19 25.5,20" },
            { "room.restaurant", "C W 16,16 9.5; c w 16,16 6.3; c W 16,16 5; L w 2 5,6 5,26; L w 1.4 3.4,6 3.4,12 6.6,12 6.6,6; L w 2 27,13 27,26; P w 25.6,5 28.4,7 28.4,14 25.6,14" },
            { "room.club", "L g 1.6 16,2 16,6; C W 16,13 7.5; L w 1.2 9,11 23,11; L w 1.2 9,15.5 23,15.5; L w 1.2 13,6.5 13,19.5; L w 1.2 19,6.5 19,19.5; L P 2 6,24 3,29; L Y 2 16,24 16,30; L C 2 26,24 29,29" },
            { "room.gym", "L W 3 7,16 25,16; R B 4.5,8 4,16; R B 23.5,8 4,16; R b 2,11 2.5,10; R b 27.5,11 2.5,10" },
            { "room.theatre", "R d 3,4 26,24; P R 4,5 15,5 13,14 8,21 4,24; P R 28,5 17,5 19,14 24,21 28,24; p Y 13.2,13 14.6,13 9,21.6 7.8,20.6; p Y 18.8,13 17.4,13 23,21.6 24.2,20.6; R t 3,25 26,3.5" },
            { "room.shop_pharmacy", "C W 16,16 13; p G 13,7 19,7 19,13 25,13 25,19 19,19 19,25 13,25 13,19 7,19 7,13 13,13" },

            // Services.
            { "room.data_relay", "L K 3.6 16,14 16,28; L w 1.8 16,14 16,28; P w 9,28 23,28 21,25 11,25; C R 16,12 2.6; L C 1.8 10.5,6.5 8.5,12 10.5,17.5; L C 1.8 21.5,6.5 23.5,12 21.5,17.5; L C 1.8 6,3.5 3,12 6,20.5; L C 1.8 26,3.5 29,12 26,20.5" },
            { "room.garden", "R t 14,18 4,10; C n 16,12 9.6; c G 14.6,10.6 6.6; R n 5,27.5 22,2.4" },
            { "room.security_post", "P B 16,3 27,7 27,16 23,24 16,29 9,24 5,16 5,7; p b 16,4.2 25.8,7.8 25.8,15.7 22.1,23.2 16,27.6; L W 2.8 10.5,15.5 14.5,20 21.5,11" },
            { "room.clinic", "L K 3.6 12,10 12,6 20,6 20,10; L w 1.5 12,10 12,6 20,6 20,10; R W 5,10 22,17.5; p R 14,13.5 18,13.5 18,16.8 21.3,16.8 21.3,20.7 18,20.7 18,24 14,24 14,20.7 10.7,20.7 10.7,16.8 14,16.8" },
            { "room.maintenance_bay", "L K 3.6 11,13 11,8 21,8 21,13; L g 1.5 11,13 11,8 21,8 21,13; R R 4,13 24,14.5; r r 4.7,13.7 22.6,3.6; R Y 14.3,15 3.4,4.4" },
            { "room.hydroponics", "L n 2 16,21 16,11; P G 16,13.5 9,11.5 7,5 13,7; P G 16,13.5 23,11.5 25,5 19,7; R C 4,20.5 24,8; r B 4.7,24.3 22.6,3.5" },
            { "room.kitchen", "C W 10,10.5 5; C W 22,10.5 5; C W 16,8.5 6; R W 9,12.5 14,12; r W 9.5,9 13,5; R w 9,21.5 14,4.5" },
            { "room.sanitation", "P G 7,10.5 25,10.5 23,29 9,29; L n 1.5 12.5,14.5 13.2,25; L n 1.5 16,14.5 16,25; L n 1.5 19.5,14.5 18.8,25; R w 13,3.5 6,3.5; R w 5,7 22,3.5" },
            { "room.storage", "R T 10,4 12,12; r t 15,4.7 2,10.6; R T 3,16 12,12; r t 8,16.7 2,10.6; R T 17,16 12,12; r t 22,16.7 2,10.6" },
            { "room.loading_dock", "R A 3,8 16,14; r a 3.7,18.7 14.6,2.6; P w 19,12 25,12 29,17 29,22 19,22; p C 20.7,13.6 24.2,13.6 26.8,17 20.7,17; C d 9,23.5 3.3; C d 23.5,23.5 3.3; c w 9,23.5 1.2; c w 23.5,23.5 1.2" },
            { "room.docking_port", "P R 11,15 5,24 11,22; P R 21,15 27,24 21,22; P O 13,22 19,22 16,30; P W 16,2 20,6.5 21,11 21,22 11,22 11,11 12,6.5; p w 18.3,7 20.3,11.2 20.3,21.3 18.3,21.3; C C 16,12.5 2.7" },

            // Utilities.
            { "room.power_plant", "C Y 16,16 13; P d 18,5.5 9.5,17.5 15,17.5 13.5,26.5 22.5,14 17,14" },
            { "room.water_plant", "P B 16,3 24,15 25,20 22,26 16,28.5 10,26 7,20 8,15; p b 16,27.4 21.4,25.2 24,20 23.2,15.4 20.6,11.5 21.4,19.5 19.3,23.6; L W 2 11.3,18.5 12.3,22.3" },

            // Transport.
            { "transport.stairs", "P A 3,28.5 3,22 10,22 10,16 17,16 17,10 24,10 24,4 29,4 29,28.5; p a 3.7,25.5 28.3,25.5 28.3,27.8 3.7,27.8" },
            { "transport.escalator", "L K 7.8 4.5,24 10,24 22,9 27.5,9; L A 5.2 4.5,24 10,24 22,9 27.5,9; L w 1.8 5,17.5 9,17.5 19.5,4.5; c W 14.5,12.5 2.2; L W 2.4 14.5,15.6 14.5,18.5" },
            { "transport.elevator_standard", "P A 8.5,7.5 12,2.5 15.5,7.5; P A 16.5,2.8 23.5,2.8 20,7.8; R w 6,10 20,19.5; R C 8.5,12.5 7,17; R C 16.5,12.5 7,17" },
            { "transport.elevator_express", "L K 4.2 9,7.5 16,2.8 23,7.5; L Y 2.4 9,7.5 16,2.8 23,7.5; L K 4.2 9,12.5 16,7.8 23,12.5; L Y 2.4 9,12.5 16,7.8 23,12.5; R w 8,15 16,14.5; R C 10,17.5 5.5,12; R C 16.5,17.5 5.5,12" },
            { "transport.elevator_service", "R w 5,3 22,26.5; r d 7,5 18,22.5; L W 1.9 22,11 22,23.5 9.5,23.5; R T 10.5,15 9,7; c w 12.5,26 1.5; c w 19.5,26 1.5" },
            { "transport.elevator_freight", "R g 3,6 26,23.5; r d 5,11.5 22,16; r Y 3.7,6.7 24.6,3.6; p K 6,6.7 9,6.7 7,10.3 4,10.3; p K 12,6.7 15,6.7 13,10.3 10,10.3; p K 18,6.7 21,6.7 19,10.3 16,10.3; p K 24,6.7 27,6.7 25,10.3 22,10.3; R T 9.5,15.5 13,12; r t 15,16.2 2,10.6" },

            // Rooms other work is adding. Their pictures wait here under the ids they are expected to take.
            // The owner's rooms: a penthouse window over a sofa, and a framed picture under its lamp.
            { "room.owners_residence", "R r 3,5 26,22; R d 17,8 10,9; c Y 24,11 1.8; R Y 5,8 8,6; r b 6.2,9.2 5.6,3.6; R T 5,19 13,5; r t 5,22 13,2; L Y 1.6 3,27 29,27" },
            // Finance: a bank's columns, a brokerage's rising line, an investment house's pie.
            { "room.bank_branch", "P W 16,3 29,10 3,10; R W 5,10 22,2.5; R w 6,12.5 3.4,11; R w 14.3,12.5 3.4,11; R w 22.6,12.5 3.4,11; R W 3,23.5 26,4; c Y 16,7.4 1.5" },
            { "room.brokerage", "R d 3,4 26,21; L G 2.2 6,20 11,15 15,18 20,10 26,7; P G 26,4.5 28,10 22.5,8.5; L w 1.4 6,23 26,23; R g 13,25 6,3" },
            { "room.investment_house", "C B 15,15 10.5; P Y 15,15 15,4.5 22.4,7.6 25.5,15; L K 1.3 15,15 15,4.5; L K 1.3 15,15 25.5,15; R T 6,26 20,3; c W 15,15 2" },
            { "room.data_hall", "R g 3,4 26,24; R d 6,7 5,18; R d 13.5,7 5,18; R d 21,7 5,18; L Y 2 7,11 10,11; L Y 2 14.5,11 17.5,11; L Y 2 22,11 25,11; L Y 2 7,16 10,16; L Y 2 14.5,16 17.5,16; L Y 2 22,16 25,16; L Y 2 7,21 10,21; L Y 2 14.5,21 17.5,21; L Y 2 22,21 25,21" },
            { "room.vault", "R g 3,4 26,24; C w 16,16 9; C d 16,16 6.2; L Y 2 16,16 16,10.5; L Y 2 16,16 20.8,18.8; L Y 2 16,16 11.2,18.8; c Y 16,16 1.8; R d 4.5,9 2.5,4; R d 4.5,19 2.5,4" },
            { "room.gallery", "R W 3,4 26,24; R Y 8,9 16,13; r B 10,11 12,9; r b 10,16.5 12,3.5; c O 18.5,14.5 1.8; L Y 1.6 13,6 19,6; L g 1.6 6,25.5 26,25.5" },
            { "room.school", "R W 5,14 22,15.5; P R 16,6 29,14.5 3,14.5; R A 14.3,2 3.4,4.5; c Y 16,11.5 1.5; R t 13.5,21 5,8.5; r C 7.5,18 3.5,4; r C 21,18 3.5,4" },
            { "room.university", "L K 3 25.5,12 25.5,21; L Y 1.4 25.5,12 25.5,21; c Y 25.5,22 1.9; P d 9,15 23,15 23,22 16,25 9,22; P A 16,4 30,11.5 16,19 2,11.5" },
            { "room.elevated_rail_station", "R g 7,21 3,8.5; R g 22,21 3,8.5; R w 2,18 28,3.4; P B 5,6 24,6 28,10 28,18 5,18; r b 5.7,14.5 21.6,2.8; r C 7.5,8.5 5,4.5; r C 14.5,8.5 5,4.5; p C 21.5,8.5 23.5,8.5 26,11 26,13 21.5,13" },
            { "room.air_taxi_deck", "L K 3.2 6,8 26,8; L w 1.4 6,8 26,8; L K 2.6 9,8 9,12; L K 2.6 23,8 23,12; P A 8,12 24,12 27,17 24,21 8,21 5,17; p C 16.5,13.5 23.2,13.5 25.2,16.8 16.5,16.8; L g 1.8 9,21 7,25.5; L g 1.8 23,21 25,25.5; L g 2 4,26 28,26" },
            { "room.skybridge", "R g 2,4 8,25; r C 4,7 4,3; r C 4,13 4,3; r C 4,22 4,3; R g 22,4 8,25; r C 24,7 4,3; r C 24,13 4,3; r C 24,22 4,3; R C 10,14 12,6.5; L w 1.2 10.7,17.5 21.3,17.5; L A 1.8 10,14 16,10.5 22,14" },
        };

        private static readonly Dictionary<string, IconShape[]> Parsed = new Dictionary<string, IconShape[]>();
        private static readonly object Gate = new object();

        /// <summary>Every id that has a picture of its own: blueprint ids and the toolbar's own buttons.</summary>
        public static IEnumerable<string> Ids { get { return Icons.Keys; } }

        /// <summary>True if this blueprint or toolbar button has a picture drawn for it, not a group's stand-in.</summary>
        public static bool HasOwnIcon(string id)
        {
            return id != null && Icons.ContainsKey(id);
        }

        /// <summary>The icon id of a toolbar group, which is also what a room of that group shows when it has no picture.</summary>
        public static string GroupIconId(BuildGroup group)
        {
            switch (group)
            {
                case BuildGroup.Infrastructure: return Infrastructure;
                case BuildGroup.Homes: return Homes;
                case BuildGroup.Offices: return Offices;
                case BuildGroup.Shops: return Shops;
                case BuildGroup.Utilities: return Utilities;
                default: return Services;
            }
        }

        /// <summary>The id of the icon a room shows: its own if one is drawn, otherwise its toolbar group's.</summary>
        public static string IconIdFor(RoomDef def)
        {
            return HasOwnIcon(def.Id) ? def.Id : GroupIconId(BuildMenu.GroupOf(def));
        }

        /// <summary>The id of the icon a transport shows: its own if one is drawn, otherwise the transport group's.</summary>
        public static string IconIdFor(TransportDef def)
        {
            return HasOwnIcon(def.Id) ? def.Id : Transport;
        }

        /// <summary>The shapes of an icon, back to front. An id with no picture gives the services icon, never nothing.</summary>
        public static IReadOnlyList<IconShape> Shapes(string id)
        {
            if (!HasOwnIcon(id)) id = Services;
            lock (Gate)
            {
                IconShape[] shapes;
                if (!Parsed.TryGetValue(id, out shapes))
                {
                    shapes = Parse(Icons[id]);
                    Parsed[id] = shapes;
                }
                return shapes;
            }
        }

        /// <summary>
        /// The colour a key stands for. 'A' is the accent, the tint of the toolbar group the button sits in, and 'a' is its
        /// shade; the rest are fixed. An unknown key gives the ink colour.
        /// </summary>
        public static IconColour ColourOf(char key, IconColour accent)
        {
            switch (key)
            {
                case 'A': return accent;
                case 'a': return new IconColour((byte)(accent.R * 0.68f), (byte)(accent.G * 0.68f), (byte)(accent.B * 0.72f));
                case 'W': return new IconColour(240, 242, 247);
                case 'w': return new IconColour(184, 191, 205);
                case 'g': return new IconColour(128, 137, 156);
                case 'd': return new IconColour(72, 80, 100);
                case 'R': return new IconColour(234, 88, 86);
                case 'r': return new IconColour(176, 58, 64);
                case 'O': return new IconColour(244, 150, 66);
                case 'Y': return new IconColour(250, 212, 86);
                case 'G': return new IconColour(112, 204, 112);
                case 'n': return new IconColour(58, 140, 82);
                case 'B': return new IconColour(96, 166, 240);
                case 'b': return new IconColour(56, 108, 186);
                case 'C': return new IconColour(150, 220, 242);
                case 'T': return new IconColour(214, 164, 108);
                case 't': return new IconColour(150, 102, 64);
                case 'P': return new IconColour(176, 132, 232);
                default: return Ink;
            }
        }

        /// <summary>The outline colour: the same ink the room art is drawn with.</summary>
        public static readonly IconColour Ink = new IconColour(24, 28, 40);

        /// <summary>True if the key names a colour of the icon palette.</summary>
        public static bool IsColourKey(char key)
        {
            return "AaWwgdRrOYGnBbCTtPK".IndexOf(key) >= 0;
        }

        /// <summary>Reads an icon's text into shapes. Throws FormatException, naming the shape, if the text is not an icon.</summary>
        public static IconShape[] Parse(string text)
        {
            var shapes = new List<IconShape>();
            string[] parts = text.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;
                string[] tokens = part.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 3 || tokens[0].Length != 1 || tokens[1].Length != 1 || !IsColourKey(tokens[1][0]))
                    throw new FormatException("Not an icon shape: " + part);
                var numbers = new float[tokens.Length - 2];
                for (int n = 0; n < numbers.Length; n++)
                    if (!float.TryParse(tokens[n + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[n]))
                        throw new FormatException("Not a number in icon shape: " + part);
                char op = tokens[0][0];
                var shape = new IconShape { ColourKey = tokens[1][0], Outlined = char.IsUpper(op) };
                switch (char.ToUpperInvariant(op))
                {
                    case 'P':
                        if (numbers.Length < 6 || numbers.Length % 2 != 0) throw new FormatException("A polygon needs three or more points: " + part);
                        shape.Kind = IconShapeKind.Polygon;
                        shape.Points = numbers;
                        break;
                    case 'R':
                        if (numbers.Length != 4) throw new FormatException("A rectangle needs x, y, width and height: " + part);
                        shape.Kind = IconShapeKind.Polygon;
                        shape.Points = new[]
                        {
                            numbers[0], numbers[1], numbers[0] + numbers[2], numbers[1],
                            numbers[0] + numbers[2], numbers[1] + numbers[3], numbers[0], numbers[1] + numbers[3],
                        };
                        break;
                    case 'C':
                        if (numbers.Length != 3 || numbers[2] <= 0f) throw new FormatException("A disc needs x, y and a radius: " + part);
                        shape.Kind = IconShapeKind.Circle;
                        shape.Points = numbers;
                        break;
                    case 'L':
                        if (op != 'L' || numbers.Length < 5 || numbers.Length % 2 != 1 || numbers[0] <= 0f)
                            throw new FormatException("A line needs a width and two or more points: " + part);
                        shape.Kind = IconShapeKind.Line;
                        shape.Outlined = false;
                        shape.Width = numbers[0];
                        shape.Points = new float[numbers.Length - 1];
                        Array.Copy(numbers, 1, shape.Points, 0, shape.Points.Length);
                        break;
                    default:
                        throw new FormatException("Unknown icon shape letter: " + part);
                }
                shapes.Add(shape);
            }
            if (shapes.Count == 0) throw new FormatException("An icon needs at least one shape.");
            return shapes.ToArray();
        }
    }
}
