using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // How a figure stands this frame, relative to its spot. Angles in radians.
    // Dx is toward screen right and Dz toward the camera, as on the design samples.
    public struct FigurePose
    {
        public float Jump, Yaw, Tip, Pitch, Flip, Lean, Sit, Squash, Arm, Leg, Dx, Dz;
        // Arms swung forward (+) and back about the shoulders, the left arm one way and the right the other
        // (10-17, the title screen's run: arms pumping against the legs instead of flapping sideways).
        public float ArmSwing;
        public float? ArmLeft, ArmRight;
    }

    // A chess piece in the PAWN RUSH look (the reference picture of 2026-10-01): short
    // dark legs and shoes, round mittens, a smooth body - cream for white, charcoal for
    // black - with the team crown on the chest, and the team pawn's big glossy eyes.
    // Display only: no colliders, no physics. The pivot is on the ground between the
    // feet and the figure faces +Z until it is placed.
    public sealed class LastSceneFigure
    {
        public readonly GameObject Root;
        public readonly PieceKind Kind;
        public readonly int Team;
        // The king's crown, a part of its own so it can fly off on defeat.
        public readonly GameObject Crown;
        readonly Transform rig;
        readonly Transform[] arms, legs;
        Vector3 spot;
        float spotYaw;

        static readonly int[] BodyColor = { 0xF3E9D8, 0x3A3843 }, TrimColor = { 0xE2D4BC, 0x2B2932 };
        static readonly int[] EmblemColor = { 0x2F6FE0, 0xF2C14E }, BlushColor = { 0xF2A3A3, 0x8C5B66 };
        const int Shoe = 0x2A2730, Gold = 0xF2C14E, Eye = 0x17141C;

        static readonly Vector2[] Skirt = { V(0, .38f), V(.5f, .38f), V(.55f, .45f), V(.52f, .55f), V(.45f, .63f), V(.4f, .74f) };
        static readonly Vector2[] RookBody = { V(.41f, .82f), V(.42f, 1.24f), V(.47f, 1.28f), V(.53f, 1.36f), V(.53f, 1.5f), V(.4f, 1.5f), V(.38f, 1.43f), V(0, 1.43f) };
        static readonly Vector2[] BishopBody = { V(.35f, .84f), V(.3f, .98f), V(0, .98f) };
        static readonly Vector2[] PawnBody = { V(.35f, .84f), V(.3f, .98f), V(.27f, 1.06f), V(0, 1.06f) };
        static readonly Vector2[] Mitre = { V(0, 1.04f), V(.3f, 1.06f), V(.37f, 1.22f), V(.38f, 1.4f), V(.33f, 1.58f), V(.22f, 1.75f), V(.08f, 1.86f), V(0, 1.88f) };
        static readonly Vector2[] Horse = { V(-.28f, 0), V(-.31f, .34f), V(-.27f, .6f), V(-.17f, .8f), V(-.11f, .96f), V(-.05f, 1.08f), V(.02f, .92f), V(.14f, .86f), V(.4f, .6f), V(.5f, .47f), V(.47f, .34f), V(.34f, .31f), V(.21f, .35f), V(.12f, .22f), V(.2f, 0) };

        static Vector2 V(float x, float y) => new Vector2(x, y);

        LastSceneFigure(GameObject root, PieceKind kind, int team, Transform rig, Transform[] arms, Transform[] legs, GameObject crown)
        {
            Root = root; Kind = kind; Team = team; this.rig = rig; this.arms = arms; this.legs = legs; Crown = crown;
        }

        public Vector3 Position => Root.transform.position;

        // The match's own models (R148, Resources/MenuPieces, baked by MenuPieceBaker from the ragdoll pawn and
        // Resources/PieceModels): the pawn's Mixamo bones with the piece's skin. A pose turns the upper arm and
        // thigh bones from where the model holds them: the model's own arms (straight out) are the idle Arm .25,
        // and a cheer lifts them from there, about the piece's own shoulder (its LeftShoulder and RightShoulder
        // marks; the pawn's arm bones) and less far than the figures did, at most ModelArmUp: straight up, the
        // pawn's short arms went behind its head.
        const float ModelScale = 1.75f, ModelArmRest = .25f, ModelArmGain = .65f, ModelArmUp = 1.15f, ModelArmDown = .7f;
        static readonly Color BlackTeamTint = new Color(.3f, .29f, .32f);
        static readonly System.Collections.Generic.Dictionary<string, Material> darkened = new System.Collections.Generic.Dictionary<string, Material>();
        bool model;
        readonly Quaternion[] armRest = new Quaternion[2], legRest = new Quaternion[2];
        readonly Vector3[] armAt = new Vector3[2], shoulder = new Vector3[2];   // rig space, at rest
        readonly Transform[] shins = new Transform[2], hands = new Transform[2];
        readonly Quaternion[] shinRest = new Quaternion[2];
        float hipHeight;   // rig space

        public static LastSceneFigure Build(PieceKind kind, int team, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("MenuPieces/" + kind);
            if (prefab != null)
            {
                var built = BuildModel(prefab, kind, team == 1 ? 1 : 0, parent);
                if (built != null) return built;
            }
            return BuildFigure(kind, team, parent);
        }

        static LastSceneFigure BuildModel(GameObject prefab, PieceKind kind, int t, Transform parent)
        {
            var root = new GameObject(kind + (t == 0 ? " (white)" : " (black)"));
            root.transform.SetParent(parent, false);
            var rig = LastSceneArt.Group(root.transform, "Body", Vector3.zero).transform;
            var look = Object.Instantiate(prefab, rig, false);
            look.name = "Model";
            look.transform.localScale = Vector3.one * ModelScale;
            Transform Bone(string name)
            {
                foreach (var b in look.GetComponentsInChildren<Transform>(true)) if (b.name == name) return b;
                return null;
            }
            var arms = new[] { Bone("mixamorig:LeftArm"), Bone("mixamorig:RightArm") };
            var legs = new[] { Bone("mixamorig:LeftUpLeg"), Bone("mixamorig:RightUpLeg") };
            if (arms[0] == null || arms[1] == null || legs[0] == null || legs[1] == null)
            {
                Object.Destroy(root);
                return null;
            }
            // The black side and the bots in black (JY 11-12, chess's white and black): the black set's material for
            // this piece (Resources/PieceModels/Black, charcoal with ivory eyes), else the same model's texture darkened.
            if (t == 1)
            {
                var blackSet = Resources.Load<Material>("PieceModels/Black/" + kind);
                foreach (var r in look.GetComponentsInChildren<Renderer>(true))
                {
                    var source = r.sharedMaterial;
                    if (source == null) continue;
                    if (blackSet != null)
                    {
                        r.sharedMaterial = blackSet;
                        continue;
                    }
                    if (!darkened.TryGetValue(source.name, out var dark) || dark == null)
                    {
                        dark = new Material(source) { name = source.name + " (black)" };
                        if (dark.HasProperty("_Color") || dark.HasProperty("_BaseColor")) dark.color = source.color * BlackTeamTint;
                        darkened[source.name] = dark;
                    }
                    r.sharedMaterial = dark;
                }
            }

            var figure = new LastSceneFigure(root, kind, t, rig, arms, legs, null) { model = true };
            var toRig = Quaternion.Inverse(rig.rotation);
            for (int i = 0; i < 2; i++)
            {
                figure.armRest[i] = toRig * arms[i].rotation;
                figure.legRest[i] = toRig * legs[i].rotation;
                figure.armAt[i] = rig.InverseTransformPoint(arms[i].position);
                var mark = look.transform.Find(i == 0 ? "LeftShoulder" : "RightShoulder");
                figure.shoulder[i] = mark != null ? rig.InverseTransformPoint(mark.position) : figure.armAt[i];
                figure.hands[i] = Bone(i == 0 ? "mixamorig:LeftHand" : "mixamorig:RightHand");
                figure.shins[i] = Bone(i == 0 ? "mixamorig:LeftLeg" : "mixamorig:RightLeg");
                if (figure.shins[i] != null) figure.shinRest[i] = toRig * figure.shins[i].rotation;
                figure.hipHeight += rig.InverseTransformPoint(legs[i].position).y * .5f;
            }
            return figure;
        }

        // R1135: the hand (0 the left, 1 the right) something is held in; null for a figure that is not the match's model.
        public Transform Hand(int side) => model ? hands[side == 1 ? 1 : 0] : null;
        // The middle of the right mitten. The pieces share the pawn's bones, but their mittens sit where their own arms end, so the
        // hand's bone is not in them (measured from the models, in the bone's own space).
        public Vector3 Mitten => hands[1].TransformPoint(Kind == PieceKind.King ? new Vector3(-.00222f, .00064f, .00015f)
            : Kind == PieceKind.Queen ? new Vector3(-.00289f, -.00009f, .00029f) : Kind == PieceKind.Rook ? new Vector3(-.00008f, .00123f, -.00009f)
            : Kind == PieceKind.Bishop ? new Vector3(-.00128f, .00078f, .00008f) : new Vector3(0f, .0006f, 0f));
        // Which way it faces and up, squash and lean included.
        public Quaternion Facing => rig.rotation;
        // How high its hips are over its feet, at a scale of 1.
        public float HipHeight => model ? hipHeight : .5f;

        // After Pose: sitting astride, the thighs out and forward and the shins down the sides, as the yard's riders sit
        // (YardRiderPose.Sit).
        public void Astride()
        {
            if (!model) return;
            var r = rig.rotation;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var thigh = Quaternion.AngleAxis(side * 55f, Vector3.forward) * Quaternion.AngleAxis(-38f, Vector3.right);
                legs[i].rotation = r * thigh * legRest[i];
                if (shins[i] == null) continue;
                shins[i].rotation = r * thigh * Quaternion.AngleAxis(-side * 35f, Vector3.forward) * Quaternion.AngleAxis(48f, Vector3.right) * shinRest[i];
            }
        }

        // R1185: whether it is the match's own model (with bones to turn and a hand to hold a sword).
        public bool Modelled => model;

        // R1185: a stance given limb by limb (SwordFigure): how tall it is pressed, each arm turned about its shoulder and each leg
        // about its hip (degrees, + back) from where the model holds them. Where the figure stands is the caller's (Root).
        public void Limbs(float tall, Quaternion leftArm, Quaternion rightArm, float leftLeg, float rightLeg)
        {
            float wide = 1f / Mathf.Sqrt(Mathf.Max(.2f, tall));
            rig.localPosition = Vector3.zero;
            rig.localRotation = Quaternion.identity;
            rig.localScale = new Vector3(wide, tall, wide);
            if (!model) return;
            var r = rig.rotation;
            for (int i = 0; i < 2; i++)
            {
                var turn = i == 0 ? leftArm : rightArm;
                arms[i].rotation = r * turn * armRest[i];
                arms[i].position = rig.TransformPoint(shoulder[i] + turn * (armAt[i] - shoulder[i]));
                legs[i].rotation = r * Quaternion.AngleAxis(i == 0 ? leftLeg : rightLeg, Vector3.right) * legRest[i];
            }
        }

        // R543: a pawn as it looks in a Pawn Rush match: the pawn's mesh weighted again for Pawn Rush
        // (Resources/PieceModels/PawnRush/Pawn, as RagdollPawn.ShowPawnRushPawnMesh). Its material stays the figure's:
        // since JY 11-12 the match (SteamPawnRushLink) dresses the teams in the white pawn and the black set's pawn, as
        // BuildModel does; the cream and dark slate tints it copied from the match before are gone with it.
        public void WearPawnRushLook()
        {
            if (!model || Kind != PieceKind.Pawn) return;
            var prefab = Resources.Load<GameObject>("PieceModels/PawnRush/Pawn");
            var look = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            foreach (var skin in Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (look != null && look.sharedMesh != null && skin.sharedMesh != null
                    && look.sharedMesh.bindposes.Length == skin.sharedMesh.bindposes.Length)
                {
                    bool on = skin.enabled;
                    skin.enabled = false;
                    skin.sharedMesh = look.sharedMesh;
                    skin.enabled = on;
                }
            }
        }

        static LastSceneFigure BuildFigure(PieceKind kind, int team, Transform parent)
        {
            int t = team == 1 ? 1 : 0;
            Material body = LastSceneArt.Lit(BodyColor[t], .5f), trim = LastSceneArt.Lit(TrimColor[t], .45f);
            Material shoe = LastSceneArt.Lit(Shoe, .55f), gold = LastSceneArt.Lit(Gold, .7f, .7f);
            var root = new GameObject(kind + (t == 0 ? " (white)" : " (black)"));
            root.transform.SetParent(parent, false);
            var rig = LastSceneArt.Group(root.transform, "Body", Vector3.zero).transform;

            var legs = new Transform[2];
            for (int s = -1, i = 0; s <= 1; s += 2, i++)
            {
                legs[i] = LastSceneArt.Group(rig, "Leg", new Vector3(s * .17f, .44f, 0)).transform;
                LastSceneArt.Part(legs[i], "Shin", LastSceneArt.Cylinder(.085f, .095f, .3f, 14), shoe, new Vector3(0, -.16f, 0));
                LastSceneArt.Part(legs[i], "Shoe", LastSceneArt.Sphere(), shoe, new Vector3(0, -.36f, .05f), null, new Vector3(.3f, .18f, .42f));
            }

            var profile = kind == PieceKind.Rook ? RookBody : kind == PieceKind.Bishop ? BishopBody : PawnBody;
            string bodyKey = kind == PieceKind.Rook ? "rook" : kind == PieceKind.Bishop ? "bishop" : "pawn";
            LastSceneArt.Part(rig, "Body", LastSceneArt.Lathe("figure " + bodyKey, Concat(Skirt, profile), 28), body, Vector3.zero);

            float shoulderY = .9f, shoulderX = .34f, emblemY = .74f, emblemZ = .42f;
            GameObject crown = null;
            switch (kind)
            {
                case PieceKind.Rook:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2 + Mathf.PI / 6;
                        LastSceneArt.Part(rig, "Merlon", LastSceneArt.RoundedBox(new Vector3(.24f, .22f, .17f), .05f, 3), body,
                                          new Vector3(Mathf.Sin(a) * .45f, 1.6f, Mathf.Cos(a) * .45f), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
                    }
                    LastSceneArt.Part(rig, "Band", LastSceneArt.Cylinder(.445f, .445f, .05f, 28), trim, new Vector3(0, 1.02f, 0), null, null, false);
                    Face(rig, new Vector3(0, 1.16f, 0), .425f, true, t, 1f);
                    shoulderY = .98f; shoulderX = .42f; emblemY = .86f; emblemZ = .44f;
                    break;
                case PieceKind.Bishop:
                    LastSceneArt.Part(rig, "Collar", LastSceneArt.Cylinder(.34f, .34f, .08f), trim, new Vector3(0, 1.02f, 0));
                    LastSceneArt.Part(rig, "Mitre", LastSceneArt.Lathe("figure mitre", Mitre, 28), body, Vector3.zero);
                    LastSceneArt.Part(rig, "Knob", LastSceneArt.Sphere(.085f, 14, 10), body, new Vector3(0, 1.95f, 0));
                    LastSceneArt.Part(rig, "Slit", PieceFigure.Cube(), LastSceneArt.Lit(t == 0 ? 0x6B5446 : 0x1E1C24, .2f),
                                      new Vector3(.12f, 1.68f, .2f), Quaternion.Euler(0, 28f, 35f), new Vector3(.05f, .3f, .14f), false);
                    Face(rig, new Vector3(0, 1.32f, 0), .375f, false, t, .95f);
                    break;
                case PieceKind.Knight:
                    LastSceneArt.Part(rig, "Collar", LastSceneArt.Cylinder(.34f, .34f, .08f), trim, new Vector3(0, 1.1f, 0));
                    var head = LastSceneArt.Group(rig, "Head", new Vector3(0, .06f, 0), Quaternion.Euler(0, -90f, 0)).transform;
                    LastSceneArt.Part(head, "Horse", LastSceneArt.Prism("horse", Horse, .38f), body, new Vector3(.04f, 1.1f, 0));
                    LastSceneArt.Part(head, "Mane", LastSceneArt.RoundedBox(new Vector3(.12f, .62f, .2f), .04f, 3), LastSceneArt.Lit(t == 0 ? 0xD2A884 : 0x5E4638, .25f),
                                      new Vector3(-.28f, 1.62f, 0), Quaternion.Euler(0, 0, -16f));
                    Material eye = LastSceneArt.Lit(Eye, .85f), shine = LastSceneArt.Blended("shine", null, Color.white);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Decal(head, "Eye", eye, new Vector3(.19f, 1.84f, s * .25f), Quaternion.LookRotation(new Vector3(.35f, 0, s)), new Vector3(.15f, .21f, .07f));
                        Decal(head, "Shine", shine, new Vector3(.22f, 1.89f, s * .285f), Quaternion.identity, Vector3.one * .05f);
                        Decal(head, "Nostril", eye, new Vector3(.55f, 1.57f, s * .1f), Quaternion.identity, Vector3.one * .06f);
                    }
                    break;
                default:
                    LastSceneArt.Part(rig, "Collar", LastSceneArt.Cylinder(.36f, .36f, .09f), trim, new Vector3(0, 1.1f, 0));
                    float r = kind == PieceKind.Pawn ? .38f : .37f, headY = kind == PieceKind.Pawn ? 1.47f : 1.45f;
                    LastSceneArt.Part(rig, "Head", LastSceneArt.Sphere(r, 28, 20), body, new Vector3(0, headY, 0));
                    Face(rig, new Vector3(0, headY, 0), r, false, t, 1f);
                    if (kind == PieceKind.Queen)
                    {
                        LastSceneArt.Part(rig, "Coronet", LastSceneArt.Cylinder(.31f, .27f, .17f), gold, new Vector3(0, headY + .38f, 0));
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i / 8f * Mathf.PI * 2;
                            LastSceneArt.Part(rig, "Pearl", LastSceneArt.Sphere(.05f, 10, 8), gold, new Vector3(Mathf.Sin(a) * .29f, headY + .49f, Mathf.Cos(a) * .29f));
                        }
                        LastSceneArt.Part(rig, "Top Pearl", LastSceneArt.Sphere(.085f, 14, 10), gold, new Vector3(0, headY + .52f, 0));
                    }
                    else if (kind == PieceKind.King)
                    {
                        crown = LastSceneArt.Group(rig, "Crown", new Vector3(0, headY + .38f, 0));
                        KingCrown(crown.transform);
                    }
                    break;
            }

            LastSceneArt.Part(rig, "Emblem", LastSceneArt.Prism("crown", LastSceneArt.CrownOutline, .2f),
                              LastSceneArt.Lit(EmblemColor[t], .6f, t == 1 ? .6f : .1f), new Vector3(0, emblemY, emblemZ), Quaternion.Euler(-6f, 0, 0), Vector3.one * .26f, false);

            var arms = new Transform[2];
            for (int s = -1, i = 0; s <= 1; s += 2, i++)
            {
                arms[i] = LastSceneArt.Group(rig, "Arm", new Vector3(s * shoulderX, shoulderY, 0)).transform;
                LastSceneArt.Part(arms[i], "Sleeve", LastSceneArt.Cylinder(.08f, .085f, .28f, 14), body, new Vector3(s * .14f, 0, 0), Quaternion.Euler(0, 0, 90f));
                LastSceneArt.Part(arms[i], "Mitten", LastSceneArt.Sphere(.145f, 16, 12), shoe, new Vector3(s * .32f, 0, .02f));
            }
            return new LastSceneFigure(root, kind, t, rig, arms, legs, crown);
        }

        // A band and a cross in gold: the king's crown (also the one that flies off).
        public static void KingCrown(Transform parent)
        {
            var gold = LastSceneArt.Lit(Gold, .7f, .7f);
            LastSceneArt.Part(parent, "Band", LastSceneArt.Cylinder(.27f, .3f, .14f), gold, Vector3.zero);
            LastSceneArt.Part(parent, "Cross", PieceFigure.Cube(), gold, new Vector3(0, .22f, 0), null, new Vector3(.1f, .36f, .1f));
            LastSceneArt.Part(parent, "Cross Bar", PieceFigure.Cube(), gold, new Vector3(0, .27f, 0), null, new Vector3(.28f, .1f, .1f));
        }

        // Stand here, facing `lookAt` (usually the camera).
        public void Place(Vector3 position, Vector3 lookAt)
        {
            spot = position;
            spotYaw = Mathf.Atan2(lookAt.x - position.x, lookAt.z - position.z);
            Pose(default);
        }

        public void Pose(in FigurePose p)
        {
            float yaw = spotYaw + p.Yaw;
            float x = spot.x + p.Dx, y = spot.y + p.Jump, z = spot.z - p.Dz;
            // Lying on its side or back, the body's half width keeps it on the floor.
            y += .5f * Mathf.Sin(Mathf.Min(Mathf.PI / 2, Mathf.Max(Mathf.Abs(p.Tip), Mathf.Abs(p.Pitch))));
            if (p.Flip != 0)
            {
                // Somersault round the middle of the body, not the feet.
                const float c = .95f;
                float oz = -c * Mathf.Sin(p.Flip);
                y += c - c * Mathf.Cos(p.Flip);
                x += oz * Mathf.Sin(yaw);
                z += oz * Mathf.Cos(yaw);
            }
            Root.transform.localPosition = new Vector3(x, y, z);
            // Facing the camera a figure's left is screen right, so a tip is mirrored
            // to keep the samples' "positive tips to screen left".
            Root.transform.localRotation = Quaternion.Euler((p.Pitch + p.Flip) * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, -p.Tip * Mathf.Rad2Deg);
            float squash = p.Squash + p.Sit * .2f;
            rig.localPosition = new Vector3(0, -p.Sit * .12f, 0);
            rig.localRotation = Quaternion.Euler((p.Lean - p.Sit * .35f) * Mathf.Rad2Deg, 0, 0);
            rig.localScale = new Vector3(1 + squash * .5f, 1 - squash, 1 + squash * .5f);
            float left = p.ArmLeft ?? p.Arm, right = p.ArmRight ?? p.Arm;
            if (model)
            {
                // Raise each arm about the body's forward axis (the left arm is on -X) and swing the legs about
                // its side axis, from where the model holds them.
                var r = rig.rotation;
                for (int i = 0; i < 2; i++)
                {
                    float lift = Mathf.Clamp(((i == 0 ? left : right) - ModelArmRest) * ModelArmGain, -ModelArmDown, ModelArmUp);
                    var turn = Quaternion.AngleAxis((i == 0 ? p.ArmSwing : -p.ArmSwing) * Mathf.Rad2Deg, Vector3.left)
                             * Quaternion.AngleAxis((i == 0 ? -lift : lift) * Mathf.Rad2Deg, Vector3.forward);
                    arms[i].rotation = r * turn * armRest[i];
                    arms[i].position = rig.TransformPoint(shoulder[i] + turn * (armAt[i] - shoulder[i]));
                }
                legs[0].rotation = r * Quaternion.AngleAxis(p.Leg * Mathf.Rad2Deg, Vector3.right) * legRest[0];
                legs[1].rotation = r * Quaternion.AngleAxis(-p.Leg * Mathf.Rad2Deg, Vector3.right) * legRest[1];
                return;
            }
            arms[0].localRotation = Quaternion.Euler(-p.ArmSwing * Mathf.Rad2Deg, 0, -left * Mathf.Rad2Deg);
            arms[1].localRotation = Quaternion.Euler(p.ArmSwing * Mathf.Rad2Deg, 0, right * Mathf.Rad2Deg);
            legs[0].localRotation = Quaternion.Euler(p.Leg * Mathf.Rad2Deg, 0, 0);
            legs[1].localRotation = Quaternion.Euler(-p.Leg * Mathf.Rad2Deg, 0, 0);
        }

        // Two eyes with a shine and two blush discs on a round (or cylindrical) head.
        static void Face(Transform rig, Vector3 center, float r, bool cylinder, int team, float size)
        {
            Material eye = LastSceneArt.Lit(Eye, .85f), shine = LastSceneArt.Blended("shine", null, Color.white), blush = LastSceneArt.Lit(BlushColor[team], .25f);
            for (int s = -1; s <= 1; s += 2)
            {
                float ex = .135f * size;
                Vector3 n, p;
                if (cylinder)
                {
                    float z = Mathf.Sqrt(Mathf.Max(0, r * r - ex * ex));
                    p = center + new Vector3(s * ex, 0, z);
                    n = new Vector3(s * ex, 0, z).normalized;
                }
                else
                {
                    n = new Vector3(s * ex / r, 0, 1).normalized;
                    p = center + n * r * .985f;
                }
                Decal(rig, "Eye", eye, p, Quaternion.LookRotation(n), new Vector3(.12f, .17f, .06f) * size);
                Decal(rig, "Shine", shine, p + new Vector3(s * .008f + .018f * size, .04f * size, .03f), Quaternion.identity, Vector3.one * .042f * size);
                float bx = .24f * size, by = -.1f * size;
                Vector3 bn, bp;
                if (cylinder)
                {
                    float z = Mathf.Sqrt(Mathf.Max(0, r * r - bx * bx));
                    bp = center + new Vector3(s * bx, by, z + .003f);
                    bn = new Vector3(s * bx, 0, z).normalized;
                }
                else
                {
                    bn = new Vector3(s * bx / r, by / r, 1).normalized;
                    bp = center + bn * r * 1.003f;
                }
                Decal(rig, "Blush", blush, bp, Quaternion.LookRotation(bn), new Vector3(.16f, .1f, .02f) * size);
            }
        }

        static void Decal(Transform parent, string name, Material material, Vector3 position, Quaternion rotation, Vector3 scale) =>
            LastSceneArt.Part(parent, name, LastSceneArt.Sphere(.5f, 18, 12), material, position, rotation, scale, false);

        static Vector2[] Concat(Vector2[] a, Vector2[] b)
        {
            var all = new Vector2[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }
    }
}
