using System.Collections.Generic;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R967: the emote keys (Ctrl+1 .., EmoteKeys) in the practice yard's automatic check. Offline: the key reaches the
    /// pawn's input (EmoteKeys through MoveIntent; no key is pressed - the editor's forwarding, EmoteKeys.EditorPress, stands
    /// in), nothing comes through while a screen holds the mouse, each piece plays its emotes from the pawn's command (the
    /// path a key takes from the spawner on), the king has none, walking off or another moment of the pawn's ends one.
    /// Online (with the made-up second player of PracticeYardValidation.Net.cs): its ask is played by this PC and told to
    /// it, this PC's own emote is told to it; with the other PC simulating, its word plays here and this PC's key goes to
    /// it as an ask. Two real PCs and a match over Steam are not checked here (Docs/Network/VALIDATION.md R967).
    /// The keys are found by what they play (EmoteSlots), so the check holds whichever key plays which emote.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static int emoteMoments;
        static void CountEmote(SkillFxEvent e) { if (e.kind == SkillFxKind.Emote) emoteMoments++; }

        /// <summary>The key (slot) that plays <paramref name="emote"/>, 0 for none.</summary>
        static int SlotOf(int emote)
        {
            for (int slot = 1; slot <= EmoteSlots.Count; slot++)
                if (EmoteSlots.EmoteOf(slot) == emote) return slot;
            return 0;
        }

        static bool Emoting(RagdollPawn pawn)
        {
            if (pawn == null) return false;
            var p = pawn.GetComponent<PawnEmoteShow>();
            var r = pawn.GetComponent<RookEmoteShow>();
            var b = pawn.GetComponent<BishopEmoteShow>();
            var k = pawn.GetComponent<KnightEmoteShow>();
            var q = pawn.GetComponent<QueenEmoteShow>();
            return (p != null && p.Playing) || (r != null && r.Playing) || (b != null && b.Playing) || (k != null && k.Playing) || (q != null && q.Playing);
        }

        static PawnEmoteId? PawnEmote(RagdollPawn pawn)
        {
            var p = pawn != null ? pawn.GetComponent<PawnEmoteShow>() : null;
            return p != null && p.Playing ? p.Current : (PawnEmoteId?)null;
        }

        static void Command(int slot) => Spawner.Driver.SetCommand(new CharacterCommand { Emote = (byte)slot, Aim = Vector3.forward });

        static void EmotePicture(string name, RagdollPawn pawn)
        {
            if (pawn == null) return;
            Vector3 at = pawn.Hips.position;
            Vector3 face = pawn.Facing;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            face.Normalize();
            Picture(name, at + face * 3.4f + Vector3.Cross(Vector3.up, face) * 1.2f + Vector3.up * 0.9f, at + Vector3.up * 0.1f, 50f);
        }

        // ------------------------------------------------------------------ offline

        static void AddEmoteSteps()
        {
            Vector3 stand = Vector3.zero;
            int startedBefore = 0;
            Add("emotes: the key", 0.2f, () =>
            {
                RagdollPawn.SkillFx -= CountEmote;
                RagdollPawn.SkillFx += CountEmote;
                emoteMoments = 0;
                // On the floor by the start, standing still.
                Put(Spawner.StartPosition, Spawner.StartRotation.eulerAngles.y);
                var keys = new LegacyMoveInputSource();
                // R1135: the keys are laid out in 꾸미기: a copy of it that is never saved, with the pawn's second emote on Ctrl+2.
                if (!CourtCloset.InTest) CourtCloset.ToggleTest();
                CourtCloset.Assign(CourtInventory.Show(0, 2), 2);
                EmoteKeys.EditorPress(2);
                int first = keys.Read().Emote, again = keys.Read().Emote;
                Check("EM1 Ctrl+2 (the editor's forwarding) reaches the pawn's keys as slot 2, once for every reader in that frame",
                      first == 2 && again == 2, "read " + first + ", then " + again);
            });
            Add("emotes: the key is not kept", 0.15f, () =>
            {
                var keys = new LegacyMoveInputSource();
                int later = keys.Read().Emote;
                GameSettings.PointerTaken = true;   // a screen that holds the mouse: the skill tree, the promotion choice
                EmoteKeys.EditorPress(1);
                int held = keys.Read().Emote;
                Check("EM2 the next frame has no emote key, and none comes through while a screen holds the mouse",
                      later == 0 && held == 0, "next frame " + later + ", with the mouse taken " + held);
            });
            Add("emotes: a blocked key is dropped", 0.15f, () =>
            {
                GameSettings.PointerTaken = false;
                int after = new LegacyMoveInputSource().Read().Emote;
                if (CourtCloset.InTest) CourtCloset.ToggleTest();
                Check("EM3 a key pressed while the mouse was held does not come later", after == 0, "read " + after);
                stand = Pawn.Hips.position;
                startedBefore = GameEmotes.Started;
            });

            // Each piece: its emotes from the pawn's command (Ctrl+n becomes CharacterCommand.Emote at the spawner). The
            // pawn every key; the others the free one and the rage stage. A piece is put on a step before its first emote.
            var cases = new List<(PieceKind piece, int slot)>();
            for (int slot = 1; slot <= EmoteSlots.Count; slot++) cases.Add((PieceKind.Pawn, slot));
            foreach (var piece in new[] { PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight, PieceKind.Queen })
            {
                cases.Add((piece, SlotOf(EmoteSlots.Basic)));
                cases.Add((piece, SlotOf(EmoteSlots.Rage)));
            }
            int played = 0, tried = 0;
            string missed = "";
            PieceKind worn = PieceKind.Pawn;
            foreach (var c in cases)
            {
                var one = c;
                if (one.piece != worn)
                {
                    worn = one.piece;
                    Add("emotes: wear " + one.piece, 0.5f, () =>
                    {
                        GameEmotes.Stop(Pawn);
                        Pawn.SetPiece(one.piece);
                    });
                }
                Add("emotes: " + one.piece + " Ctrl+" + one.slot, 0.9f, () => Command(one.slot));
                Add("emotes: " + one.piece + " Ctrl+" + one.slot + " plays", 0.6f, () =>
                {
                    tried++;
                    int emote = EmoteSlots.EmoteOf(one.slot);
                    bool on = Emoting(Pawn);
                    if (one.piece == PieceKind.Pawn) on = on && PawnEmote(Pawn) == PawnEmoteCatalog.All[emote];
                    if (on) played++;
                    else missed += " " + one.piece + "/" + one.slot;
                    if (one.piece == PieceKind.Pawn || emote == EmoteSlots.Rage)
                        EmotePicture("8" + (int)one.piece + "_emote_" + one.piece.ToString().ToLowerInvariant() + "_" + emote, Pawn);
                });
            }
            Add("emotes: the pieces", 0.1f, () =>
            {
                Check("EM4 every piece plays its emotes from Ctrl+n (the pawn every key, the others the free one and the rage)",
                      played == tried && tried == cases.Count && GameEmotes.Started - startedBefore == tried && emoteMoments == tried,
                      played + " of " + tried + " played" + (missed.Length > 0 ? ", not:" + missed : "") + ", " + (GameEmotes.Started - startedBefore)
                      + " started, " + emoteMoments + " moments");
                Check("EM5 the pawn stood where it was through them (the emote only draws)", Flat(Pawn.Hips.position - stand).magnitude < 0.5f,
                      "moved " + F(Flat(Pawn.Hips.position - stand).magnitude) + " m");
                GameEmotes.Stop(Pawn);
                Pawn.SetPiece(PieceKind.King);
            });
            Add("emotes: the king", 0.9f, () =>
            {
                int before = emoteMoments;
                Command(SlotOf(EmoteSlots.Basic));
                Check("EM6 the king has no emotes: nothing starts", !Emoting(Pawn) && emoteMoments == before, "moments " + (emoteMoments - before));
                Pawn.SetPiece(PieceKind.Pawn);
            });
            Add("emotes: the dance", 0.9f, () => Command(SlotOf(EmoteSlots.Joy)));
            Add("emotes: walking off ends it", 2.6f, () =>
            {
                bool dancing = PawnEmote(Pawn) == PawnEmoteId.HopDance;
                bool hidden = Pawn.skin != null && !Pawn.skin.enabled;
                Spawner.MoveTo(Pawn.Hips.position - Vector3.up * Pawn.standHeight + Spawner.StartRotation * Vector3.forward * 1.5f, Spawner.StartRotation);
                Check("EM7 the dance goes on past its round until the pawn moves (the pawn's own drawing hidden meanwhile)", dancing && hidden,
                      "dancing " + dancing + ", own drawing hidden " + hidden);
            });
            Add("emotes: ended", 0.4f, () =>
            {
                Check("EM8 moved, the emote is gone and the pawn is drawn again", !Emoting(Pawn) && Pawn.skin != null && Pawn.skin.enabled, "");
            });
            Add("emotes: a jump's moment ends one", 1.2f, () => Command(SlotOf(EmoteSlots.Taunt)));
            Add("emotes: a jump's moment", 0.4f, () =>
            {
                bool on = Emoting(Pawn);
                RagdollPawn.RaiseSkillFx(new SkillFxEvent { kind = SkillFxKind.CourseJump, by = Pawn, at = Pawn.Hips.position });
                Check("EM9 another moment of the pawn's (a jump, a skill, a hit) ends its emote on every screen", on && !Emoting(Pawn), "playing before " + on);
                RagdollPawn.SkillFx -= CountEmote;
            });
        }

        // ------------------------------------------------------------------ online (PracticeYardValidation.Net.cs)

        static int SentEmotes(int from, byte kind, ulong who, int value, out bool reliable)
        {
            reliable = true;
            int n = 0;
            for (int i = from; i < fake.Sent.Count; i++)
            {
                var p = fake.Sent[i];
                if (YardWire.TypeOf(p.bytes) != YardWire.TypeEmote || p.peer != Other) continue;
                if (!YardWire.ReadEmote(p.bytes, fake.Match, out byte k, out ulong w, out byte v, out _, out _)) continue;
                if (k != kind || w != who || v != value) continue;
                n++;
                reliable &= p.reliable;
            }
            return n;
        }

        static void FeedEmote(byte kind, ulong who, int value, Vector3 ground, Vector3 facing) =>
            fake.Inbox.Enqueue(new FakeCarrier.Packet { peer = Other, bytes = (byte[])YardWire.Emote(fake.Match, kind, who, (byte)value, ground, facing).Clone() });

        /// <summary>This PC simulates, the second player is here and stands.</summary>
        static void AddNetEmoteSteps()
        {
            int sentFrom = 0;
            Add("the online yard: the second player's emote", 1.2f, () =>
            {
                sentFrom = fake.Sent.Count;
                // Its taunt key, as its PC asks it of this one.
                FeedEmote(YardWire.EmoteAsk, Other, SlotOf(EmoteSlots.Taunt), Vector3.zero, Vector3.forward);
            });
            Add("the online yard: its emote plays", 0.4f, () =>
            {
                var other = OtherPawn;
                int told = SentEmotes(sentFrom, YardWire.EmoteShown, Other, EmoteSlots.Pack(PieceKind.Pawn, EmoteSlots.Taunt), out bool reliable);
                Check("EMN1 another player's emote key: this PC (which runs the yard) plays it on its pawn and tells its PC, reliably",
                      PawnEmote(other) == PawnEmoteId.FistPump && told == 1 && reliable,
                      "playing " + PawnEmote(other) + ", told " + told + (reliable ? "" : " (not reliably)"));
                EmotePicture("87_emote_online_other_fist_pump", other);
                sentFrom = fake.Sent.Count;
                Command(SlotOf(EmoteSlots.Basic));   // this PC's own basic emote key
            });
            Add("the online yard: this PC's emote is told", 0.4f, () =>
            {
                int told = SentEmotes(sentFrom, YardWire.EmoteShown, Me, EmoteSlots.Pack(PieceKind.Pawn, EmoteSlots.Basic), out bool reliable);
                Check("EMN2 this PC's own emote is told to the other player's PC", PawnEmote(Pawn) == PawnEmoteId.March && told == 1 && reliable,
                      "playing " + PawnEmote(Pawn) + ", told " + told);
                stepStart = Time.time;
            });
            Add("the online yard: walking off ends it there", 0f, () =>
            {
                Check("EMN3 the other player walking off ends its emote", !Emoting(OtherPawn), "");
                GameEmotes.Stop(Pawn);
            }, () => { Feed(new Vector2(0f, 1f), WalkYaw); return Time.time - stepStart > 0.9f; }, 3f);
        }

        /// <summary>The second player's PC simulates; this one draws. The last step hands the yard back to this PC.</summary>
        static void AddRemoteEmoteSteps()
        {
            int sentFrom = 0;
            Add("the online yard: an emote told by the simulating PC", 0.1f, () =>
            {
                FeedEmote(YardWire.EmoteShown, Me, EmoteSlots.Pack(PieceKind.Pawn, EmoteSlots.Joy), GameEmotes.GroundUnder(Pawn), Pawn.Facing);
            });
            Add("the online yard: it plays here", 0.4f, () =>
            {
                Check("EMN4 with another PC simulating, the emote it tells plays on this PC's own pawn (drawn from its packets)",
                      Pawn.NetworkPuppet && PawnEmote(Pawn) == PawnEmoteId.HopDance, "puppet " + Pawn.NetworkPuppet + ", playing " + PawnEmote(Pawn));
                EmotePicture("88_emote_online_told_hop_dance", Pawn);
                sentFrom = fake.Sent.Count;
                // This PC's last key as the course read it (YardSeat.Emote), sent the way YardNet sends it.
                Yard.Local.Emote = (byte)EmoteSlots.Count;
                typeof(YardNet).GetMethod("AskEmote", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Yard.Net, null);
                Yard.Local.Emote = 0;
            });
            Add("the online yard: this PC's key goes as an ask", 0.1f, () =>
            {
                int asked = SentEmotes(sentFrom, YardWire.EmoteAsk, Me, EmoteSlots.Count, out bool reliable);
                Check("EMN5 with another PC simulating, this PC's emote key goes to it as an ask (reliably)", asked == 1 && reliable, "asked " + asked);
                GameEmotes.Stop(Pawn);
                // This PC simulates again (the other player's PC left the role).
                fake.Owner = Me;
            });
        }
    }
}
