using System;
using ChessFight.RagdollLab;

namespace ChessFight.BotPlay
{
    // At a device it goes over by the device's own measures and clock - the king's cabinet's rolling shelves, abacus, number board,
    // rolling ladders, cash carriers and paternoster; the stables' hay stair, knights, ridge, tack wall and bridge; the wardrobe's
    // robe rails and shears; the banquet hall's silver dishes, waiters, queens, chocolate fountain and chandeliers; the clock tower's
    // winding drums; the portrait gallery's carried frames, revolving door, watched stair and picture store; the observatory's folding
    // stars, planets, flare, turning stars and telescope cover; the carriage yard's storage rows; the ice pond's skating carousel and floes; the
    // menagerie's kangaroos and orangutans; the jewel workshop's lights, sieves and grindstones; the water garden's boats and lock;
    // the rampart's siege ladders and towers; the chapel's font, water stairs, revolving doors, candle chute, organ, bridge of light
    // and censers. A person's piece over one fits a single moment of it and a single place in a crowd of twelve. Meanwhile no piece
    // is looked for, and nothing calls it stuck.
    public sealed partial class RoutePilot
    {
        enum Device
        {
            None, Beads, Board, Ladders, Carriers, Cabins, Bridge, Robes, Mounts, Ridge, Straps, Arches, Towers, Trays, Waltz, Rows, Boats, Siege,
            Face, Crowns, Bales, Dishes, Carousel, Floes, Pouches, Palms, Lights, Stones, Keys, Waves, Votives, Doors, Tiers, Drums, Turnstile,
            Frames, Keepers, Store, Planets, Handle, Locks, Shelves, Floor, Globe, Gears, Blasts, Worm, Rings, Cover
        }

        RagdollPawn me;                               // its own body, to tell from the others
        Device device;
        double deviceFrom;                            // since when it is at it
        readonly double[] deviceNext = new double[Enum.GetValues(typeof(Device)).Length];   // not before then again

        bool Engaged => device != Device.None;
        bool loose;                                   // at it, but nothing is due there for a while: it has time for the others

        // True: it is at that device, or begins to be. Not out of a leap of a piece, which has to come down first.
        bool Engage(Device d, double T, string intent)
        {
            if (device != d)
            {
                if (Engaged || !ground || leaping || hanging || turning || scaling || T < deviceNext[(int)d]) return false;
                device = d;
                deviceFrom = T;
                // (its piece is over here, and no fault of the piece's)
                Drop("device");
            }
            Lost = false;
            idleSince = asideSince = -1;
            Intent = intent;
            return true;
        }

        // Past it (or away from it): on by the pieces. `off`: for so long somebody else has it.
        void Release(Device d, double off = 0.0)
        {
            if (device != d) return;
            device = Device.None;
            deviceNext[(int)d] = off > 0.0 ? now + off : 0.0;
            nextThink = 0;
            leastAt = now;
            leastDrops = Drops;
        }

        void Disengage()
        {
            if (course == null) { device = Device.None; return; }
            LeaveBeads();
            LeaveBoard();
            LeaveLadders();
            LeaveCarriers();
            LeaveCabins();
            LeaveStalls();
            LeaveRobes();
            LeaveMounts();
            LeaveRidge();
            LeaveStraps();
            LeaveArches();
            LeaveTowers();
            LeaveTrays();
            LeaveWaltz();
            LeaveRows();
            LeaveBoats();
            LeaveSiege();
            LeaveFace();
            LeaveCrowns();
            LeaveBales();
            LeaveDishes();
            LeaveCarousel();
            LeaveFloes();
            LeavePouches();
            LeavePalms();
            LeaveLights();
            LeaveStones();
            LeaveKeys();
            LeaveWaves();
            LeaveVotives();
            LeaveDoors();
            LeaveTiers();
            LeaveDrums();
            LeaveStile();
            LeaveFrames();
            LeaveKeepers();
            LeaveStore();
            LeavePlanets();
            LeaveHandle();
            LeaveLocks();
            LeaveFiles();
            LeaveFloor();
            LeaveGlobe();
            LeaveGears();
            LeaveBlasts();
            LeaveWorm();
            LeaveRings();
            LeaveCover();
        }
    }
}
