using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The emotes in the game (R967): every screen plays an emote from its skill moment (SkillFxKind.Emote, raised by
    /// RagdollPawn.PlayEmote on the PC that simulates the pawn). The PC that decided raises it and plays it at once; a
    /// Pawn Rush match's other PCs get it in the host's timed moments (SteamPawnRushLink, LabNetLink: numbered, sent
    /// until confirmed) and raise it again as their playback reaches it, with the bodies; the practice yard passes it on
    /// itself (YardNet, YardWire.TypeEmote). So the same emote starts on every screen where the pawn stands then, in the
    /// place and facing the deciding PC measured, with its own sounds and effects drawn on each.
    ///
    /// It ends on each screen by itself: when the drawn pawn walks off, leaves the ground, is knocked over or grabbed
    /// (the five *EmoteShow), and when any other moment of the pawn's arrives - a skill, a jump, a dive, a grab, a hit
    /// it took (EMOTES §5.3) - which every screen sees too.
    /// </summary>
    public static class GameEmotes
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            RagdollPawn.SkillFx -= OnFx;
            RagdollPawn.SkillFx += OnFx;
        }

        /// <summary>Emotes started on this screen (the checks read it).</summary>
        public static int Started { get; private set; }

        /// <summary>One started on this screen: the pawn and its number (0 basic .. 4 rage). The yard's eagles answer it.</summary>
        public static event System.Action<RagdollPawn, int> Shown;

        static void OnFx(SkillFxEvent e)
        {
            // 12-05, the tease loop (PawnRushBlame): a word about who made whom fall, not something the pawn does - it must
            // not end the taunt its blamer may have started meanwhile. (Part B: nor does a tease picture over the head,
            // PawnRushTeaseShow - C over a whole-body emote leaves it playing.)
            if (e.kind == SkillFxKind.Tease) return;
            if (e.kind == SkillFxKind.Emote)
            {
                if (e.by != null && EmoteSlots.Unpack(e.count, out var piece, out int emote)) Show(e.by, piece, emote, e.at, e.dir);
                return;
            }
            // Anything else the pawn does or takes ends its emote, on every screen alike.
            if (e.by != null) Stop(e.by);
            if (e.target != null && e.target != e.by) Stop(e.target);
        }

        /// <summary>Plays <paramref name="piece"/>'s emote number <paramref name="emote"/> (EmoteSlots: 0 basic .. 4 rage)
        /// on <paramref name="pawn"/>, standing on <paramref name="ground"/> and facing <paramref name="facing"/>. The PC that
        /// raised the moment checked the footing; here only the piece the pawn wears must match.</summary>
        public static bool Show(RagdollPawn pawn, PieceKind piece, int emote, Vector3 ground, Vector3 facing)
        {
            if (pawn == null || emote < 0 || emote >= EmoteSlots.PerPiece || pawn.Piece != piece) return false;
            Stop(pawn);
            bool on;
            switch (piece)
            {
                case PieceKind.Pawn: on = PawnEmoteShow.Play(pawn, PawnEmoteCatalog.All[emote], ground, facing); break;
                case PieceKind.Rook: on = RookEmoteShow.Play(pawn, RookEmoteCatalog.All[emote], ground, facing); break;
                case PieceKind.Bishop: on = BishopEmoteShow.Play(pawn, BishopEmoteCatalog.All[emote], ground, facing); break;
                case PieceKind.Knight: on = KnightEmoteShow.Play(pawn, KnightEmoteCatalog.All[emote], ground, facing); break;
                case PieceKind.Queen: on = QueenEmoteShow.Play(pawn, QueenEmoteCatalog.All[emote], ground, facing); break;
                default: return false;
            }
            if (on)
            {
                Started++;
                Shown?.Invoke(pawn, emote);
            }
            return on;
        }

        /// <summary>Ends whatever emote <paramref name="pawn"/> plays here.</summary>
        public static void Stop(RagdollPawn pawn)
        {
            if (pawn == null) return;
            PawnEmoteShow.Stop(pawn);
            RookEmoteShow.Stop(pawn);
            BishopEmoteShow.Stop(pawn);
            KnightEmoteShow.Stop(pawn);
            QueenEmoteShow.Stop(pawn);
        }

        /// <summary>The floor under the pawn's hips (the first thing below that is not a pawn), or where its feet would be.</summary>
        public static Vector3 GroundUnder(RagdollPawn pawn)
        {
            Vector3 hips = pawn.Hips.position;
            Vector3 ground = hips - Vector3.up * pawn.standHeight;
            float best = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(hips + Vector3.up * 0.1f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<RagdollPawn>() != null || hit.distance >= best) continue;
                best = hit.distance;
                ground = hit.point;
            }
            return ground;
        }
    }
}
