using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: what plays in the middle of ② "기물 선택" - every piece picked comes on with its own entrance and its player's own sword
    // (PickStage, SwordEntrances): the hall and its column of light, the piece's name huge behind it, the light its blade leaves, and what
    // its landing throws up. What happens at which frame, and what is heard, is as in the film the user chose it by.
    public sealed partial class LoadingScreenView
    {
        // Where the feet stand on the stage.
        const float PickFloor = 556f, PickMiddle = 640f;

        readonly SwordModels swordModels = new SwordModels();
        SwordStills swordStills;
        readonly PickStage pickStage = new PickStage();
        VisualElement pickScene, pickFigure, pickFlash;
        Label pickGiant;
        SoftOval pickShadow;
        BladeLight pickBehind, pickBefore;
        StageBits pickBits;
        PieceKind pickShown = PieceKind.Pawn;
        int pickShownSkin = -2, pickBeat;
        float pickShownAt, pickChosenAt = -1f, pickLast = -1f, pickFlashAt = -10f, pickFlashBy;
        float pickShakeAt = -10f, pickShakeBy, pickShakeFor = .3f;

        // The sword a player's piece carries: this PC's own as it is worn, a teammate's or an enemy's as their PC says (-1: the piece's own).
        int SwordOf(int entry, PieceKind piece)
        {
            if (piece == PieceKind.Pawn || entry < 0) return -1;
            if (entry == State.Me) return CourtInventory.SwordOf(CourtCloset.Look, piece);
            if (CourtSignals.ReadPeer == null || entry >= State.Keys.Count) return -1;
            ulong who = State.Keys[entry];
            float now = Time.unscaledTime;
            if (!peerLooks.TryGetValue(who, out var known) || now - known.At > 1f) peerLooks[who] = known = (CourtSignals.LookOf(CourtSignals.ReadPeer(who)), now);
            return CourtInventory.SwordOf(known.Look, piece);
        }

        readonly Dictionary<ulong, (int Look, float At)> peerLooks = new Dictionary<ulong, (int, float)>();

        void BuildPickScene(VisualElement parent)
        {
            pickScene = RBox(parent, 0f, 0f, StageWide, StageTall);
            pickScene.style.transformOrigin = new TransformOrigin(PickMiddle, 373f);
            pickScene.Add(new StageBack("PickHall"));
            pickGiant = Headline(RLabel(pickScene, "", 460f, new Color(1f, .972f, .902f, .27f), false));
            RPlace(pickGiant, PickMiddle - 420f, -70f, 840f, 580f);
            pickShadow = new SoftOval(new Color(18 / 255f, 7 / 255f, 2 / 255f, .82f));
            pickScene.Add(pickShadow);
            pickScene.Add(pickBehind = new BladeLight(pickStage, true));
            pickFigure = RBox(pickScene, 0f, 0f, StageWide, StageTall);
            pickScene.Add(pickBefore = new BladeLight(pickStage, false));
            pickScene.Add(pickBits = new StageBits());
            pickFlash = RBox(parent, -ClashReach, -ClashReach, StageWide + ClashReach * 2f, StageTall + ClashReach * 2f);
            pickFlash.style.backgroundColor = Flash;
            pickFlash.style.opacity = 0f;
        }

        // `t`: the screen's time; `sent`: this PC has settled on `piece`.
        void SyncPickScene(float t, PieceKind piece, bool sent)
        {
            if (t < pickLast) ClearPick();   // another match
            int team = MyTeam(), skin = SwordOf(State.Me, piece);
            if (piece != PieceKind.Pawn && (piece != pickShown || skin != pickShownSkin || !pickStage.Holds(piece, team, skin)) && swordModels.Ready(piece, skin, out var model))
            {
                int tall = Mathf.Clamp(Mathf.RoundToInt(StageTall * swordBox.scaledPixelsPerPoint * Mathf.Max(.2f, swordBox.resolvedStyle.scale.value.x)), 720, 1440);
                pickStage.Hold(piece, team, skin, model, tall * 16 / 9, tall);
                pickFigure.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(pickStage.Picture));
                pickFigure.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
                pickShown = piece;
                pickShownSkin = skin;
                pickShownAt = t;
                pickBeat = 0;
                pickChosenAt = -1f;
                pickBits.Clear();
            }
            float dt = pickLast >= 0f ? Mathf.Clamp(t - pickLast, 0f, .05f) : 0f;
            pickLast = t;
            if (pickShown == PieceKind.Pawn) return;
            float age = t - pickShownAt, frame = age * SwordEntrances.Rate;
            if (sent && pickChosenAt < 0f && pickShown == piece)
            {
                pickChosenAt = t;
                Settled();
            }
            else if (!sent) pickChosenAt = -1f;
            var beats = Beats(pickShown);
            for (; pickBeat < beats.Length && frame >= beats[pickBeat]; pickBeat++)
                if (frame - beats[pickBeat] < 4f && pickChosenAt < 0f) Beat(pickShown, pickBeat);

            pickStage.Show(frame, pickChosenAt >= 0f ? (t - pickChosenAt) * SwordEntrances.Rate : -1f);
            pickFigure.MarkDirtyRepaint();
            pickBehind.MarkDirtyRepaint();
            pickBefore.MarkDirtyRepaint();
            var feet = pickStage.Feet(out float high);
            float wide = PickStage.Size(pickShown) * 322f * (1f + .3f * high);
            RPlace(pickShadow, feet.x - wide * .5f, feet.y + 5f - wide * .11f, wide, wide * .22f);
            pickShadow.style.opacity = .95f / (1f + high * 1.1f);

            // the name comes in from the right behind it, and stands up as it is chosen
            float came = Ph(age, 0f, .42f), into = 1f - Mathf.Pow(1f - came, 5f), stood = pickChosenAt >= 0f ? Eo3(Ph(t - pickChosenAt, 0f, .3f)) : 1f;
            SayFit(pickGiant, Loc.T(ChessPieces.Name(pickShown)), 460f, 560f, 90f);
            pickGiant.style.translate = new Translate(200f * (1f - into), 0f);
            pickGiant.style.opacity = into;
            pickGiant.style.scale = new Scale(Vector2.one * (pickChosenAt >= 0f ? 1f + .35f * (1f - stood) : 1f));

            var shake = Shake(t - pickShakeAt, pickShakeBy, pickShakeFor, 11);
            float near = pickChosenAt >= 0f ? 1f + .05f * Io3(Ph(t - pickChosenAt, 0f, .9f)) : 1f;
            pickScene.style.translate = new Translate(shake.x, shake.y);
            pickScene.style.scale = new Scale(new Vector2(near, near));
            pickFlash.style.opacity = pickFlashBy * GameSettings.FlashScale * (1f - Ph(t, pickFlashAt, .3f));
            pickBits.Step(dt);
        }

        void ClearPick()
        {
            pickShown = PieceKind.Pawn;
            pickShownSkin = -2;
            pickChosenAt = pickLast = -1f;
            pickFlashAt = pickShakeAt = -10f;
            pickBits.Clear();
        }

        void PickShakes(float amount, float length = .3f)
        {
            pickShakeAt = pickLast;
            pickShakeBy = amount;
            pickShakeFor = length;
        }

        void Settled()
        {
            pickFlashAt = pickLast;
            pickFlashBy = .17f;
            PickShakes(6f, .26f);
            pickBits.Ring(new Vector2(PickMiddle, 373f), 600f, .52f, new Color32(255, 226, 150, 255), 1f, 17f);
            pickBits.Sparks(new Vector2(PickMiddle, 347f), 34, 730f, SparkGold);
        }

        static readonly Color32[] SparkGold = { new Color32(255, 246, 218, 255), new Color32(255, 211, 90, 255), new Color32(255, 165, 42, 255) },
            SparkIce = { new Color32(210, 246, 255, 255), new Color32(120, 214, 255, 255), new Color32(255, 255, 255, 255) },
            SparkStar = { new Color32(236, 226, 255, 255), new Color32(168, 140, 255, 255), new Color32(255, 255, 255, 255) },
            SparkGlass = { new Color32(255, 226, 244, 255), new Color32(208, 110, 250, 255), new Color32(130, 220, 230, 255) },
            SparkBolt = { new Color32(255, 250, 200, 255), new Color32(255, 206, 50, 255) },
            Chips = { new Color32(236, 196, 140, 255), new Color32(122, 74, 38, 255) };

        // The two colours of the light a piece's blade leaves, its bright edge and its thin end.
        static void BladeColours(PieceKind piece, out Color bright, out Color thin)
        {
            switch (piece)
            {
                case PieceKind.King: bright = new Color32(255, 240, 184, 255); thin = new Color32(240, 168, 30, 255); break;
                case PieceKind.Queen: bright = new Color32(230, 220, 255, 255); thin = new Color32(138, 108, 255, 255); break;
                case PieceKind.Rook: bright = new Color32(232, 251, 255, 255); thin = new Color32(72, 200, 240, 255); break;
                case PieceKind.Bishop: bright = new Color32(255, 227, 242, 255); thin = new Color32(195, 92, 240, 255); break;
                default: bright = new Color32(255, 246, 192, 255); thin = new Color32(255, 194, 30, 255); break;
            }
        }

        // The frames of a piece's entrance at which something is heard or seen, and what (Beat).
        static float[] Beats(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.Rook: return RookBeats;
                case PieceKind.King: return KingBeats;
                case PieceKind.Queen: return QueenBeats;
                case PieceKind.Bishop: return BishopBeats;
                default: return KnightBeats;
            }
        }

        static readonly float[] RookBeats = { 0f, 8f, 9f, 17f, 30f }, KingBeats = { 1f, 6f, 12f, 18f, 20f, 38f }, QueenBeats = { 1f, 8f, 16f, 26f, 30f },
                                BishopBeats = { 1f, 9f, 13f, 21f, 36f }, KnightBeats = { 1f, 12f, 21f, 24f };

        void Beat(PieceKind piece, int beat)
        {
            var foot = new Vector2(PickMiddle, PickFloor);
            switch (piece)
            {
                case PieceKind.Rook:
                    if (beat == 0) Heard("SwordFightSkillSfx/SwingRook", .35f, .8f);
                    else if (beat == 1)
                    {
                        Heard("UiSound/MenuLand", .9f, .8f);
                        Heard("SwordFightSkillSfx/BoardDrop", .5f, 1.1f);
                        PickShakes(11f);
                        pickBits.Dust(foot + new Vector2(0f, 4f), 26, 280f);
                        pickBits.Chips(foot, 16, 470f, Chips);
                        pickBits.Ring(foot + new Vector2(0f, 5f), 306f, .42f, new Color32(255, 236, 190, 255));
                    }
                    else if (beat == 2)
                    {
                        Heard("SwordFightSkillSfx/SwingRook", .8f, .9f);
                        pickBits.Sparks(new Vector2(467f, PickFloor + 18f), 18, 467f, SparkIce, -Mathf.PI, 0f);
                    }
                    else if (beat == 3) Heard("SwordFightSkillSfx/SwingRook", .7f, 1.05f);
                    else
                    {
                        Heard("Loading/CourseReveal/Sound/RevealSlam", .55f, 1f);
                        PickShakes(5f, .22f);
                        pickBits.Ring(new Vector2(600f, PickFloor + 4f), 173f, .36f, new Color32(255, 236, 190, 255));
                    }
                    break;
                case PieceKind.King:
                    if (beat == 0) Heard("UiSound/MenuPage", .3f, .8f);
                    else if (beat < 3)
                    {
                        Heard("Loading/CourseReveal/Sound/RevealTick0", .85f, beat == 1 ? .6f : .55f);
                        pickBits.Dust(new Vector2(beat == 1 ? 593f : 620f, PickFloor), 5, 107f);
                    }
                    else if (beat == 3)
                    {
                        Heard("UiSound/MenuLand", .55f, .9f);
                        pickBits.Dust(foot, 9, 160f);
                        PickShakes(3.4f, .2f);
                    }
                    else if (beat == 4) Heard("SwordFightSkillSfx/SwingKing", .8f, 1.1f);
                    else
                    {
                        Heard("SwordFightSkillSfx/SwordHit", .5f, 1.15f);
                        pickBits.Ring(new Vector2(620f, 287f), 220f, .42f, new Color32(255, 232, 160, 255), 1f, 7f);
                        pickBits.Sparks(new Vector2(587f, 200f), 20, 413f, SparkBolt);
                    }
                    break;
                case PieceKind.Queen:
                    if (beat < 3) Heard("SwordFightSkillSfx/SwingQueen", .68f + .05f * beat, .85f + .13f * beat);
                    else if (beat == 3)
                    {
                        Heard("UiSound/MenuLand", .7f, 1f);
                        pickBits.Dust(foot, 16, 227f);
                        PickShakes(5.4f, .24f);
                        pickBits.Ring(foot + new Vector2(0f, 4f), 253f, .42f, new Color32(214, 200, 255, 255));
                    }
                    else
                    {
                        Heard("SwordFightSkillSfx/SwordHit", .45f, 1.3f);
                        pickBits.Sparks(new Vector2(533f, 220f), 18, 373f, SparkStar);
                    }
                    break;
                case PieceKind.Bishop:
                    if (beat == 0) Heard("UiSound/MenuFlight", .55f, 1.1f);
                    else if (beat == 1)
                    {
                        Heard("UiSound/MenuLand", .5f, 1.15f);
                        pickBits.Dust(foot, 14, 253f);
                    }
                    else if (beat == 2) Heard("SwordFightSkillSfx/SwingBishop", .8f, 1f);
                    else if (beat == 3)
                    {
                        Heard("SwordFightSkillSfx/SwingBishop", .85f, 1.12f);
                        PickShakes(5.4f, .22f);
                        pickBits.Sparks(new Vector2(600f, 347f), 22, 507f, SparkGlass);
                    }
                    else Heard("SwordFightSkillSfx/SwordHit", .38f, 1.35f);
                    break;
                default:
                    if (beat == 0) Heard("UiSound/MenuFlight", .6f, .95f);
                    else if (beat == 1) Heard("SwordFightSkillSfx/SwingKnight", .6f, 1.2f);
                    else if (beat == 2)
                    {
                        Heard("UiSound/MenuLand", .9f, .92f);
                        PickShakes(9.4f);
                        pickBits.Dust(foot + new Vector2(0f, 3f), 22, 267f);
                        pickBits.Chips(foot, 12, 470f, Chips);
                        pickBits.Ring(foot + new Vector2(0f, 5f), 280f, .42f, new Color32(255, 240, 180, 255));
                    }
                    else
                    {
                        Heard("SwordFightSkillSfx/SwingKnight", .75f, 1.1f);
                        pickBits.Sparks(new Vector2(520f, PickFloor - 40f), 20, 480f, SparkBolt);
                    }
                    break;
            }
        }

        // The entrances' sounds, asked for in the background (R1236: before the match scene, EntranceAhead); one not here yet is left out.
        internal static readonly string[] EntranceSounds =
        {
            "SwordFightSkillSfx/SwingRook", "SwordFightSkillSfx/SwingKing", "SwordFightSkillSfx/SwingQueen", "SwordFightSkillSfx/SwingBishop", "SwordFightSkillSfx/SwingKnight",
            "SwordFightSkillSfx/SwordHit", "SwordFightSkillSfx/BoardDrop", "UiSound/MenuLand", "UiSound/MenuFlight", "UiSound/MenuPage",
            "Loading/CourseReveal/Sound/RevealSlam", "Loading/CourseReveal/Sound/RevealTick0"
        };
        const float EntranceGain = .5f;
        readonly Dictionary<string, ResourceRequest> entranceClips = new Dictionary<string, ResourceRequest>();

        void AskEntranceSounds()
        {
            foreach (var path in EntranceSounds) entranceClips[path] = EntranceAhead.TryGet(path, out var ahead) ? ahead : Resources.LoadAsync<AudioClip>(path);
        }

        void Heard(string path, float gain, float pitch)
        {
            if (EntranceAhead.TryGet(path, out var ahead)) entranceClips[path] = ahead;   // (a room's screen is older than its match)
            if (!entranceClips.TryGetValue(path, out var request) || !request.isDone || !(request.asset is AudioClip clip)) return;
            VoiceOn(ref swordVoices, ref swordVoiceFree, new RevealCue { Clip = clip, Pitch = pitch, Gain = gain * EntranceGain, Click = true }, 0f, 0d);
        }

        // ---------------------------------------------------------------- what it is drawn with

        // A picture of the whole 1280 x 720 stage (Backdrops/<name>), going on past it turned over, so a window of any shape is full; with
        // corners only what lies inside them.
        sealed class StageBack : VisualElement
        {
            readonly Texture2D picture;
            readonly List<Vector2> shape;

            public StageBack(string name, params Vector2[] corners)
            {
                picture = Resources.Load<Texture2D>("Backdrops/" + name);
                if (picture != null) picture.wrapMode = TextureWrapMode.Mirror;
                shape = new List<Vector2>(corners.Length > 0 ? corners : new[]
                {
                    new Vector2(-ClashReach, -ClashReach), new Vector2(StageWide + ClashReach, -ClashReach),
                    new Vector2(StageWide + ClashReach, StageTall + ClashReach), new Vector2(-ClashReach, StageTall + ClashReach)
                });
                pickingMode = PickingMode.Ignore;
                RPlace(this, 0f, 0f, StageWide, StageTall);
                generateVisualContent += context => LeanPicture.Cut(context, shape, picture, new Rect(0f, 0f, StageWide, StageTall), Color.white);
            }
        }

        // The ribbon of light behind the blade: what of it lies behind the piece, or before it.
        sealed class BladeLight : VisualElement
        {
            // how bright it is across the blade, from the guard to the tip
            static readonly float[] Across = { 0f, .35f, .7f, 1f }, Bright = { 0f, .18f, .62f, 1f };
            readonly PickStage stage;
            readonly bool behind;
            readonly PlateInk ink = new PlateInk();

            public BladeLight(PickStage stage, bool behind)
            {
                this.stage = stage;
                this.behind = behind;
                pickingMode = PickingMode.Ignore;
                RPlace(this, 0f, 0f, StageWide, StageTall);
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext context)
            {
                var trail = stage.Trail;
                if (trail.Count < 3) return;
                BladeColours(stage.Shown, out var bright, out var thin);
                ink.Begin(1f);
                for (int i = 0; i + 1 < trail.Count; i++)
                {
                    PickStage.Glow a = trail[i], b = trail[i + 1];
                    if (b.Behind != behind || a.Light <= .004f && b.Light <= .004f) continue;
                    for (int k = 0; k + 1 < Across.Length; k++)
                        ink.Quad(Vector2.Lerp(a.Low, a.Tip, Across[k]), Vector2.Lerp(a.Low, a.Tip, Across[k + 1]), Vector2.Lerp(b.Low, b.Tip, Across[k + 1]), Vector2.Lerp(b.Low, b.Tip, Across[k]),
                                 Shade(a.Light * Bright[k]), Shade(a.Light * Bright[k + 1]), Shade(b.Light * Bright[k + 1]), Shade(b.Light * Bright[k]));
                }
                ink.Send(context);

                Color Shade(float light)
                {
                    var c = Color.Lerp(thin, bright, light);
                    c.a = Mathf.Clamp01(light);
                    return c;
                }
            }
        }

        // Dust, chips, sparks and rings thrown up on the stage: moved by Step, drawn as one mesh.
        sealed class StageBits : VisualElement
        {
            enum Kind { Dust, Chip, Spark, Ring }
            struct Bit { public Kind Is; public Vector2 At, Way; public float Size, Turn, Spin, Age, Life, Flat, Wide; public Color Colour; }

            const float ChipFall = 1400f, SparkFall = 467f;
            readonly List<Bit> bits = new List<Bit>();
            readonly PlateInk ink = new PlateInk();
            bool drawn;

            public StageBits()
            {
                pickingMode = PickingMode.Ignore;
                RPlace(this, 0f, 0f, StageWide, StageTall);
                generateVisualContent += Draw;
            }

            static float Some(float a, float b) => Random.Range(a, b);

            public void Clear()
            {
                bits.Clear();
                MarkDirtyRepaint();
            }

            public void Dust(Vector2 at, int count, float wide)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = Some(-1f, 1f);
                    bits.Add(new Bit { Is = Kind.Dust, At = at + new Vector2(a * wide * .4f, Some(-4f, 5f)), Way = new Vector2(a * Some(173f, 413f), Some(-60f, -7f)), Size = Some(11f, 29f), Life = Some(.42f, .82f), Colour = new Color32(255, 232, 196, 255) });
                }
            }

            public void Chips(Vector2 at, int count, float speed, Color32[] colours)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = Some(-Mathf.PI, 0f), v = Some(.35f, 1f) * speed;
                    bits.Add(new Bit { Is = Kind.Chip, At = at, Way = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, Size = Some(2.7f, 7.3f), Turn = Some(0f, 6f), Spin = Some(-14f, 14f), Life = Some(.5f, .95f), Colour = colours[i % colours.Length] });
                }
            }

            public void Sparks(Vector2 at, int count, float speed, Color32[] colours, float from = 0f, float to = Mathf.PI * 2f)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = Some(from, to), v = Some(.3f, 1f) * speed;
                    bits.Add(new Bit { Is = Kind.Spark, At = at, Way = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, Size = Some(1.1f, 2.7f), Life = Some(.26f, .62f), Colour = colours[i % colours.Length] });
                }
            }

            public void Ring(Vector2 at, float radius, float life, Color colour, float flat = .3f, float wide = 9.5f)
                => bits.Add(new Bit { Is = Kind.Ring, At = at, Size = radius, Life = life, Colour = colour, Flat = flat, Wide = wide });

            public void Step(float dt)
            {
                if (bits.Count == 0 && !drawn) return;
                for (int i = bits.Count - 1; i >= 0; i--)
                {
                    var b = bits[i];
                    b.Age += dt;
                    if (b.Age >= b.Life) { bits.RemoveAt(i); continue; }
                    b.At += b.Way * dt;
                    b.Turn += b.Spin * dt;
                    if (b.Is == Kind.Dust) b.Way.x *= Mathf.Exp(-4f * dt);
                    else if (b.Is == Kind.Chip) b.Way.y += ChipFall * dt;
                    else if (b.Is == Kind.Spark) { b.Way.y += SparkFall * dt; b.Way.x *= Mathf.Exp(-1.6f * dt); }
                    bits[i] = b;
                }
                drawn = bits.Count > 0;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                if (bits.Count == 0) return;
                ink.Begin(1f / Mathf.Max(.5f, scaledPixelsPerPoint));
                foreach (var b in bits)
                {
                    float k = b.Age / b.Life, left = 1f - k;
                    var c = b.Colour;
                    if (b.Is == Kind.Dust)
                    {
                        float r = b.Size * (1f + k * 1.6f);
                        c.a = .42f * left;
                        ink.Blot(b.At, r, r * .62f, c, 14);
                    }
                    else if (b.Is == Kind.Chip)
                    {
                        c.a = Mathf.Min(1f, left * 2f);
                        Vector2 x = new Vector2(Mathf.Cos(b.Turn), Mathf.Sin(b.Turn)) * b.Size, y = new Vector2(-x.y, x.x) * .55f;
                        ink.Quad(b.At - x - y, b.At + x - y, b.At + x + y, b.At - x + y, c, c, c, c);
                    }
                    else if (b.Is == Kind.Spark)
                    {
                        Vector2 tail = b.At - b.Way * .035f, side = new Vector2(-b.Way.y, b.Way.x).normalized * (b.Size * .5f);
                        Color gone = c;
                        c.a = left;
                        gone.a = 0f;
                        ink.Quad(b.At - side, b.At + side, tail + side * .4f, tail - side * .4f, c, c, gone, gone);
                    }
                    else
                    {
                        float r = b.Size * (1f - left * left * left), wide = b.Wide * left * .5f;
                        c.a = .85f * left;
                        Color rim = c;
                        rim.a = 0f;
                        const int Points = 44;
                        for (int i = 0; i < Points; i++)
                        {
                            float a = Mathf.PI * 2f * i / Points, e = Mathf.PI * 2f * (i + 1) / Points;
                            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * b.Flat), q = new Vector2(Mathf.Cos(e), Mathf.Sin(e) * b.Flat);
                            ink.Quad(b.At + p * Mathf.Max(0f, r - wide), b.At + q * Mathf.Max(0f, r - wide), b.At + q * r, b.At + p * r, rim, rim, c, c);
                            ink.Quad(b.At + p * r, b.At + q * r, b.At + q * (r + wide), b.At + p * (r + wide), c, c, rim, rim);
                        }
                    }
                }
                ink.Send(context);
            }
        }
    }
}
