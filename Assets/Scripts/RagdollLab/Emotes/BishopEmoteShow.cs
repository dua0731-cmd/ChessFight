using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A bishop doing an emote (R953; R967: in the game on Ctrl+1 .., on every screen - GameEmotes). While it plays the physics pawn stands
    /// where it is with its drawing hidden, and the emote's model is drawn in its place in the same team material
    /// (EMOTES §3.4). Moving, jumping, being knocked or grabbed ends it at once (EMOTES §5.3); the table, bells and
    /// candles are only drawn and go with it. A one-off ends by itself; the dance goes on until stopped.
    /// </summary>
    [DefaultExecutionOrder(200)]     // after RagdollVisualSync drew the pawn
    public sealed class BishopEmoteShow : MonoBehaviour
    {
        const float MoveSpeed = 0.7f;           // m/s of the hips: walking off ends it
        const float SettleTime = 0.35f;         // the start ignores the pawn's own sway for this long
        const float Tail = 1.2f;                // effects may outlast a one-off by this much
        const int Voices = 14;                  // the dance and the spill overlap many sounds

        RagdollPawn pawn;
        BishopEmotePlayer player;
        readonly List<Renderer> hidden = new List<Renderer>();
        AudioSource[] voices;
        int nextVoice;
        float t;
        Vector3 start;
        bool restored;

        public bool Playing => player != null;
        public float Elapsed => t;
        public int EffectCount => player != null ? player.EffectCount : 0;
        public BishopEmotePlayer Player => player;
        /// <summary>Camera the effects face (Camera.main when unset).</summary>
        public Camera View;

        /// <summary>Starts <paramref name="id"/> on <paramref name="pawn"/>; false if it cannot now (not a bishop, or not
        /// standing on the ground).</summary>
        public static bool Play(RagdollPawn pawn, BishopEmoteId id)
        {
            if (pawn == null || pawn.skin == null || pawn.skin.sharedMesh == null) return false;
            if (pawn.State != PawnState.Active || !pawn.Grounded || pawn.Grabbing) return false;
            return Play(pawn, id, GameEmotes.GroundUnder(pawn), pawn.Facing);
        }

        /// <summary>R967: starts <paramref name="id"/> standing on <paramref name="ground"/>, facing
        /// <paramref name="facing"/> - the game's emote from its moment (GameEmotes), where the PC that raised it checked
        /// the footing.</summary>
        public static bool Play(RagdollPawn pawn, BishopEmoteId id, Vector3 ground, Vector3 facing)
        {
            if (pawn == null || pawn.skin == null || pawn.skin.sharedMesh == null) return false;
            if (pawn.Piece != ChessFight.Network.PieceKind.Bishop) return false;
            var show = pawn.GetComponent<BishopEmoteShow>();
            if (show == null) show = pawn.gameObject.AddComponent<BishopEmoteShow>();
            show.Begin(pawn, id, ground, facing);
            return show.Playing;
        }

        public static void Stop(RagdollPawn pawn)
        {
            if (pawn == null) return;
            var show = pawn.GetComponent<BishopEmoteShow>();
            if (show != null) show.End();
        }

        /// <summary>The drawn height of the bishop the pawn wears (m).</summary>
        public static float DrawnHeight(RagdollPawn pawn)
        {
            Bounds b = pawn.skin.sharedMesh.bounds;
            Matrix4x4 toWorld = pawn.skin.transform.localToWorldMatrix;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i / 2 % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
                float y = toWorld.MultiplyPoint3x4(corner).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            return high - low;
        }

        void Begin(RagdollPawn who, BishopEmoteId id, Vector3 ground, Vector3 facing)
        {
            End();
            pawn = who;
            Vector3 hips = pawn.Hips.position;
            float height = DrawnHeight(pawn);
            if (height < 0.2f) return;
            player = new BishopEmotePlayer(id, pawn.skin.sharedMaterial, ground, facing, height, pawn.Team == ChessFight.Gameplay.Teams.Black);
            if (!player.Valid)
            {
                player.Dispose();
                player = null;
                return;
            }
            player.Sound = PlaySound;
            player.FlashScale = ChessFight.Game.GameSettings.FlashScale;
            t = 0f;
            start = hips;
            restored = false;
            hidden.Clear();
            foreach (var r in pawn.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }
        }

        void LateUpdate()
        {
            if (player == null) return;
            if (pawn == null || pawn.State != PawnState.Active || pawn.Grabbing || Moved()
                || pawn.Piece != ChessFight.Network.PieceKind.Bishop)   // R967: the piece changed mid-emote
            {
                End();
                return;
            }
            t += Time.deltaTime;
            player.Evaluate(t, View != null ? View : Camera.main);
            if (pawn.IsSelf && !restored) ChessFight.Game.MusicDuck.HoldForEmote();   // R1164
            if (player.Info.loop) return;
            if (t >= player.Info.length && !restored) Restore();
            if (t >= player.Info.length + Tail || (t >= player.Info.length && player.EffectCount == 0)) End();
        }

        bool Moved()
        {
            if (t < SettleTime || restored) return false;
            Vector3 away = pawn.Hips.position - start;
            away.y = 0f;
            return pawn.HorizontalSpeed > MoveSpeed || away.magnitude > 0.3f || !pawn.Grounded;
        }

        void Restore()
        {
            restored = true;
            foreach (var r in hidden)
                if (r != null) r.enabled = true;
            hidden.Clear();
        }

        public void End()
        {
            if (player == null) return;
            Restore();
            player.Dispose();
            player = null;
            if (voices != null)
                foreach (var v in voices)
                    if (v != null) v.Stop();
        }

        void OnDisable() => End();

        void PlaySound(string name, float level, float pitch, Vector3 at)
        {
            var clip = Resources.Load<AudioClip>("Emotes/Sfx/" + name);
            if (clip == null) return;           // a sound that has not been made yet is simply not heard
            if (voices == null)
            {
                voices = new AudioSource[Voices];
                for (int i = 0; i < Voices; i++)
                {
                    var holder = new GameObject("Bishop emote voice " + i);
                    holder.transform.SetParent(transform, false);
                    var a = voices[i] = holder.AddComponent<AudioSource>();
                    a.playOnAwake = false;
                    a.spatialBlend = 1f;
                    a.dopplerLevel = 0f;
                    a.rolloffMode = AudioRolloffMode.Linear;
                    a.minDistance = 3f;
                    a.maxDistance = 28f;
                }
            }
            var voice = voices[nextVoice++ % Voices];
            voice.transform.position = at;
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(level * 0.7f * ChessFight.Game.GameSettings.Effects);
            voice.clip = clip;
            voice.Play();
        }
    }
}
