namespace ChessFight.Network
{
    // R1197 (2026-12-27, the user on the capacity study's advice: "그냥 추천대로 진행해"): random matching's fixes from
    // Docs/Network/CAPACITY_STUDY.md 8-1, in one place so that they go in, and come out, together. Every one of them is this
    // PC's own choice (which room it asks for, when it knocks, what it does with a bad answer): PCs with and without them
    // play in the same rooms. Still, a test is made with all of a room's PCs one way: a room that one with them has shut
    // stays shut when one without them takes it over, and one without them that hosts takes 13 s, not 3, to hand a room on.
    //
    // They have only run in the simulation (Tools/CapacitySim) and in the session tests, never over real Steam. So the
    // team's test builds (TestSwitch.TeamBuild) have them on, and any other - the one Steam reviews - leaves them off.
    // TO SHIP: once the team has seen the matching work with them over Steam, set Shipped to true, for the first version
    // that players get. Off (or started with -oldMatching, in a test build only) the matching is what it was before R1197 -
    // but for one thing: a room of a mode this build does not know is nobody's to go into or back to, on or off (KnownMode).
    public static class MatchFixes
    {
        public const bool Shipped = false;
        public const string OffArgument = "-oldMatching";

        // Set once, before the session is made (NetworkRuntime); the tests and the simulations set it themselves.
        public static bool On = TestSwitch.TeamBuild(false) || Shipped;
        // The four parts, for the tests and the simulations: the study says that they belong in one version together.
        public static bool Holes = true, FullRooms = true, Parts = true, Rest = true;

        // One failure of Steam no longer ends the matching; a full room keeps its party; a room nobody can run is shut, one
        // that somebody runs is open (SESSION §22 and §23, gaps Q, T, U, Y, Z, AC, AF, AG and AH).
        public static bool MendHoles => On && Holes;
        // A room whose head count, as it came with the search's answer, leaves no place for the party is passed over (gap AA).
        public static bool PassFullRooms => On && FullRooms;
        // With more rooms than Steam lists, each search asks for one part of them.
        public static bool SplitRooms => On && Parts;
        // "Too many joins" from Steam is a rest and a room of one's own, not a full room - in the practice yard too (gaps S, V).
        public static bool RestAfterLimit => On && Rest;
    }
}
