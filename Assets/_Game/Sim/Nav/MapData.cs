namespace Emberveil.Sim
{
    /// <summary>
    /// The map file: every place, wall, height and crossing, and the only file to edit when the map changes.
    /// It holds Dawn's half (X at or below 0). <see cref="MapLayout"/> mirrors it for Dusk, so both sides are always equal.
    /// </summary>
    static class MapData
    {
        public const int Day = 0, Night = 1;

        // ---- Lanes and bases ---------------------------------------------------------------

        /// <summary>Lane centre lines from Dawn's base to the middle of the map.</summary>
        public static readonly Vec2[][] Lanes =
        {
            new[] { V(-66, 0), V(-54, 24), V(-29, 38), V(0, 41) },
            new[] { V(-66, 0), V(-30, 0), V(0, 0) },
            new[] { V(-66, 0), V(-56, -24), V(-30, -39), V(0, -39) },
        };

        /// <summary>The Core stands in the very middle of the round plaza, the guardian on the plaza's outer ring.</summary>
        public static readonly Vec2 Base = V(-66, 0), Spawn = V(-75.5f, 0), Core = Base, Guardian = V(-55, 0);

        /// <summary>By lane, outer tower first.</summary>
        public static readonly Vec2[][] Towers =
        {
            new[] { V(-25, 38.4f), V(-47, 27.9f) },
            new[] { V(-20, 0), V(-40, 0) },
            new[] { V(-26, -39), V(-48, -28.6f) },
        };

        public static readonly Vec2 Boss = V(0, 24), Shrine = V(0, -22);

        /// <summary>Six forest camps on each side. The elder's blessing is worth crossing the river for.</summary>
        public static readonly CampSpot[] Camps =
        {
            new CampSpot(V(-28.6f, 12.2f), CampKind.Pack), new CampSpot(V(-29.5f, -12.6f), CampKind.Lone),
            new CampSpot(V(-43.5f, 14), CampKind.Lone), new CampSpot(V(-30, 24.6f), CampKind.Elder),
            new CampSpot(V(-43, -15.5f), CampKind.Pack), new CampSpot(V(-34.5f, -24), CampKind.Pack),
        };

        /// <summary>Watch stones see for the team that turned them, springs heal whoever drinks first, runes rise with each tide.</summary>
        public static readonly SpotSite[] Spots =
        {
            new SpotSite(SpotKind.Stone, V(-20.5f, 20)), new SpotSite(SpotKind.Stone, V(-12.3f, -22)),
            new SpotSite(SpotKind.Spring, V(-46.5f, 11.8f)), new SpotSite(SpotKind.Spring, V(-21, -20)),
            new SpotSite(SpotKind.Rune, V(0, 10.5f)), new SpotSite(SpotKind.Rune, V(0, -10)),
        };

        // ---- Heights -----------------------------------------------------------------------

        /// <summary>The Overlook. One ramp faces the forest, the other the river.</summary>
        public static readonly Hill[] Hills = { new Hill(V(-20.5f, 20), 5.2f, 180f, 310f) };

        /// <summary>The river north and south of the middle lane, and the floor of the Sunken Court. Lanes cross it as causeways.</summary>
        public static readonly Box[] Lowlands = { new Box(V(0, 12), 8.2f, 12f), new Box(V(0, -16), 8.2f, 16f) };

        /// <summary>The Maw: a round island inside a ring of nothing. You can see and shoot across it, but not walk.</summary>
        public static readonly Disc MawChasm = new Disc(Boss, 10.5f), MawIsland = new Disc(Boss, 6.2f);

        // ---- Crossings that follow the tide ------------------------------------------------

        public static readonly Bridge[] Bridges =
        {
            new Bridge(V(0, 12.4f), V(0, 19), -1),
            new Bridge(V(-12, 24), V(-5.4f, 24), Day),
            new Bridge(V(0, 29.4f), V(0, 35.6f), Night),
        };

        /// <summary>Gates in the walls of the Sunken Court. Each stands open during its own tide and is a wall during the other.</summary>
        public static readonly Bridge[] Gates =
        {
            new Bridge(V(-1.2f, -14), V(1.2f, -14), Night, 1.1f),
            new Bridge(V(-1.2f, -30), V(1.2f, -30), Day, 1.1f),
        };

        // ---- Walls: they stop walking and sight ----------------------------------------------

        public static readonly Capsule[] Walls =
        {
            // The Highwood, north. Along the middle lane, leaving the Back Gate, the Mid Door and the river mouth.
            Wall(-52.4f, 9.6f, -45.5f, 8.2f), Wall(-36.5f, 8, -26, 8), Wall(-17.5f, 8.3f, -9.5f, 9), Wall(-9.5f, 9, -10.5f, 12.4f, 1.2f),
            // Along the north lane, leaving the Tower Path and the North Door.
            Wall(-49.5f, 18.8f, -42, 23.1f), Wall(-34, 27.5f, -24.5f, 31.6f), Wall(-15.8f, 33, -11.2f, 33.4f),
            // The Elder Grove, to circle and lose a chaser.
            Wall(-33.5f, 17.4f, -33, 16.8f, 3.2f),

            // The Drowned Quarter, south. Along the middle lane, leaving the Broken Gate and the Colonnade.
            Wall(-52.4f, -9.6f, -46, -8.2f), Wall(-38, -8, -30.5f, -8), Wall(-22.5f, -8, -9.5f, -8),
            // The Sunken Court: four walls, two side doors that never close, and pillars to fight around.
            Wall(-8, -14, -2.9f, -14, 1.1f), Wall(-8, -30, -2.9f, -30, 1.1f),
            Wall(-8, -14, -8, -18.2f, 1.1f), Wall(-8, -25.8f, -8, -30, 1.1f),
            Wall(-4, -18, -4, -18, 1.1f), Wall(-4, -26, -4, -26, 1.1f),
            // The Vault: a small room with a door to the forest and one to the Long Hall.
            Wall(-25, -14, -17, -14, 1.1f), Wall(-25, -26, -17, -26, 1.1f),
            Wall(-25, -14, -25, -17, 1.1f), Wall(-25, -23, -25, -26, 1.1f),
            Wall(-17, -14, -17, -18.9f, 1.1f), Wall(-17, -25, -17, -26, 1.1f),
            // A fallen hall in the open ground.
            Wall(-35, -17, -32.5f, -17, 2.2f),
            // Along the south lane, leaving the Tower Path and the South Door.
            Wall(-50.6f, -19.1f, -45.3f, -22.3f), Wall(-39, -26.1f, -30.2f, -31.3f), Wall(-20.4f, -32.2f, -16.6f, -32.2f),
        };

        // ---- Dash spots: the only places where a dash goes through a wall ---------------------

        /// <summary>
        /// From one side of a wall to the other. Only walls up to <see cref="MapLayout.MaxDashWall"/> thick may have one, which
        /// leaves out the long forest walls (2.6 m).
        /// </summary>
        public static readonly Capsule[] DashSpots =
        {
            // The spur between the Highwood and the north river.
            DashSpot(-12.2f, 10.9f, -8, 12.1f),
            // Out of the Vault, or into it, past both doors.
            DashSpot(-21, -12, -21, -16), DashSpot(-21, -24, -21, -28),
            // The Sunken Court, beside its two gates.
            DashSpot(-5.5f, -12, -5.5f, -16), DashSpot(-5.5f, -28, -5.5f, -32),
        };

        // ---- Tall grass --------------------------------------------------------------------

        public static readonly Disc[] Brush =
        {
            new Disc(V(-13, 43.6f), 3.0f), new Disc(V(-13, -41.8f), 3.0f),
            new Disc(V(-11, 4.6f), 2.7f), new Disc(V(-11, -4.6f), 2.7f),
            new Disc(V(-21.7f, 11.3f), 2.1f), new Disc(V(-20.5f, 30), 2.4f), new Disc(V(-39, 18.2f), 2.0f), new Disc(V(-47.3f, 16), 1.9f),
            new Disc(V(-26.5f, -11), 2.1f), new Disc(V(-24, -29.8f), 2.1f), new Disc(V(-39.3f, -20.6f), 2.0f), new Disc(V(-12.4f, -30.6f), 1.9f), new Disc(V(-47.6f, -16.4f), 1.9f),
        };

        // ---- Named places --------------------------------------------------------------------

        /// <summary>Spots bots plan with. Those off the middle line exist once on each side.</summary>
        public static readonly Place[] Places =
        {
            new Place("the Maw", PlaceKind.Lair, Boss), new Place("the Sunken Court", PlaceKind.Lair, Shrine),
            new Place("the north river", PlaceKind.River, V(0, 10.5f)), new Place("the south river", PlaceKind.River, V(0, -10.5f)),

            new Place("the front gate", PlaceKind.Door, V(-49, 0), MapLayout.Middle),
            new Place("the upper gate", PlaceKind.Door, V(-58.7f, 14.6f), MapLayout.North), new Place("the lower gate", PlaceKind.Door, V(-60, -14.6f), MapLayout.South),
            new Place("the Back Gate", PlaceKind.Door, V(-41, 8.4f), MapLayout.Middle), new Place("the Mid Door", PlaceKind.Door, V(-21.8f, 8), MapLayout.Middle),
            new Place("the Tower Path", PlaceKind.Door, V(-38, 25.3f), MapLayout.North), new Place("the North Door", PlaceKind.Door, V(-20.1f, 32.2f), MapLayout.North),
            new Place("the Upper Postern", PlaceKind.Door, V(-50, 15.8f), MapLayout.North),
            new Place("the Broken Gate", PlaceKind.Door, V(-42, -8), MapLayout.Middle), new Place("the Colonnade", PlaceKind.Door, V(-26.5f, -8), MapLayout.Middle),
            new Place("the Low Path", PlaceKind.Door, V(-42, -24.3f), MapLayout.South), new Place("the South Door", PlaceKind.Door, V(-25.3f, -31.8f), MapLayout.South),
            new Place("the Lower Postern", PlaceKind.Door, V(-50, -15.8f), MapLayout.South),

            new Place("the Overlook", PlaceKind.Hill, V(-20.5f, 20)), new Place("the Vault", PlaceKind.Room, V(-21, -20)), new Place("the Long Hall", PlaceKind.Room, V(-12.5f, -22)),
            new Place("the Moss Spring", PlaceKind.Forest, V(-46.5f, 11.8f)),
            new Place("the Elder Grove", PlaceKind.Forest, V(-38.5f, 17.6f)), new Place("the Fern Hollow", PlaceKind.Forest, V(-27.5f, 24)),
            new Place("the Highwood camp", PlaceKind.Forest, V(-28.6f, 14)), new Place("the Maw's shoulder", PlaceKind.Forest, V(-12.6f, 27.5f)), new Place("the Maw's foot", PlaceKind.Forest, V(-12.4f, 15.5f)),
            new Place("the drowned camp", PlaceKind.Forest, V(-29.5f, -14.4f)), new Place("the fallen hall", PlaceKind.Forest, V(-38.5f, -17)),
            new Place("the drowned yard", PlaceKind.Forest, V(-31, -24)), new Place("the court's corner", PlaceKind.Forest, V(-12.4f, -29.6f)),

            new Place("the middle lane", PlaceKind.Lane, V(0, 0), MapLayout.Middle), new Place("the middle lane", PlaceKind.Lane, V(-30, 0), MapLayout.Middle),
            new Place("the north lane", PlaceKind.Lane, V(0, 41), MapLayout.North), new Place("the north lane", PlaceKind.Lane, V(-29, 38), MapLayout.North), new Place("the north lane", PlaceKind.Lane, V(-50, 26.2f), MapLayout.North),
            new Place("the south lane", PlaceKind.Lane, V(0, -39), MapLayout.South), new Place("the south lane", PlaceKind.Lane, V(-30, -39), MapLayout.South), new Place("the south lane", PlaceKind.Lane, V(-51, -26.9f), MapLayout.South),
        };

        /// <summary>The ways into both lairs. Day and Night say in which tide a way is open.</summary>
        public static readonly Place[] MawDoors =
        {
            new Place("the stone bridge", PlaceKind.LairDoor, V(0, 15.7f)), new Place("the forest bridge", PlaceKind.LairDoor, V(-8.7f, 24), phase: Day),
            new Place("the north bridge", PlaceKind.LairDoor, V(0, 32.5f), phase: Night),
        };
        public static readonly Place[] CourtDoors =
        {
            new Place("the side door", PlaceKind.LairDoor, V(-8.4f, -22)), new Place("the south gate", PlaceKind.LairDoor, V(0, -30), phase: Day),
            new Place("the middle gate", PlaceKind.LairDoor, V(0, -14), phase: Night),
        };

        static Vec2 V(float x, float y) => new Vec2(x, y);
        static Capsule DashSpot(float ax, float ay, float bx, float by) => new Capsule(V(ax, ay), V(bx, by), MapLayout.DashSpotHalfWidth);
        static Capsule Wall(float ax, float ay, float bx, float by, float halfWidth = 1.3f) => new Capsule(V(ax, ay), V(bx, by), halfWidth);
    }
}
