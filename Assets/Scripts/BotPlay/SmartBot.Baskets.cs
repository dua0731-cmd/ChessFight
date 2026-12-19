using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using KC = ChessFight.PawnRush.KingsCabinetBuilder;

namespace ChessFight.BotPlay
{
    // The King's cabinet's department baskets (DepartmentBaskets, ⑥): four off the ledge, three off the sill; one of each goes
    // on, the others tip their riders into the well - which one is the seed's and unseen, but a basket that tipped someone
    // shows a red flag for the round and one that took someone on comes back gold. The route goes into one fixed basket,
    // and route-walking bots rode it however often it tipped them (12-19 s8: 337 falls, 28 a bot, at "6 부서 바구니").
    // A person picks: gold if there is one, never red, else one not tried yet. Here: on the ledge or the sill, to the chosen
    // basket's plank; on the plank's end till the basket is home and still; into its middle (its open ends are along the
    // plank: a step too far goes out the other end); still while it rides; out over its open end once it stands at the
    // window it went to (the sill, the King's room). Spread: bots take untried baskets in turn by their own number.
    public sealed partial class SmartBot
    {
        static DepartmentBaskets basketsSeen;
        static float basketsLooked = -99f;
        public int BasketRides;
        int basketRiding = -1;

        static DepartmentBaskets BasketsNow()
        {
            if (basketsSeen == null && (Time.time - basketsLooked > 3f || Time.time < basketsLooked))
            {
                basketsLooked = Time.time;
                basketsSeen = Object.FindFirstObjectByType<DepartmentBaskets>(FindObjectsInactive.Exclude);
            }
            return basketsSeen;
        }

        // The way into a place's baskets along its planks (the cabinet's frame): the ledge's go +x, the sill's +z.
        static Vector3 BasketOut(int place) => place == 0 ? Vector3.right : Vector3.forward;

        int BasketChoice(DepartmentBaskets all, int place)
        {
            int first = -1, n = 0, gold = -1;
            for (int k = 0; k < all.Count; k++)
            {
                var b = all[k];
                if (b == null || b.Place != place) continue;
                if (first < 0) first = k;
                n++;
                if (b.Approved) gold = k;
            }
            if (gold >= 0) return gold;
            if (first < 0) return -1;
            // untried ones in turn, from a place of the bot's own
            int start = Mathf.Abs(Name != null ? Name.GetHashCode() : 0) % n;
            for (int i = 0; i < n; i++)
            {
                var b = all[first + (start + i) % n];
                if (b != null && b.Place == place && !b.Rejected) return first + (start + i) % n;
            }
            return -1;
        }

        bool BasketStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            var all = BasketsNow();
            if (all == null || all.Count == 0 || all[0] == null) { basketRiding = -1; return false; }
            var frame = all[0].transform.parent;
            if (frame == null) return false;
            var feet = pawn.Hips.position - Vector3.up * pawn.standHeight;
            var f = frame.InverseTransformPoint(feet);
            // in a basket (its floor under the feet, between its sides)
            for (int k = 0; k < all.Count; k++)
            {
                var b = all[k];
                if (b == null) continue;
                var q = b.transform.InverseTransformPoint(feet);
                if (Mathf.Abs(q.x) > DepartmentBasket.Size * .5f + .05f || Mathf.Abs(q.z) > DepartmentBasket.Size * .5f + .05f || q.y < -.4f || q.y > DepartmentBasket.Rim + .6f) continue;
                var outW = frame.TransformDirection(BasketOut(b.Place));
                bool there = (b.transform.localPosition - b.Destination).magnitude < .25f && b.Destination != b.Home;
                if (basketRiding != k)
                {
                    basketRiding = k;
                    BasketRides++;
                    world.Line("bot_basket")?.S("bot", Name).I("basket", k).I("place", b.Place).B("rejected", b.Rejected).B("approved", b.Approved).V("pos", feet).End();
                }
                if (there)
                {
                    Intent = "바구니에서 내리기";
                    input.move = outW;
                    input.aim = outW;
                    return true;
                }
                // still in its middle (it starts on its own with someone in it)
                Intent = "바구니 타고 가기";
                var mid = Flat(b.transform.position - feet);
                input.move = mid.magnitude > .25f ? mid.normalized * .4f : Vector3.zero;
                input.aim = outW;
                return true;
            }
            basketRiding = -1;
            if (!pawn.Grounded) return false;
            int place = -1;
            if (f.x > KC.LedgeX0 - .5f && f.x < KC.LedgeX1 + KC.PlankL + .3f && f.z > KC.LedgeZ0 - .5f && f.z < KC.LedgeZ1 + .5f && Mathf.Abs(f.y - KC.BenchY) < 1.2f) place = 0;
            else if (f.x > KC.SillX0 - .3f && f.x < KC.SillX1 + .3f && f.z > KC.SillZ0 - .5f && f.z < KC.SillZ1 + KC.PlankL + .3f && Mathf.Abs(f.y - KC.SillY) < 1.2f) place = 1;
            if (place < 0) return false;
            int pick = BasketChoice(all, place);
            if (pick < 0) return false;
            var basket = all[pick];
            var o = BasketOut(place);
            float plankEnd = DepartmentBasket.Size * .5f + KC.BasketGap + .35f, plankStart = DepartmentBasket.Size * .5f + KC.BasketGap + KC.PlankL - .3f;
            Vector3 home = basket.Home, along = new Vector3(o.z, 0f, o.x);
            // where the feet are against the chosen plank: how far back from the basket along it, how far aside
            float back = Vector3.Dot(home - f, o), aside = Vector3.Dot(f - home, along);
            bool onPlank = back > DepartmentBasket.Size * .5f && back < plankStart + .5f && Mathf.Abs(aside) < .5f;
            Vector3 to;
            bool ready = !basket.Moving && (basket.transform.localPosition - home).magnitude < .1f;
            float edge = place == 0 ? KC.LedgeX1 : KC.SillZ1;
            if (!onPlank && Vector3.Dot(f, o) > edge - .3f) { to = f - o * (Vector3.Dot(f, o) - edge + .7f); Intent = "다른 판자에서 물러나기"; }   // (planks 1 m apart over the well)
            else if (!onPlank) { to = home - o * plankStart; Intent = "고른 바구니 판자로"; }
            else if (!ready && back < plankEnd + .2f) { to = home - o * (plankEnd + .2f); Intent = "바구니 돌아오기 기다리기"; }
            else if (!ready) { to = home - o * (plankEnd + .2f); Intent = "바구니 판자 끝으로"; }
            else { to = home; Intent = "바구니에 타기"; }
            var go = Flat(frame.TransformPoint(to) - feet);
            float d = go.magnitude;
            input.aim = frame.TransformDirection(o);
            input.move = d > .12f ? go / d * Mathf.Clamp(d, .35f, 1f) : Vector3.zero;
            return true;
        }
    }
}
