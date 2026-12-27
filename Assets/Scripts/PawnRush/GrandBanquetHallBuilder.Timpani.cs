using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // 5. The timpani (R1027). The user (12-09, of the curtain that was beat 5): "커튼을 타고 왼쪽으로 넘어가는 부분이 있어.
    // 사실상 오른쪽 커튼은 의미가 없는데 햇갈리게만 하고, 또 왼쪽 커튼 또한 길이라는 느낌이 안 나. 즉 커튼을 타야하는 코스라는
    // 생각이 안 들어. 꼭 커튼이 아니어도 좋고 새로운 무언가가 돼도 상관 없으니 문제를 해결해줘."
    // R1045 (the user 12-09, of a picture of the stage: "바이올린은 위에 있고 팀파니는 왜 아래 있는지 모르겠어"): they stood
    // in the orchestra pit, their heads under the stage's floor; now they play on the stage with the violinists.
    //
    // The orchestra's timpanist stands at the stage's south end, behind his two royal kettledrums - silver kettles on gilt
    // stands - facing the dance floor. The rostrum along the stage's front (the floor a queen sets a pawn down on, level
    // with her shoulders) ends at the small drum's rim, and the small drum's head is level with it. Whoever stands on a
    // drum's head when he strikes it is thrown (a LaunchPad, the shared clock): the small (north) drum onto the big (south)
    // one, and the big one over the orchestra pit onto the buffet. He strikes them in turn every TimpaniPeriod seconds,
    // the big one TimpaniLag after the small one - just after a pawn thrown from the small one has come down on it - so a
    // pawn goes boom - boom - buffet. His mallets rise slowly over the period and come down fast: the rising mallet says when.
    //
    //   - The way: off the queen's shoulders onto the rostrum, south along its carpet, and on through the opening in the
    //     rail across its end onto the small drum's head.
    //   - Nothing else gets there: the drums' sides are polished metal (NoClimb), the big head is 1 m over the small one
    //     and over the rostrum (no jump - nor from a queen's shoulders at her next stop, beside the big drum), the buffet
    //     a throw away over the pit; the orchestra's floor around them sends a fall back to the rostrum (Course).
    //   - The small drum (head 1.6 m round, four or five pawns) keeps everyone where they stood (sameThrow) onto the bigger
    //     one (2.0 m): whoever is pushed off before the stroke waits on the rostrum again, a stroke later. The big one
    //     throws everyone onto one spot on the buffet (a wide floor), north of the fountain's bowl.
    //   - Catching up: a pawn that reaches the small drum just after a stroke waits for the next (3.2 s); everyone who
    //     reaches it within a period leaves together.
    //   - The relief's buffet gangway goes along the west wall, clear of the big drum's throw.
    public static partial class GrandBanquetHallBuilder
    {
        public const float TimpaniPeriod = 3.2f, TimpaniLag = 1.6f;
        // The drums: their heads' middles, their heads' radius and height. Each stands on three gilt legs on the stage inside
        // a solid cylinder (the collider) as wide as its rim; its top is the head. Both rims 0.2 m in from the stage's front
        // (the big one's 1 m from a queen's shoulder at her stop beside it); the big one 2.35 m in from the stage's south
        // edge (its tension rods clear of it), the small one 0.9 m north of it, the rostrum's end at its north rim.
        public const float DrumNR = 1.6f, DrumSR = 2f, DrumRim = .14f, DrumNY = DaisY, DrumSY = DaisY + 1f, DrumGap = .9f;
        public const float DrumNX = StageX1 - .2f - DrumNR - DrumRim, DrumSX = StageX1 - .2f - DrumSR - DrumRim;
        public const float DrumSZ = StageZ0 + 2.35f, DrumNZ = DrumSZ + DrumSR + DrumRim + DrumGap + DrumNR + DrumRim;
        // Where the big drum throws to (on the buffet, 1.7 m in from its north edge, 1.9 m north of the fountain's bowl),
        // and how high over the landings the arcs peak.
        public const float TimpaniLandX = -27.1f, TimpaniLandZ = 15.3f, DrumNClearance = 1.4f, DrumSClearance = 1.2f;
        // The timpanist: his podium (2 m square, 1.6 m) on the stage west of the drums, between them, facing east (each
        // mallet comes down 0.7 - 0.9 m from its head's middle).
        public const float TimpanistX = -24.9f, TimpanistZ = 34.6f, PodiumW = 2f, PodiumH = 1.6f;

        // Where the timpanist's mallet heads come down on the drums (section frame), each ArmReach from its shoulder.
        public static Vector3 StrikePoint(bool north)
        {
            Vector3 shoulder = Shoulder(north);
            float headY = (north ? DrumNY : DrumSY) + BanquetPropShapes.MalletBall;
            var drum = new Vector2(north ? DrumNX : DrumSX, north ? DrumNZ : DrumSZ);
            float across = Mathf.Sqrt(Mathf.Max(0f, BanquetPropShapes.ArmReach * BanquetPropShapes.ArmReach - (shoulder.y - headY) * (shoulder.y - headY)));
            var toward = (drum - new Vector2(shoulder.x, shoulder.z)).normalized;
            return new Vector3(shoulder.x + toward.x * across, headY, shoulder.z + toward.y * across);
        }

        // His shoulders: he faces east, so his left (the small drum's arm) is north.
        public static Vector3 Shoulder(bool north) =>
            V(TimpanistX, StageY + PodiumH + BanquetPropShapes.ShoulderY, TimpanistZ + (north ? 1f : -1f) * BanquetPropShapes.ShoulderX);

        static Material Silver => Arena.Lit("M_BanquetSilver", Arena.Hex("#C9CDD4"), 0f, .25f);
        static Material Velvet => Arena.Lit("M_BanquetVelvet", Arena.Hex("#7A1830"), 0f, .9f);
        static Material Ebony => Arena.Lit("M_BanquetEbony", Arena.Hex("#24201E"), 0f, .45f);
        static Material Ivory => Arena.Lit("M_BanquetIvory", Arena.Hex("#EFE6D2"), 0f, .55f);
        static Material Walnut => Arena.Lit("M_BanquetWalnut", Arena.Hex("#5B3A24"), 0f, .7f);

        // R1176 (the user 12-24: "왈츠에서 기존에 내리는 곳보다 한 바퀴 더 돌면 2번째 북치는 곳에 점프 다이빙으로 올라갈 수 있어. 의도된거라면
        // 좋은데, 생각보다 어렵지 않아서 난이도를 올리던, 막던 해야 해"): it was not meant - a queen's next stop is beside the big
        // drum, its head 1 m over her shoulders and 1 m away. The organ stands between: a row of gilt pipes along the stage's
        // edge from the small drum's middle to 2 m past the stage's south end (a dive from a queen further south comes in
        // slantwise), 3 m and more over her shoulders. Not climbed. The throws pass west of it (small drum to big, big drum
        // to the buffet), the drawn skirts 0.1 m east. The small drum's own way on, along the rostrum, is as it was.
        public const float OrganX = StageX1 + .06f, OrganZ0 = 27f, OrganZ1 = 35.2f, OrganTop = 13.6f;

        static void OrganCase(CourseBuilder b)
        {
            float mid = (OrganZ0 + OrganZ1) * .5f;
            Wall(b, "BH organ case", OrganX - .08f, OrganX + .08f, StageY, OrganTop, OrganZ0, OrganZ1).GetComponent<MeshRenderer>().enabled = false;
            Shape(b, "BH organ case look", V(OrganX, StageY + .02f, mid), -90f, BanquetHallShapes.OrganCase(OrganZ1 - OrganZ0, OrganTop - StageY));
            // its south end stands over the orchestra pit on a post of its own
            Wall(b, "BH organ post", OrganX - .16f, OrganX + .16f, 0f, StageY + .02f, OrganZ0, OrganZ0 + .32f).GetComponent<MeshRenderer>().enabled = false;
            Shape(b, "BH organ post look", V(OrganX, 0f, OrganZ0 + .22f), 0f, BanquetHallShapes.Post(StageY + .02f));
        }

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
                float x = north ? DrumNX : DrumSX, z = north ? DrumNZ : DrumSZ, r = north ? DrumNR : DrumSR, y = north ? DrumNY : DrumSY;
                // the collider: a polished drum on its stand, solid to the stage; its top is the head
                var body = YardKit.Cylinder(root, name, V(x, (StageY + y) * .5f, z), Vector3.up, 2f * (r + DrumRim), y - StageY, null, YardKit.Solid.NoClimb);
                body.GetComponent<MeshRenderer>().enabled = false;
                body.AddComponent<CourseFloor>();
                // the picture, its frame on the stage under the head so a stroke can press it down from there
                var look = new GameObject(name + " look").transform;
                look.SetParent(root, false);
                look.localPosition = V(x, StageY, z);
                var mesh = new GameObject(name + " drum").transform;
                mesh.SetParent(look, false);
                mesh.localPosition = V(0f, y - StageY, 0f);
                mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.Timpano(r, north ? 1.35f : 1.55f, y - StageY);
                mesh.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Cloth, Silver, Velvet };
                looks[d] = look;
                var ring = new GameObject(name + " stroke ring").transform;
                ring.SetParent(root, false);
                ring.localPosition = V(x, y + .04f, z);
                ring.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.StrikeRing();
                ring.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Brass, Brass, Brass };
                ring.gameObject.SetActive(false);
                rings[d] = ring;
                // the head throws whoever stands on it when it is struck: the volume over the whole head (its corners over
                // the rim and beyond: whoever is there is falling anyway)
                var head = new GameObject(name + " head").transform;
                head.SetParent(root, false);
                head.localPosition = V(x, y, z);
                var box = head.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = V(0f, .9f, 0f);
                box.size = V(2f * r, 1.8f, 2f * r);
                var pad = head.gameObject.AddComponent<LaunchPad>();
                if (north) pad.Configure(V(DrumSX - DrumNX, DrumSY - DrumNY, DrumSZ - DrumNZ), DrumNClearance, TimpaniPeriod, 0f, true);
                else pad.Configure(V(TimpaniLandX - DrumSX, BuffetY - DrumSY, TimpaniLandZ - DrumSZ), DrumSClearance, TimpaniPeriod, TimpaniPeriod - TimpaniLag, false);
                pads[d] = pad;
            }

            // The timpanist on his podium on the stage, facing east; his arms turn about his shoulders (BanquetTimpaniShow).
            var podium = new GameObject("BH timpanist podium").transform;
            podium.SetParent(root, false);
            podium.localPosition = V(TimpanistX, StageY + PodiumH, TimpanistZ);
            podium.gameObject.AddComponent<MeshFilter>().sharedMesh = BanquetPropShapes.Podium(PodiumW, PodiumH);
            podium.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Ebony, Ivory, Walnut };
            Wall(b, "BH timpanist podium block", TimpanistX - PodiumW * .5f, TimpanistX + PodiumW * .5f, StageY, StageY + PodiumH,
                 TimpanistZ - PodiumW * .5f, TimpanistZ + PodiumW * .5f).GetComponent<MeshRenderer>().enabled = false;
            var man = new GameObject("BH timpanist").transform;
            man.SetParent(root, false);
            man.localPosition = V(TimpanistX, StageY + PodiumH, TimpanistZ);
            man.localRotation = Quaternion.Euler(0f, 90f, 0f);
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
