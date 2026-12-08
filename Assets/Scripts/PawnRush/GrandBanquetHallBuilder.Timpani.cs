using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // 5. The timpani (R1027). The user (12-09, of the curtain that was beat 5): "커튼을 타고 왼쪽으로 넘어가는 부분이 있어.
    // 사실상 오른쪽 커튼은 의미가 없는데 햇갈리게만 하고, 또 왼쪽 커튼 또한 길이라는 느낌이 안 나. 즉 커튼을 타야하는 코스라는
    // 생각이 안 들어. 꼭 커튼이 아니어도 좋고 새로운 무언가가 돼도 상관 없으니 문제를 해결해줘."
    //
    // The orchestra's timpanist stands in the pit between the stage and the dessert buffet with two royal kettledrums -
    // silver kettles on gilt stands, their heads 3 m under the stage's floor and 2 m under the buffet's. Whoever stands
    // on a drum's head when he strikes it is thrown (a LaunchPad, the shared clock): the north drum, right under the
    // stage's south edge, throws onto the south one, and the south one onto the buffet. He strikes them in turn every
    // TimpaniPeriod seconds, the south one TimpaniLag after the north one - just after a pawn thrown from the north one
    // has come down on it - so a pawn goes boom - boom - buffet. His mallets rise slowly over the period and come down
    // fast: the rising mallet says when.
    //
    //   - The way: a queen sets a pawn down at the stage's north end; the carpet runs south along the stage's front and
    //     west along its south edge to above the north drum; a step off the edge lands on its head.
    //   - Nothing else gets there: the drums' sides are polished metal (NoClimb), the south head is 1 m over the north
    //     one (no jump), the buffet 2 m over the south one; the pit's floor ends a run.
    //   - The north drum is the smaller (head 1.6 m round, four or five pawns) and keeps everyone where they stood
    //     (sameThrow) onto the bigger south one (2.0 m): whoever is pushed off before the stroke waits on the stage again,
    //     a stroke later. The south one throws everyone onto one spot on the buffet (a wide floor), north of the
    //     fountain's bowl.
    //   - Catching up: a pawn that reaches the north drum just after a stroke waits for the next (3.2 s); everyone who
    //     reaches it within a period leaves together.
    //   - The relief's buffet gangway goes along the west wall, clear of both drums and their throws.
    public static partial class GrandBanquetHallBuilder
    {
        public const float TimpaniX = -27.1f, TimpaniPeriod = 3.2f, TimpaniLag = 1.6f;
        // The drums: their heads' middles (x TimpaniX), their heads' radius and height. Each stands on three gilt legs
        // inside a solid cylinder (the collider) as wide as its rim; its top is the head.
        public const float DrumNZ = 26.95f, DrumNR = 1.6f, DrumNY = 4.4f, DrumSZ = 20.67f, DrumSR = 2f, DrumSY = 5.4f, DrumRim = .14f;
        // Where the south drum throws to (on the buffet, 1.7 m in from its north edge, 1.9 m north of the fountain's bowl),
        // and how high over the landings the arcs peak.
        public const float TimpaniLandZ = 15.3f, DrumNClearance = 1.4f, DrumSClearance = 1.2f;
        // The timpanist: his podium (2 m square, 1.6 m) between the drums, east of them, facing west.
        public const float TimpanistX = -23.5f, TimpanistZ = 24.01f, PodiumW = 2f, PodiumH = 1.6f;

        // Where the timpanist's mallet heads come down on the drums (section frame), each ArmReach from its shoulder.
        public static Vector3 StrikePoint(bool north)
        {
            Vector3 shoulder = Shoulder(north);
            float headY = (north ? DrumNY : DrumSY) + BanquetPropShapes.MalletBall;
            var drum = new Vector2(TimpaniX, north ? DrumNZ : DrumSZ);
            float across = Mathf.Sqrt(Mathf.Max(0f, BanquetPropShapes.ArmReach * BanquetPropShapes.ArmReach - (shoulder.y - headY) * (shoulder.y - headY)));
            var toward = (drum - new Vector2(shoulder.x, shoulder.z)).normalized;
            return new Vector3(shoulder.x + toward.x * across, headY, shoulder.z + toward.y * across);
        }

        // His shoulders: he faces west, so his right (the north drum's arm) is north.
        public static Vector3 Shoulder(bool north) =>
            V(TimpanistX, PodiumH + BanquetPropShapes.ShoulderY, TimpanistZ + (north ? 1f : -1f) * BanquetPropShapes.ShoulderX);

        static Material Silver => Arena.Lit("M_BanquetSilver", Arena.Hex("#C9CDD4"), 0f, .25f);
        static Material Velvet => Arena.Lit("M_BanquetVelvet", Arena.Hex("#7A1830"), 0f, .9f);
        static Material Ebony => Arena.Lit("M_BanquetEbony", Arena.Hex("#24201E"), 0f, .45f);
        static Material Ivory => Arena.Lit("M_BanquetIvory", Arena.Hex("#EFE6D2"), 0f, .55f);
        static Material Walnut => Arena.Lit("M_BanquetWalnut", Arena.Hex("#5B3A24"), 0f, .7f);

        static void Timpani(CourseBuilder b)
        {
            var root = Root(b, "BH timpani", Vector3.zero);
            var show = root.gameObject.AddComponent<BanquetTimpaniShow>();
            var looks = new Transform[2];
            var rings = new Transform[2];
            var pads = new LaunchPad[2];
            for (int d = 0; d < 2; d++)
            {
                bool north = d == 0;
                string name = "BH timpano " + (north ? "N" : "S");
                float z = north ? DrumNZ : DrumSZ, r = north ? DrumNR : DrumSR, y = north ? DrumNY : DrumSY;
                // the collider: a polished drum on its stand, solid to the floor; its top is the head
                var body = YardKit.Cylinder(root, name, V(TimpaniX, y * .5f, z), Vector3.up, 2f * (r + DrumRim), y, null, YardKit.Solid.NoClimb);
                body.GetComponent<MeshRenderer>().enabled = false;
                body.AddComponent<CourseFloor>();
                // the picture, its frame on the floor under the head so a stroke can press it down from there
                var look = new GameObject(name + " look").transform;
                look.SetParent(root, false);
                look.localPosition = V(TimpaniX, 0f, z);
                var mesh = new GameObject(name + " drum").transform;
                mesh.SetParent(look, false);
                mesh.localPosition = V(0f, y, 0f);
                mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.Timpano(r, north ? 1.35f : 1.55f, y);
                mesh.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Cloth, Silver, Velvet };
                looks[d] = look;
                var ring = new GameObject(name + " stroke ring").transform;
                ring.SetParent(root, false);
                ring.localPosition = V(TimpaniX, y + .04f, z);
                ring.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.StrikeRing();
                ring.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Brass, Brass, Brass };
                ring.gameObject.SetActive(false);
                rings[d] = ring;
                // the head throws whoever stands on it when it is struck: the volume over the whole head (its corners over
                // the rim and beyond: whoever is there is falling anyway)
                var head = new GameObject(name + " head").transform;
                head.SetParent(root, false);
                head.localPosition = V(TimpaniX, y, z);
                var box = head.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = V(0f, .9f, 0f);
                box.size = V(2f * r, 1.8f, 2f * r);
                var pad = head.gameObject.AddComponent<LaunchPad>();
                if (north) pad.Configure(V(0f, DrumSY - DrumNY, DrumSZ - DrumNZ), DrumNClearance, TimpaniPeriod, 0f, true);
                else pad.Configure(V(0f, BuffetY - DrumSY, TimpaniLandZ - DrumSZ), DrumSClearance, TimpaniPeriod, TimpaniPeriod - TimpaniLag, false);
                pads[d] = pad;
            }

            // The timpanist on his podium, facing west; his arms turn about his shoulders (BanquetTimpaniShow).
            var podium = new GameObject("BH timpanist podium").transform;
            podium.SetParent(root, false);
            podium.localPosition = V(TimpanistX, PodiumH, TimpanistZ);
            podium.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.Podium(PodiumW, PodiumH);
            podium.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Ebony, Ivory, Walnut };
            Wall(b, "BH timpanist podium block", TimpanistX - PodiumW * .5f, TimpanistX + PodiumW * .5f, 0f, PodiumH,
                 TimpanistZ - PodiumW * .5f, TimpanistZ + PodiumW * .5f).GetComponent<MeshRenderer>().enabled = false;
            var man = new GameObject("BH timpanist").transform;
            man.SetParent(root, false);
            man.localPosition = V(TimpanistX, PodiumH, TimpanistZ);
            man.localRotation = Quaternion.Euler(0f, 270f, 0f);
            man.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.TimpanistBody();
            man.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Ebony, Ivory, Walnut };
            var arms = new Transform[2];
            for (int d = 0; d < 2; d++)
            {
                var arm = new GameObject("BH timpanist arm " + (d == 0 ? "N" : "S")).transform;
                arm.SetParent(root, false);
                arm.localPosition = Shoulder(d == 0);
                arm.localRotation = Quaternion.LookRotation(StrikePoint(d == 0) - Shoulder(d == 0), Vector3.up);
                arm.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.TimpanistArm();
                arm.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Ebony, Ivory, Walnut };
                arms[d] = arm;
            }
            show.Configure(pads, looks, rings, arms, new[] { DrumNR, DrumSR });
        }
    }
}
