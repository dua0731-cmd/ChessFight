using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // One spot in the lobby lineup: a party member, a party bot, or an empty
    // spot offered for inviting a friend.
    public struct LineupEntry
    {
        public ulong Id;        // 0 for an invite spot
        public string Name;
        public string Tag;      // the small line under the name: "파티장 · 2/6", "대기 중"
        public bool Leader, Me, Bot, Invite;
    }

    // The lobby's 3D backdrop (design C revised, 2026-10-03): the party on a big
    // maple and walnut chessboard in a mahogany frame with brass trim, raised on a
    // dark wooden stage whose top edge glows; lamps on two pillars and warm beams.
    // (The sign wall behind and the scrolling sign on the stage's face were taken
    // out on 2026-10-03: the HUD covered them.) Numbers are the design sample's
    // (MenuArt.Web: +Z towards the camera there).
    //
    // Display only. Nothing here moves by input or by the network; the pieces bob
    // in place. Everyone stands as a pawn, the piece every match starts as, in the
    // match's own model (R148; me bigger, in front), bots are charcoal pawns, and
    // an empty spot is a turning brass ring for the HUD's "+ 친구 초대".
    public sealed partial class LobbyStage : MonoBehaviour
    {
        public const int Spots = 6;
        const float StageSize = 10.8f, BaseHeight = .9f, FrameHeight = .34f, BoardSize = 9.6f;
        // R545: in the kingdom hall the stage is smaller and low, as in 승규's reference picture
        // (the board read big and thick next to the hall): the board, the spots and the pawns
        // at 0.75, the stage 0.4 m high instead of 1.2 m.
        const float HallStageScale = .75f, HallBaseHeight = .26f, HallFrameHeight = .14f;
        // This build's stage (Build sets them). Static, as the HUD hangs the nameplates from SpotPosition.
        static float stageScale = 1f, stageBase = BaseHeight, stageFrame = FrameHeight;
        static float Top => stageBase + stageFrame + .005f;
        const float MeScale = 1.3f, MemberScale = 1.15f;
        const float InviteHeight = 1.15f;   // the "+" ring, above the brass ring

        // R581 (승규 "플레이 기물을 왼쪽 친구 초대에 넣어주고 친구 초대는 오른쪽에 1개만 있게 해주고 친구 1명이 추가 되면
        // 계속 오른쪽에서 이어 갈 수 있게 해"): spot 0, the local player, stands on the left of the front row; the party
        // goes on to the right of it, then the back row from the left, so the one invite spot is always the next one
        // to the right. Sample coordinates (x, z).
        static readonly Vector2[] Places =
            { new Vector2(-2.4f, .5f), new Vector2(0, .5f), new Vector2(2.4f, .5f), new Vector2(-1.2f, -1.5f), new Vector2(1.2f, -1.5f), new Vector2(3.6f, -1.5f) };

        Camera view;
        readonly GameObject[] bodies = new GameObject[Spots];
        readonly LastSceneFigure[] figures = new LastSceneFigure[Spots];
        readonly LineupEntry[] shown = new LineupEntry[Spots];
        readonly List<Transform> beams = new List<Transform>();
        readonly List<Material> beamMaterials = new List<Material>();

        public Camera View => view;

        // Where the player's own pawn stands on screen (its chest), as a fraction
        // of the screen from the top left: the scene transition opens there (R84).
        public Vector2 SelfOnScreen()
        {
            const float chest = .95f;
            var middle = new Vector2(.5f, .62f);
            if (view == null || Screen.width <= 0 || Screen.height <= 0) return middle;
            var at = view.WorldToScreenPoint(SpotPosition(0) + Vector3.up * ((hallStage ? 1.3f : chest) * stageScale));
            if (at.z <= 0) return middle;
            return new Vector2(at.x / Screen.width, 1f - at.y / Screen.height);
        }

        public void Build()
        {
            view = Camera.main;
            if (view == null)
            {
                var go = new GameObject("ChessFight Camera") { tag = "MainCamera" };
                view = go.AddComponent<Camera>();
            }
            view.fieldOfView = 30f;
            var root = transform;
            // The kingdom hall (LobbyStage.Hall.cs, 11-11), else the chess castle courtyard
            // (LobbyStage.Castle.cs); the old dark hall with its lamp pillars only when both are missing.
            bool castle = Hall(root) || Castle(root);
            stageScale = hall ? HallStageScale : 1f;
            stageBase = hall ? HallBaseHeight : BaseHeight;
            stageFrame = hall ? HallFrameHeight : FrameHeight;
            hallStage = hall;
            if (hall) view.fieldOfView = HallFov;
            if (!castle) MenuArt.Hall(root, view, 22f, 72f);
            Aim(0f);
            Stage(root);
            GameCharacters.RoundAhead();   // the codex's pieces, for when it is opened
            if (hall) HallPartyLight(root);   // R1135: the pieces' own lights (LobbyStage.Hall.Front.cs)
            else if (castle) KeyLight(root);
            else Lamps(root);
        }

        void Stage(Transform root)
        {
            if (hall)
            {
                // R589: the reference picture's board (LobbyStage.Hall.Board.cs); R1135: nearer the camera
                var place = LastSceneArt.Group(root, "Hall Board", FrontBoard).transform;
                HallStage(place);
                foreach (var r in place.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = HallLayer | BoardLayer;
                HallMirror(place);
                return;
            }
            float k = stageScale, size = StageSize * k, board = BoardSize * k;
            MenuArt.Slab(root, "Stage", new Vector3(0, stageBase / 2, 0), new Vector3(size, stageBase, size),
                         MenuArt.Wood(MenuArt.DarkWood, .55f, new Vector2(3f, 1f)));
            // In the castle's daylight the glowing edge strip and its halo sprites
            // read as fake: the edge becomes a plain brass trim the sun lights.
            var led = castle != null ? MenuArt.BrassMetal() : MenuArt.Lamp(MenuArt.Led);
            for (int s = -1; s <= 1; s += 2)
            {
                MenuArt.Slab(root, "Stage Light", new Vector3(0, stageBase - .02f, s * size / 2), new Vector3(size + .06f, .05f, .05f), led);
                MenuArt.Slab(root, "Stage Light", new Vector3(s * size / 2, stageBase - .02f, 0), new Vector3(.05f, .05f, size + .06f), led);
            }
            if (castle == null)
                for (int i = -4; i <= 4; i++)
                    MenuArt.Halo(root, MenuArt.Web(i * 1.3f, stageBase, size / 2 + .02f), MenuArt.Warm, .6f, .28f, view);

            MenuArt.Slab(root, "Frame", new Vector3(0, stageBase + stageFrame / 2, 0), new Vector3(10.4f * k, stageFrame, 10.4f * k),
                         MenuArt.Wood(MenuArt.Mahogany, .68f, new Vector2(2f, 1f)));
            MenuArt.Slab(root, "Board", new Vector3(0, Top - .01f, 0), new Vector3(board, .02f, board), MenuArt.Board(8));
            var brass = MenuArt.BrassMetal();
            for (int s = -1; s <= 1; s += 2)
            {
                MenuArt.Slab(root, "Inlay", new Vector3(0, Top + .006f, s * (board / 2 + .06f)), new Vector3(board + .18f, .025f, .06f), brass);
                MenuArt.Slab(root, "Inlay", new Vector3(s * (board / 2 + .06f), Top + .006f, 0), new Vector3(.06f, .025f, board + .18f), brass);
            }
            foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                MenuArt.Slab(root, "Corner", new Vector3(a * 5f * k, Top + .02f, b * 5f * k), new Vector3(.42f * k, .07f, .42f * k), brass);
        }

        // Pillars with three lamps each, beams onto the stage, the key light.
        void Lamps(Transform root)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 12.5f;
                MenuArt.Slab(root, "Pillar", MenuArt.Web(x, 6.5f, -6f), new Vector3(.5f, 13f, .5f), PieceFigure.Lit(MenuArt.Hex(0x1A120B), .6f, .6f));
                for (int k = 0; k < 3; k++)
                {
                    float y = 12.6f - k * 1.1f;
                    MenuArt.Slab(root, "Lamp", MenuArt.Web(x - s * .5f, y, -5.6f), new Vector3(1.2f, .6f, .7f), PieceFigure.Lit(MenuArt.Hex(0x2A1C12), .65f, .6f));
                    MenuArt.Halo(root, MenuArt.Web(x - s * .9f, y, -5.2f), 0xFFC27A, 2.2f, .9f, view);
                    var beam = MenuArt.Beam(root, MenuArt.Web(x - s * .9f, y, -5.2f), MenuArt.Web(s * (1.2f + k * .8f), Top, k * .6f), MenuArt.Warm, 1.6f, .05f);
                    beams.Add(beam);
                    beamMaterials.Add(beam.GetComponent<Renderer>().sharedMaterial);
                }
            }
            MenuArt.Spot(root, MenuArt.Web(0, 15, 5), MenuArt.Web(0, Top, .5f), 0xFFE6C2, 1.8f, .3f, .55f, true);
            MenuArt.Beam(root, MenuArt.Web(0, 15, 5), MenuArt.Web(0, Top, .5f), 0xFFE8C8, 2.2f, .07f);
            MenuArt.Halo(root, MenuArt.Web(0, 15, 5), 0xFFF0D8, 3f, .9f, view);
            MenuArt.Spot(root, MenuArt.Web(-12.5f, 12.6f, -5.6f), MenuArt.Web(-1, Top, 0), MenuArt.Warm, 1.3f, .42f, .6f);
            MenuArt.Spot(root, MenuArt.Web(12.5f, 12.6f, -5.6f), MenuArt.Web(1, Top, 0), MenuArt.Warm, 1.3f, .42f, .6f);
            MenuArt.Spot(root, MenuArt.Web(0, 8, -10), MenuArt.Web(0, 2.2f, 0), 0xFFE2B8, 1.5f, .4f, .6f);
        }

        void Aim(float t)
        {
            if (view == null) return;
            var at = MenuArt.Web(.6f + Mathf.Sin(t * .1f) * .3f, 7f, 18.6f);
            var look = MenuArt.Web(.6f, 1.75f, 0);
            if (hall) FrontAim(t, ref at, ref look);   // R1135: low, my pawn large in front of the stairs (LobbyStage.Hall.Front.cs)
            WalkCamera(ref at, ref look);   // the close-up into the gate (LobbyStage.Castle.cs)
            view.transform.position = at;
            view.transform.LookAt(look);
        }

        // Rebuilds only the spots whose occupant changed, so a party member joining
        // does not make everyone else pop.
        public void Show(IReadOnlyList<LineupEntry> lineup)
        {
            for (int i = 0; i < Spots; i++)
            {
                bool present = lineup != null && i < lineup.Count;
                var next = present ? lineup[i] : default;
                bool same = bodies[i] != null && present && shown[i].Id == next.Id && shown[i].Invite == next.Invite && shown[i].Bot == next.Bot;
                if (same || (!present && bodies[i] == null)) continue;
                if (bodies[i] != null) { Destroy(bodies[i]); bodies[i] = null; figures[i] = null; }
                shown[i] = next;
                if (present) Spawn(i, next);
            }
        }

        // Where spot i stands, feet on the board.
        public static Vector3 SpotPosition(int index)
        {
            if (hallStage)
            {
                var f = FrontPlaces[Mathf.Clamp(index, 0, Spots - 1)];
                return new Vector3(FrontBoard.x + f.x, Top, FrontBoard.z + f.y);
            }
            var p = Places[Mathf.Clamp(index, 0, Spots - 1)] * stageScale;
            return MenuArt.Web(p.x, Top, p.y);
        }

        // Nameplates hang from here, just over the head.
        public static Vector3 Anchor(int index) => SpotPosition(index) + Vector3.up * (hallStage ? TallOf(index) + .1f : (index == 0 ? 3.05f : 2.7f) * stageScale);

        // The invite "+" floats over the brass ring.
        public static Vector3 InviteAnchor(int index) => InvitePosition(index) + Vector3.up * (InviteHeight * stageScale);

        // R595 (승규 "친구초대 살짝만 오른쪽으로 옮겨 빛 안닿게"): in the kingdom hall the rose window's light lands on the
        // board left of the middle, so an invite spot in the front row moves right until its ring (0.47 m) is out of it.
        // R1135: with the board nearer the camera and the sun lower (LobbyStage.Hall.Sunset.cs) the light's right edge there
        // is at x -0.15 m. The third place's ring goes the other way a little, clear of the mode card at the bottom right.
        // R1135: a place in the back row is seen between the pieces in front, and the pill there lay on a face. With the front row
        // full the pill goes on at its right, as before it, and the ring stays away (the mode card would cover it).
        const float HallInviteClearX = .34f, HallInviteLastX = .86f, HallInviteEndX = 2.05f;
        static bool hallStage;
        static bool FrontRowFull(int index) => hallStage && index >= 3;
        public static Vector3 InvitePosition(int index)
        {
            var at = SpotPosition(FrontRowFull(index) ? 2 : index);
            if (hallStage) at.x = FrontRowFull(index) ? FrontBoard.x + HallInviteEndX : Mathf.Clamp(at.x, HallInviteClearX, HallInviteLastX);
            return at;
        }

        void Spawn(int index, LineupEntry entry)
        {
            Vector3 at = SpotPosition(index);
            if (entry.Invite)
            {
                bodies[index] = InviteSpot(index, InvitePosition(index));
                if (partyAway) bodies[index].SetActive(false);   // R736: 기물 도감 · 전적 are up
                return;
            }

            var kind = PieceKind.Pawn;
            // Everyone faces the camera, a little towards the middle (me straight on).
            var lookAt = MenuArt.Web(Places[index].x * .5f, Top, 9f);
            var figure = MenuArt.Figure(transform, kind, entry.Bot ? 1 : 0, at, lookAt, (index == 0 ? MeScale : MemberScale) * stageScale);
            if (hall)
            {
                // towards the camera, the outer ones a little inwards
                lookAt = new Vector3(Mathf.Lerp(at.x, FrontEye.x, .7f), Top, FrontEye.z);
                figure.Place(at, lookAt);
                PartyLook(figure.Root);
                // smooth from its first frame, not from the next sweep on; the front row's outline rounder
                if (index < 3) GameCharacters.Round(figure.Root);
                else GameCharacters.SweepSkinned();
                sizes[index] = figure.Root.transform.localScale.x;
                born[index] = Time.unscaledTime - (frontSince < 0f ? 10f : 0f);
                acts[index] = Act.None;
                actNext[index] = 0f;
            }
            homes[index] = (at, lookAt);
            figure.Root.name = "Lineup " + (entry.Bot ? "Bot " : "") + entry.Id;
            figures[index] = figure;
            bodies[index] = figure.Root;
            if (partyAway) figure.Root.SetActive(false);   // R736: 기물 도감 · 전적 are up
        }

        GameObject InviteSpot(int index, Vector3 at)
        {
            var spot = new GameObject("Invite Spot " + index);
            spot.transform.SetParent(transform, false);
            spot.transform.localPosition = at + Vector3.up * .01f;
            if (castle != null)
            {
                if (FrontRowFull(index)) return spot;
                // In the castle's daylight: a thin brass ring set in the board, no glow (the HUD pill says what it is).
                LastSceneArt.Part(spot.transform, "Ring", MenuArt.Torus(.62f * stageScale, .028f, 64), MenuArt.BrassMetal(), new Vector3(0, .02f, 0), null, null, false);
                return spot;
            }
            LastSceneArt.Part(spot.transform, "Ring", MenuArt.Torus(.72f, .045f, 64), MenuArt.Lamp(0xFFD08A), new Vector3(0, .04f, 0), null, null, false);
            MenuArt.FloorGlow(spot.transform, new Vector3(0, .03f, 0), MenuArt.Warm, .7f, .42f);
            return spot;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (view != null) TickCover();
            TickFront(t, Time.unscaledDeltaTime);
            TickBodies(t);                    // before what follows them: the camera, their lights, the shade under their feet
            if (!softUp || walking) Aim(t);   // R1135: behind a page is a still of the hall, taken from here
            TickPartyRig();
            TickUnderParty();
            TickGate(Time.unscaledDeltaTime);
            TickPennants(t, Time.unscaledDeltaTime);
            TickFires(t);
            TickHall(t);
            TickShowcase(t, Time.unscaledDeltaTime);
            for (int i = 0; i < beamMaterials.Count; i++)
            {
                var c = beamMaterials[i].color;
                c.a = .045f + .02f * Mathf.Sin(t * 1.7f + i);
                beamMaterials[i].color = c;
            }
        }

        void TickBodies(float t)
        {
            for (int i = 0; i < Spots; i++)
            {
                if (bodies[i] == null) continue;
                if (TickWalk(i, t)) continue;
                if (shown[i].Invite)
                {
                    bodies[i].transform.localRotation = Quaternion.Euler(0, t * .8f * Mathf.Rad2Deg, 0);
                    bodies[i].transform.localScale = Vector3.one * (1 + .05f * Mathf.Sin(t * 3 + i));
                }
                else if (figures[i] == null) continue;
                else if (hall) figures[i].Pose(Alive(i, t));   // R1135
                else MenuArt.Idle(figures[i], t, i, .6f);
            }
        }
    }
}
