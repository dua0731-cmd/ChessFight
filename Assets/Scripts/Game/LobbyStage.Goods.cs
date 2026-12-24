using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1135: what 도전과제 and 꾸미기 show stands on the page's stand as the game itself draws it (CourtTheatre), never a painted
    // picture: a sword skin in the right hand of the piece it belongs to, a ride with the pawn that rides it in the yard, a spray on a
    // framed slab of stone, a piece doing its emote over and over. `plain` puts the piece's own sword back in its hand (기본 모습 보기). A drag
    // turns what stands there; let go, it turns back. On 크게 보기 a sword and a ride stand alone (LobbyStage.Look.cs).
    public sealed partial class LobbyStage
    {
        const float GoodRest = .7f, GoodPop = .3f;
        const float RidersScale = .874f;   // the menu's pawn as big as a pawn in the game, its ride at the game's size
        const float AloneLong = 2.3f, AloneOver = .12f;   // every sword alone as long as this, so far over the stand
        const float SlabSize = 1.6f, ActorTall = 1.95f;

        ICourtGood good;
        ResourceRequest goodLoading;
        int goodItem = -1, goodKind = -1;
        bool goodPlain, goodHeld = true, goodMade;
        float goodSince, goodLong = 1f, goodLow;   // a sword's length, and how much of it is under the hand
        float goodMiddle = 1f;                     // how high its middle is over the stand (the stand's metres)
        GameObject goodSlab;
        Material goodStamp;
        readonly List<Renderer> goodParts = new List<Renderer>();

        bool GoodUp => goodItem >= 0 && standAt != null && standBody != null;
        PieceKind Bearer => goodKind == CourtInventory.Blade ? CourtInventory.Fighter(goodItem) : PieceKind.Pawn;
        Transform SwordUp => good != null ? good.Root : ownSword != null ? ownSword.transform : null;

        /// <summary>One of 꾸미기's things on the page's stand (-1: the stand empty). `near`: on 크게 보기, there a sword and a ride
        /// alone unless `held`.</summary>
        public void ShowGood(int item, bool plain, Func<Vector3> stand, bool near = false, bool held = true)
        {
            if (view == null || CourtTheatre.Create == null) { Showcase(true, null, 0); return; }
            PartyAway(true);
            int kind = CourtInventory.Kind(item);
            if (kind < 0) { EndGood(); DropFigure(); Stand(null); return; }
            bool alike = held == goodHeld || kind == CourtInventory.Spray || kind == CourtInventory.Emote;
            bool same = standAt != null && item == goodItem && plain == goodPlain && alike;
            LookFrom(near, !same);
            goodHeld = held;
            if (same) { standAt = stand; Measure(); return; }
            EndGood();
            DropFigure();
            goodItem = item;
            goodPlain = plain;
            goodKind = kind;
            goodSince = Time.unscaledTime;
            showcaseYaw = 0f;
            Stand(stand);
            Measure();
            HoldStand();
            string source = kind == CourtInventory.Blade && plain ? OwnSwords + Bearer : CourtTheatre.Source != null ? CourtTheatre.Source(item) : "";
            goodLoading = string.IsNullOrEmpty(source) ? null : Resources.LoadAsync<GameObject>(source);
            if (goodLoading == null || goodLoading.isDone) MakeGood();
        }

        void EndGood()
        {
            if (goodItem >= 0) DropFigure();   // its bearer or rider
            if (ownSword != null) Destroy(ownSword);
            ownSword = null;
            armLoading = null;
            goodItem = goodKind = -1;
            goodLoading = null;
            goodMade = false;
            good?.Dispose();
            good = null;
            if (goodSlab != null) Destroy(goodSlab);
            if (goodStamp != null) Destroy(goodStamp);
            goodSlab = null;
            goodStamp = null;
            if (standFloor != null) standFloor.SetActive(false);
        }

        // An emote's wall or target waits under the floor until it comes up, which a map's floor hides. Here a floor nobody sees does,
        // level with the stand's top: only depth (Resources/Lobby/StandFloor.shader), drawn after the stand and before what stands on it.
        const int FloorQueue = 1950;
        GameObject standFloor;
        Material floorSheet;
        readonly List<Material> standOwn = new List<Material>();

        void LayFloor()
        {
            var shader = Resources.Load<Shader>("Lobby/StandFloor");
            if (shader == null) return;
            foreach (var r in standBody.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Shade") continue;   // it lies on the stand
                var early = new Material(r.sharedMaterial) { renderQueue = FloorQueue - 5 };
                standOwn.Add(early);
                r.sharedMaterial = early;
            }
            floorSheet = new Material(shader) { name = "Stand floor", renderQueue = FloorQueue };
            standOwn.Add(floorSheet);
            // before the camera only so that it is drawn: the shader lays it over the screen
            standFloor = LastSceneArt.Part(view.transform, "Stand Floor", LastSceneArt.Panel(1f, 1f), floorSheet, new Vector3(0f, 0f, 5f), null, Vector3.one * 4f, false);
            standFloor.layer = MirrorLayer;
            standFloor.SetActive(false);
        }

        // On the page the eye is hardly over the stand or a little under it: there the floor leans towards the eye, as much as it takes to
        // be seen from above. Seen from well under it, it would hide what stands on it.
        void TickFloor()
        {
            if (standFloor == null) return;
            var up = standBody.transform.up;
            var eye = (view.transform.position - standBody.transform.position).normalized;
            float over = Vector3.Dot(up, eye);
            bool on = goodKind == CourtInventory.Emote && over > -.06f;
            if (over < .02f) up = (up + eye * (.02f - over)).normalized;
            float level = Vector3.Dot(up, standBody.transform.position) - .002f * standSize;
            if (on) floorSheet.SetVector("_Floor", new Vector4(up.x, up.y, up.z, -level));
            if (standFloor.activeSelf != on) standFloor.SetActive(on);
        }

        void DisposeGoods()
        {
            foreach (var m in standOwn) if (m != null) Destroy(m);
            standOwn.Clear();
            if (standFloor != null) Destroy(standFloor);
        }

        void MakeGood()
        {
            goodMade = true;
            goodLoading = null;
            goodSince = Time.unscaledTime;
            var ground = transform.TransformPoint(standSpot);
            switch (goodKind)
            {
                case CourtInventory.Blade:
                    showcaseKind = Bearer;
                    showcaseTeam = 0;
                    if (goodPlain) ownSword = OwnSword(showcaseKind, 0);
                    else good = CourtTheatre.Create(goodItem, transform, ground, Vector3.forward);
                    if (goodHeld)
                    {
                        StandFigure("Sword Bearer");
                        Grow(SwordUp);
                    }
                    break;
                case CourtInventory.Ride:
                    good = CourtTheatre.Create(goodItem, transform, ground, Vector3.forward);
                    if (!goodHeld) break;
                    showcaseKind = PieceKind.Pawn;
                    showcaseTeam = 0;
                    StandFigure("Rider");
                    standPiece = RidersScale;
                    break;
                case CourtInventory.Spray:
                    goodSlab = LastSceneArt.Group(transform, "Spray Slab", Vector3.zero);
                    // walnut round pale stone, a gold line between them; the same from behind
                    var middle = new Vector3(0f, SlabSize / 2f, 0f);
                    LastSceneArt.Part(goodSlab.transform, "Frame", Slab(0, SlabSize, .12f, .026f), MenuArt.Wood(MenuArt.DarkWood, .6f, new Vector2(2f, 1f)), middle);
                    LastSceneArt.Part(goodSlab.transform, "Line", Slab(1, SlabSize - .17f, .138f, .008f), MenuArt.BrassMetal(), middle);
                    LastSceneArt.Part(goodSlab.transform, "Stone", Slab(2, SlabSize - .20f, .15f, .014f), LastSceneArt.Lit(0xD6C9B2, .2f), middle);
                    var stamp = Shader.Find("ChessFight/CourtStamp");
                    if (stamp == null) stamp = Resources.Load<Shader>("CourtUI/Stamp");
                    if (stamp != null)
                    {
                        goodStamp = new Material(stamp) { name = "Spray shown", mainTexture = CourtCloset.SprayPicture(goodItem) };
                        // on both its faces: it goes all the way round on 크게 보기
                        for (int side = 0; side < 2; side++)
                            LastSceneArt.Part(goodSlab.transform, "Spray", LastSceneArt.Panel(SlabSize * .8f, SlabSize * .8f), goodStamp, new Vector3(0f, SlabSize / 2f, side == 0 ? .079f : -.079f),
                                              Quaternion.Euler(0f, side == 0 ? 180f : 0f, 0f), null, false);
                    }
                    PartyLook(goodSlab);
                    break;
                default:
                    good = CourtTheatre.Create(goodItem, transform, ground, Vector3.forward);
                    LookOf(good.Root);
                    break;
            }
            if (good != null && goodKind != CourtInventory.Emote) PartyLook(good.Root.gameObject);
            var sword = goodKind == CourtInventory.Blade ? SwordUp : null;
            if (sword != null)
            {
                goodLow = -SwordEnd(sword, false);
                goodLong = Mathf.Max(.2f, SwordEnd(sword, true) + goodLow);
            }
            Measure();
        }

        static readonly Mesh[] slabs = new Mesh[3];

        // A square slab with flat faces and small round edges.
        static Mesh Slab(int which, float size, float thick, float edge)
        {
            if (slabs[which] != null) return slabs[which];
            var half = new Vector3(size / 2f, size / 2f, thick / 2f);
            var inner = half - Vector3.one * edge;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var corners = new List<int>();
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3, start = points.Count;
                    float[] us = Steps(half[u], inner[u]), vs = Steps(half[v], inner[v]);
                    foreach (float a in us)
                        foreach (float b in vs)
                        {
                            var p = Vector3.zero;
                            p[axis] = half[axis] * side;
                            p[u] = a;
                            p[v] = b;
                            var core = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                            var way = (p - core).normalized;
                            points.Add(core + way * edge);
                            normals.Add(way);
                            uvs.Add(new Vector2(a / size + .5f, b / size + .5f));
                        }
                    for (int i = 0; i + 1 < us.Length; i++)
                        for (int j = 0; j + 1 < vs.Length; j++)
                        {
                            int a = start + i * vs.Length + j, b = a + 1, c = a + vs.Length, d = c + 1;
                            if (side > 0) corners.AddRange(new[] { a, c, d, a, d, b });
                            else corners.AddRange(new[] { a, d, c, a, b, d });
                        }
                }
            var mesh = new Mesh { name = "Slab " + which, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateTangents();
            return slabs[which] = mesh;

            // over a face: its flat part, then half way round the edge
            float[] Steps(float whole, float flat) => new[] { -whole, -flat - (whole - flat) * .414f, -flat, flat, flat + (whole - flat) * .414f, whole };
        }

        // Where its middle is, which it is tipped about, and how wide a stand it needs.
        void Measure()
        {
            goodMiddle = goodKind == CourtInventory.Blade ? goodHeld ? StoodTall(Bearer) / 2f : AloneOver + AloneLong / 2f
                : goodKind == CourtInventory.Ride ? goodHeld ? 1.05f : RideTall(goodItem) / 2f
                : goodKind == CourtInventory.Spray ? SlabSize / 2f : ActorTall / 2f;
            standDiscTo = goodKind == CourtInventory.Blade && !goodHeld ? .62f : goodKind == CourtInventory.Ride ? 1.2f : 1f;
        }

        // The party's light and the page's camera for what an emote is made of, its props and effects that come and go too.
        void LookOf(Transform root)
        {
            root.GetComponentsInChildren(true, goodParts);
            foreach (var r in goodParts)
            {
                if (r.gameObject.layer != MirrorLayer) r.gameObject.layer = MirrorLayer;
                if (r.renderingLayerMask != PartyLayer) r.renderingLayerMask = PartyLayer;
            }
        }

        void TickGood(float t, float dt)
        {
            // R1164: an emote is heard and the music is off, also while it loads or rests between two rounds; not under a loading
            // screen, nor under the settings, where the music's volume is set.
            bool aloud = goodKind == CourtInventory.Emote && !LoadingScreenView.Showing && !SettingsWindow.IsOpen;
            if (aloud) MusicDuck.HoldForEmote();
            if (!goodMade)
            {
                if (goodLoading != null && !goodLoading.isDone) return;
                MakeGood();
                HoldStand();
            }
            if (t >= showcaseHeldUntil) showcaseYaw = Mathf.Lerp(showcaseYaw, 0f, 1f - Mathf.Exp(-dt * 3f));
            float age = t - goodSince, breath = Mathf.Sin(t * 1.9f);
            // it lands on the stand: a little small and high at first
            float pop = GameSettings.ReduceShake ? 1f : Mathf.Clamp01(age / GoodPop), into = 1f - (1f - pop) * (1f - pop);
            float up = .16f * (1f - into) * standSize, grown = Mathf.Lerp(.9f, 1f, into);
            var foot = transform.TransformPoint(standSpot + Vector3.up * up);
            var face = view.transform.position - foot;
            face.y = 0f;
            // the way it is turned, from facing the camera: by hand or by itself on 크게 보기, else a little to and fro
            float turn = lookNear ? nearYaw : showcaseYaw * Mathf.Rad2Deg;
            var ahead = Quaternion.LookRotation(face) * Quaternion.Euler(0f, turn, 0f);
            switch (goodKind)
            {
                case CourtInventory.Blade:
                {
                    if (!goodHeld) { Afloat(SwordUp, foot, ahead, grown, t); break; }
                    if (showcase == null) return;
                    // the sword arm goes up as it lands, and stays there
                    float draw = GameSettings.ReduceShake ? 1f : Smooth(Mathf.Clamp01((age - .05f) / .42f));
                    showcase.Pose(new FigurePose
                    {
                        Yaw = turn * Mathf.Deg2Rad + (lookNear ? 0f : .2f * Mathf.Sin(t * .55f)), Jump = up / Mathf.Max(.01f, standSize), Squash = -.011f * breath - .05f * (1f - into),
                        ArmLeft = ArmDown + .16f + .05f * breath, ArmRight = Mathf.Lerp(ArmDown, .42f, draw) + .04f * breath
                    });
                    HoldSword(SwordUp, draw, t);
                    break;
                }
                case CourtInventory.Ride:
                {
                    if (good == null) return;
                    bool afloat = goodItem == 5;
                    float bob = afloat ? .05f * Mathf.Sin(t * 1.7f) : goodHeld ? .012f * Mathf.Abs(Mathf.Sin(t * 5.2f)) : 0f;
                    var tilt = Quaternion.Euler(afloat ? 2.5f * Mathf.Sin(t * 1.7f + .8f) : 0f, 0f, afloat ? 3f * Mathf.Sin(t * 1.3f) : goodHeld ? .6f * Mathf.Sin(t * 10.4f) : 0f);
                    if (!lookNear) ahead *= Quaternion.Euler(0f, RideTurn * (goodItem == 8 ? -1f : 1f) + 9f * Mathf.Sin(t * .5f), 0f);
                    var way = ahead * tilt;
                    float k = RideSize * standSize * grown;
                    good.Root.SetPositionAndRotation(foot + Vector3.up * (((afloat ? .97f : .88f) + bob) * k), way);
                    good.Root.localScale = Vector3.one * k;
                    if (showcase == null) break;
                    float tall = RidersScale * k;
                    showcase.Root.transform.localScale = Vector3.one * tall;
                    var local = transform.InverseTransformPoint(good.Root.TransformPoint(new Vector3(0f, RiderHeight, 0f))) - Vector3.up * (showcase.HipHeight * tall);
                    showcase.Place(local, local + transform.InverseTransformDirection(way * Vector3.forward));
                    showcase.Pose(new FigurePose { Lean = .05f, Squash = -.01f * breath, Arm = -.1f + .05f * breath, ArmSwing = 0f, Tip = -.02f * Mathf.Sin(t * 1.3f) });
                    showcase.Astride();
                    break;
                }
                case CourtInventory.Spray:
                {
                    if (goodSlab == null) return;
                    goodSlab.transform.SetPositionAndRotation(foot, ahead * Quaternion.Euler(lookNear ? 0f : -9f, lookNear ? 0f : 7f * Mathf.Sin(t * .6f), 0f));
                    goodSlab.transform.localScale = Vector3.one * (standSize * grown);
                    if (goodStamp != null) goodStamp.SetFloat("_Opacity", GameSettings.ReduceShake ? 1f : Mathf.Clamp01((age - .1f) / .25f));
                    break;
                }
                default:
                {
                    if (good == null || good.Length <= 0f) return;
                    good.Root.SetPositionAndRotation(foot, ahead);
                    good.Root.localScale = Vector3.one * (ActorTall / good.Tall * standSize);
                    break;
                }
            }
            if (lookNear) TipAll(foot);
            TickFloor();
            if (goodKind != CourtInventory.Emote || good == null) return;
            good.Aloud = aloud;
            good.Pose(good.Loops ? age : Mathf.Min(Mathf.Repeat(age, good.Length + GoodRest), good.Length - .02f), view);
            LookOf(good.Root);
        }

        // A sword by itself, upright over the stand.
        void Afloat(Transform sword, Vector3 foot, Quaternion way, float grown, float t)
        {
            if (sword == null) return;
            float k = AloneLong / goodLong * standSize * grown;
            float bob = GameSettings.ReduceShake ? 0f : .016f * Mathf.Sin(t * 1.3f);
            sword.SetPositionAndRotation(foot + Vector3.up * ((AloneOver + bob) * standSize + goodLow * k), way);
            sword.localScale = Vector3.one * k;
        }

        // ---------- a sword in the right hand ----------

        const string OwnSwords = "SwordFightSwords/";
        GameObject ownSword;

        // The sword a piece fights with, in its team's steel, as big and held where it is in a match. Null for the pawn, which plays no
        // Sword Fight.
        GameObject OwnSword(PieceKind kind, int team)
        {
            var prefab = kind == PieceKind.Pawn ? null : Resources.Load<GameObject>(OwnSwords + kind);
            if (prefab == null) return null;
            var root = LastSceneArt.Group(transform, "Own Sword", Vector3.zero);
            var sword = SwordSkins.Stand(prefab, root.transform, kind, -1);
            var steel = Resources.Load<Material>(OwnSwords + "Team/" + kind + (team == 1 ? "_Black" : "_White"));
            if (steel != null) foreach (var r in sword.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = steel;
            PartyLook(root);
            return root;
        }

        // A sword skin the same way, in its own colours whatever the team, as in a match.
        GameObject SkinSword(GameObject model, PieceKind kind, int skin)
        {
            var root = LastSceneArt.Group(transform, "Skin Sword", Vector3.zero);
            SwordSkins.Stand(model, root.transform, kind, skin);
            PartyLook(root);
            return root;
        }

        // How far a sword reaches over the hand, or (down) under it, at its size in a match.
        static float SwordEnd(Transform sword, bool top)
        {
            var shape = sword.GetComponentInChildren<MeshFilter>();
            if (shape == null || shape.sharedMesh == null) return top ? 1f : -.1f;
            var box = shape.sharedMesh.bounds;
            return sword.InverseTransformPoint(shape.transform.TransformPoint(new Vector3(0f, top ? box.max.y : box.min.y, 0f))).y;
        }

        static float SwordOver(Transform sword) => SwordEnd(sword, true);

        // In the figure's right hand: `draw` 0 it points away low, 1 it stands up and out from the hand, its flat side to the front.
        void HoldSword(Transform sword, float draw, float t)
        {
            if (sword == null || showcase?.Hand(1) == null) return;
            float k = standFigure / MatchTall(showcaseKind) * standSize;
            var body = showcase.Facing;
            var along = body * Vector3.Lerp(new Vector3(.9f, -.2f, .5f), new Vector3(.32f + .02f * Mathf.Sin(t * 1.1f), .94f, .12f), draw).normalized;
            sword.SetPositionAndRotation(showcase.Mitten, Quaternion.LookRotation(Vector3.ProjectOnPlane(body * Vector3.forward, along), along));
            sword.localScale = Vector3.one * k;
        }

        // A ride's half turn, how big it stands, and the rider's hips over its axle (YardRide).
        public static float RideTurn = 36f, RideSize = 1.05f, RiderHeight = .19f;

        /// <summary>How tall a ride by itself stands (the stand's metres, measured).</summary>
        public static float RideTall(int item) => item == 8 ? 1.3f : 2.05f;
    }
}
