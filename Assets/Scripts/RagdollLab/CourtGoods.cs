using System;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    // The things of 상점 for the lobby (CourtTheatre): the sword skins (SwordSkins), the rides of CourtProps, and each piece's
    // emotes by the players a match uses - the same actor, clip, face, props, effects and sounds (R1164). No ragdoll.
    public sealed class CourtGoods : ICourtGood
    {
        readonly CourtProps prop;
        readonly Material suit;
        readonly Action<float, Camera> sample;
        readonly Action rewind, release;
        // An emote is played where it was made and then put where its root is, with all its effects: they are laid out in the world and
        // could not follow a turning actor. `eye` is the camera as seen from there.
        readonly Vector3 homeAt;
        readonly Quaternion homeTurn = Quaternion.identity;
        readonly Camera eye;
        float posed = -1f;
        bool aloud, disposed;

        public Transform Root { get; private set; }
        public float Length { get; private set; }
        public bool Loops { get; private set; }
        public float Tall { get; private set; } = PieceTall;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            CourtTheatre.Create = (item, parent, ground, facing) => new CourtGoods(item, parent, ground, facing);
            CourtTheatre.Source = SourceOf;
            EmoteKeys.PlayerPiece = LocalPiece;
            EmoteKeys.PlayerHere = () => LocalPawn() != null;
        }

        static RagdollPawn LocalPawn()
        {
            foreach (var actor in RagdollPawn.All)
                if (actor != null && actor.IsSelf && actor.isActiveAndEnabled) return actor;
            return null;
        }

        static PieceKind LocalPiece()
        {
            var mine = LocalPawn();
            return mine != null ? mine.Piece : PieceKind.Pawn;
        }

        const float PieceTall = 1.55f, PawnTall = 1.2f;      // an emote's actor, metres (the pawn's has a size of its own)

        static string SourceOf(int item)
        {
            int kind = CourtInventory.Kind(item);
            if (kind == CourtInventory.Blade) return SwordSkins.Source(item);
            if (kind != CourtInventory.Emote) return "";
            int i = CourtInventory.Native(item) - 1;
            switch (CourtInventory.Performer(item))
            {
                case PieceKind.Pawn: return "Emotes/Pawn/" + PawnEmoteCatalog.Of(PawnEmoteCatalog.All[i]).model;
                case PieceKind.Rook: return "Emotes/Rook/" + RookEmoteCatalog.Of(RookEmoteCatalog.All[i]).model;
                case PieceKind.Knight: return "Emotes/Knight/" + KnightEmoteCatalog.Of(KnightEmoteCatalog.All[i]).model;
                case PieceKind.Bishop: return "Emotes/Bishop/" + BishopEmoteCatalog.Of(BishopEmoteCatalog.All[i]).model;
                default: return "Emotes/Queen/" + QueenEmoteCatalog.Of(QueenEmoteCatalog.All[i]).model;
            }
        }

        CourtGoods(int item, Transform parent, Vector3 ground, Vector3 facing)
        {
            switch (CourtInventory.Kind(item))
            {
                case CourtInventory.Blade:
                {
                    Root = new GameObject("Sword skin " + item).transform;
                    var model = Resources.Load<GameObject>(SwordSkins.Source(item));
                    if (model != null) SwordSkins.Stand(model, Root, CourtInventory.Fighter(item), item);
                    break;
                }
                case CourtInventory.Ride:
                    prop = CourtProps.Mount(item, 0);
                    Root = prop.Root;
                    break;
                case CourtInventory.Emote:
                {
                    Root = new GameObject("Emote " + item).transform;
                    Root.SetParent(parent, false);
                    homeAt = ground;
                    homeTurn = Quaternion.LookRotation(facing);
                    Root.SetPositionAndRotation(homeAt, homeTurn);
                    eye = new GameObject("Emote eye").AddComponent<Camera>();
                    eye.transform.SetParent(parent, false);
                    eye.enabled = false;
                    var piece = CourtInventory.Performer(item);
                    int i = CourtInventory.Native(item) - 1;
                    var worn = Resources.Load<GameObject>("PieceModels/PawnRush/" + piece);
                    var skin = worn != null ? worn.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                    suit = skin != null && skin.sharedMaterial != null
                        ? new Material(skin.sharedMaterial) : LitMaterials.NewLit(MenuArt.Hex(0xFFF0D1), .45f, .03f);
                    if (suit.HasProperty("_OwnLights")) suit.SetFloat("_OwnLights", 1f);   // the light of where it stands alone
                    if (piece == PieceKind.Pawn) Tall = PawnTall;
                    (Length, Loops, sample, rewind, release) = Actor(piece, i, ground, facing);
                    return;
                }
                default:   // a spray is a picture (CourtCloset.SprayPicture)
                    Root = new GameObject("Spray " + item).transform;
                    break;
            }
            Root.SetParent(parent, false);
            Root.SetPositionAndRotation(ground, Quaternion.LookRotation(facing));
        }

        (float, bool, Action<float, Camera>, Action, Action) Actor(PieceKind piece, int i, Vector3 ground, Vector3 facing)
        {
            float flash = GameSettings.FlashScale;
            switch (piece)
            {
                case PieceKind.Pawn:
                {
                    var p = new PawnEmotePlayer(PawnEmoteCatalog.All[i], suit, ground, facing, Root) { FlashScale = flash, Sound = Say };
                    return (p.Info.length, p.Info.loop, p.Valid ? p.Evaluate : (Action<float, Camera>)null, p.Rewind, p.Dispose);
                }
                case PieceKind.Rook:
                {
                    var p = new RookEmotePlayer(RookEmoteCatalog.All[i], suit, ground, facing, PieceTall, false, Root) { FlashScale = flash, Sound = Say };
                    return (p.Info.length, p.Info.loop, p.Valid ? p.Evaluate : (Action<float, Camera>)null, p.Rewind, p.Dispose);
                }
                case PieceKind.Knight:
                {
                    var p = new KnightEmotePlayer(KnightEmoteCatalog.All[i], suit, ground, facing, PieceTall, false, Root) { FlashScale = flash, Sound = Say };
                    return (p.Info.length, p.Info.loop, p.Valid ? p.Evaluate : (Action<float, Camera>)null, p.Rewind, p.Dispose);
                }
                case PieceKind.Bishop:
                {
                    var p = new BishopEmotePlayer(BishopEmoteCatalog.All[i], suit, ground, facing, PieceTall, false, Root) { FlashScale = flash, Sound = Say };
                    return (p.Info.length, p.Info.loop, p.Valid ? p.Evaluate : (Action<float, Camera>)null, p.Rewind, p.Dispose);
                }
                default:
                {
                    var p = new QueenEmotePlayer(QueenEmoteCatalog.All[i], suit, ground, facing, PieceTall, false, Root) { FlashScale = flash, Sound = Say };
                    return (p.Info.length, p.Info.loop, p.Valid ? p.Evaluate : (Action<float, Camera>)null, p.Rewind, p.Dispose);
                }
            }
        }

        public void Pose(float time, Camera view)
        {
            if (disposed || sample == null) return;
            Vector3 at = Root.position, size = Root.localScale;
            var turn = Root.rotation;
            var back = homeTurn * Quaternion.Inverse(turn);
            eye.transform.SetPositionAndRotation(homeAt + back * (view.transform.position - at) / Mathf.Max(.001f, size.x), back * view.transform.rotation);
            Root.localScale = Vector3.one;
            Root.SetPositionAndRotation(homeAt, homeTurn);
            if (!Loops) time = Mathf.Repeat(time, Mathf.Max(.1f, Length));
            if (time < posed) rewind();   // the players' time only rises
            posed = time;
            sample(time, eye);
            Root.localScale = size;
            Root.SetPositionAndRotation(at, turn);
        }

        // R1164: as the *EmoteShow play them in a match, but the same wherever the camera is.
        const int Voices = 14;
        AudioSource[] voices;
        int nextVoice;

        public bool Aloud
        {
            get => aloud;
            set
            {
                if (aloud == value) return;
                aloud = value;
                if (!aloud && voices != null) foreach (var v in voices) v.Stop();
            }
        }

        void Say(string name, float level, float pitch, Vector3 at)
        {
            if (!aloud) return;
            var clip = Resources.Load<AudioClip>("Emotes/Sfx/" + name);
            if (clip == null) return;
            if (voices == null)
            {
                voices = new AudioSource[Voices];
                for (int i = 0; i < Voices; i++)
                {
                    voices[i] = eye.gameObject.AddComponent<AudioSource>();
                    voices[i].playOnAwake = false;
                    voices[i].spatialBlend = 0f;
                }
            }
            var voice = voices[nextVoice++ % Voices];
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(level * .7f * GameSettings.Effects);
            voice.clip = clip;
            voice.Play();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            release?.Invoke();
            prop?.Dispose();
            if (suit != null) Object.Destroy(suit);
            if (eye != null) Object.Destroy(eye.gameObject);
            if (Root != null) { Root.gameObject.SetActive(false); Object.Destroy(Root.gameObject); }
        }
    }
}
