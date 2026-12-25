using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using PawnState = ChessFight.RagdollLab.PawnState;
using UnityEngine;
using PB = ChessFight.PawnRush.PortraitGalleryBuilder;
using PG = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's servants' way (⑦): a chute's canvas drops whoever goes through it 3.5 m into the pocket under
    // the room it was in; the pocket's only way out is its ladder up through the hatch in that room's east corner. The way
    // map has no node down there (12-19 s10: 2 rescues in the pockets; s12: a bot 45 s there, jumping at the ceiling, till
    // the run's end), so the pilot gives up "off_map" and the route only says "up". A person: to the ladder's foot in the
    // hatch's shaft, the button held against it, up and out onto the strip north of the hatch.
    public sealed partial class SmartBot
    {
        static PortraitRooms roomsSeen;
        static float roomsLooked = -99f;
        double pocketSince = -1, pocketHop;
        int pocketIn = -1;
        public int PocketClimbs;

        bool PocketStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            if (Time.time - roomsLooked > 3f || Time.time < roomsLooked)
            {
                roomsLooked = Time.time;
                roomsSeen = Object.FindFirstObjectByType<PortraitRooms>(FindObjectsInactive.Exclude);
            }
            if (roomsSeen == null) { pocketIn = -1; return false; }
            var frame = roomsSeen.transform.parent != null ? roomsSeen.transform.parent : roomsSeen.transform;
            var feet = pawn.Hips.position - Vector3.up * pawn.standHeight;
            var f = frame.InverseTransformPoint(feet);
            int n = PG.PartitionZ.Length;
            float lastZ = PG.PartitionZ[n - 1] + PG.PartT;
            bool climbing = pawn.Climbing || pawn.ToppingOut;
            // (in a pocket: under the rooms' floor, or on its ladder on the way up)
            if (Mathf.Abs(f.x) > PB.RoomX || f.z < PB.PocketZ0 - .2f || f.z > lastZ + .2f) { pocketIn = -1; return false; }
            if (f.y < PB.PocketY - .6f || f.y > (climbing && pocketIn >= 0 ? PB.SkyY + .3f : PB.PocketY + 1.6f)) { pocketIn = -1; return false; }
            int k = 0;
            while (k < n - 1 && f.z > PG.PartitionZ[k] + PG.PartT + .15f) k++;
            float hz1 = PB.RoomZ0(k) + 1.3f, lx = PB.RoomX - .6f;
            if (pocketIn != k)
            {
                pocketIn = k;
                pocketSince = T;
                world.Line("bot_pocket")?.S("bot", Name).I("room", k).V("pos", feet).End();
            }
            var foot = frame.TransformPoint(new Vector3(lx, PB.PocketY, hz1 - .35f));
            var into = frame.TransformDirection(Vector3.forward);
            input.aim = into;
            if (climbing)
            {
                Intent = "하인 통로 사다리 오르기";
                input.grab = true;
                input.move = pawn.ToppingOut ? into * .3f : into;
                // (the last half metre is the floor's own edge, which is no hold: hand over hand everybody slides off there, people
                // too - 12-24, six of twelve bots went up and down it till the end. A jump up the wall gets over it)
                if (!pawn.ToppingOut && f.y > PB.SkyY - 1.4f) input.jump = true;
                return true;
            }
            var go = foot - feet;
            go.y = 0f;
            float d = go.magnitude;
            // (one at a time: 12-19 s17, 4 - 9 in pockets 1 and 2 at once, held on to each other in the hatch's 1.2 x 1 m shaft
            // with the button down - 94 pocket entries, 3 bots there at the run's end; the nearest to the foot, or one already
            // on the ladder, goes; the rest wait 1.6 m off with their hands free)
            if (!LadderMine(pawn, frame, foot, d, k))
            {
                Intent = "하인 통로 사다리 차례 기다리기";
                var wait = frame.TransformPoint(new Vector3(PB.RoomX - 2.2f, PB.PocketY, PB.RoomZ0(k) + .9f + (Name.GetHashCode() & 1) * .9f)) - feet;
                wait.y = 0f;
                float w = wait.magnitude;
                input.move = w > .3f ? wait / w * Mathf.Clamp(w, .4f, 1f) : Vector3.zero;
                input.grab = false;
                return true;
            }
            if (d > .3f)
            {
                Intent = "하인 통로 사다리로";
                input.move = go / d * Mathf.Clamp(d, .5f, 1f);
                return true;
            }
            // (at its foot: the breath for 3.5 m first, then against it with the hands; a hop if they do not find it)
            if (pawn.Stamina < .6f) { Intent = "숨 고르기"; input.move = Vector3.zero; return true; }
            Intent = "하인 통로 사다리 잡기";
            input.move = into;
            input.grab = true;
            if (T >= pocketHop && T - pocketSince > 1.0) { input.jump = true; pocketHop = T + 1.2; PocketClimbs++; }
            return true;
        }

        // The ladder is this one's: nobody else in the pocket is on it or nearer its foot.
        bool LadderMine(RagdollPawn pawn, Transform frame, Vector3 foot, float mine, int k)
        {
            foreach (var o in world.Bots)
            {
                if (o == null || o == this || o.Pawn == null || o.Pawn.Hips == null || o.Pawn.State != PawnState.Active) continue;
                var of = o.Pawn.Hips.position - Vector3.up * o.Pawn.standHeight;
                var q = frame.InverseTransformPoint(of);
                if (Mathf.Abs(q.x) > PB.RoomX || q.y < PB.PocketY - .6f || q.y > PB.SkyY + .3f) continue;
                if (q.z < PB.RoomZ0(k) - .2f || q.z > PG.PartitionZ[k] + PG.PartT + .2f) continue;
                if (o.Pawn.Climbing || o.Pawn.ToppingOut) return false;
                if (q.y > PB.PocketY + 1.6f) continue;   // (in the room over it)
                var dv = foot - of;
                dv.y = 0f;
                float theirs = dv.magnitude;
                if (theirs < mine - .05f || Mathf.Abs(theirs - mine) <= .05f && string.CompareOrdinal(o.Name, Name) < 0) return false;
            }
            return true;
        }
    }
}
