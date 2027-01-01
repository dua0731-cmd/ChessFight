using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: one thing a result of the bishop's prayer has left in the match (doves on a head, a bell rolling, a choir singing).
    /// The PC that runs the skills steps it (its bishop does: RagdollPawn.PrayerGifts.cs); every PC draws it
    /// (PawnRushSkillFx.Prayer.cs) from this small record alone, which is what goes over the wire (<see cref="PrayerThings"/>).
    /// </summary>
    public sealed class PrayerThing
    {
        /// <summary>The most pieces one thing holds at once (a choir's singers, those on a skewer).</summary>
        public const int CrewMost = 6;

        public ushort uid;
        /// <summary>The result it came from (PawnRushSkillIds.Doves .. Reliquary).</summary>
        public int id;
        /// <summary>What it is doing now (each result's own count) and how long it has (seconds; <see cref="life"/> 0: until
        /// something ends it).</summary>
        public byte phase;
        public float age, life;
        /// <summary>A result's own small number: candles lit, sheep rolled over (bits), sneezes left.</summary>
        public byte count;
        public RagdollPawn owner, target, other;
        public Vector3 at, dir;
        public float size;
        public readonly List<RagdollPawn> crew = new List<RagdollPawn>();

        // Only on the PC that steps it.
        public bool over;
        public float clock, clock2;
        public Vector3 from, vel;
        public readonly Dictionary<RagdollPawn, float> seen = new Dictionary<RagdollPawn, float>();
        public readonly HashSet<RagdollPawn> met = new HashSet<RagdollPawn>();
        public Rigidbody body;

        // Each PC's own picture of it.
        public object look;
        public Vector3 drawn;
        public float bornAt;

        public bool Holds(RagdollPawn p) => p != null && (target == p || other == p || crew.Contains(p));
        public float Left => life > 0f ? Mathf.Max(0f, life - age) : 0f;

        /// <summary>On to its next doing.</summary>
        public void Go(byte to, float seconds)
        {
            phase = to;
            age = 0f;
            life = seconds;
        }
    }

    /// <summary>
    /// Every such thing of the match, stepped where the skills run and told to the other PCs: a list of small records
    /// (<see cref="Write"/>) about fifteen times a second while there is any, and once more when the last is gone; a new host
    /// goes on from the list it was told. With it goes what each bishop has drawn and how long he may keep it.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class PrayerThings : MonoBehaviour
    {
        public static readonly List<PrayerThing> All = new List<PrayerThing>();
        /// <summary>This PC only draws what the host tells it.</summary>
        public static bool Follows;
        public static PrayerThings Current { get; private set; }

        static ushort nextUid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Follows = false;
            Current = null;
            nextUid = 0;
        }

        void Awake()
        {
            Current = this;
            All.Clear();
            Follows = false;
        }

        void OnDestroy()
        {
            if (Current != this) return;
            Current = null;
            foreach (var t in All) RagdollPawn.PrayerLetGo(t);
            All.Clear();
        }

        public static PrayerThing Add(int id, RagdollPawn owner, RagdollPawn target, Vector3 at, Vector3 dir, float life)
        {
            var t = new PrayerThing { uid = ++nextUid, id = id, owner = owner, target = target, at = at, from = at, dir = dir, life = life, bornAt = Time.time };
            All.Add(t);
            return t;
        }

        /// <summary>The thing of <paramref name="id"/> that has <paramref name="p"/> now (null: none).</summary>
        public static PrayerThing On(RagdollPawn p, int id)
        {
            foreach (var t in All)
                if (t.id == id && t.Holds(p)) return t;
            return null;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (i >= All.Count) continue;
                var t = All[i];
                t.age += dt;
                if (Follows) continue;
                if (t.owner == null || t.owner.PawnRushSkills == null) t.over = true;
                if (!t.over) t.owner.PrayerStep(t, t.owner.PawnRushSkills, dt);
                if (!t.over) continue;
                RagdollPawn.PrayerLetGo(t);
                All.Remove(t);
            }
        }

        /// <summary>The round starts over, or its loadout changed: everything gone.</summary>
        public static void Clear()
        {
            foreach (var t in All) if (!Follows) RagdollPawn.PrayerLetGo(t);
            All.Clear();
        }

        // ---------------------------------------------------------------- the wire

        /// <summary>One record's bytes: uid 2, id 1, phase 1, count 1, the pieces 3 + 1 + up to 6, age and life 2 + 2, at 12,
        /// dir 6, size 2.</summary>
        const int Head = 3, Record = 33;
        public const int Most = 24;   // (with six in each and every bishop's gift still one packet: RagdollWire.MaxBytes)

        static short Pack(float v, float scale) => (short)Mathf.Clamp(Mathf.RoundToInt(v * scale), short.MinValue, short.MaxValue);

        static void Put(byte[] b, ref int at, short v)
        {
            b[at++] = (byte)(v & 0xFF);
            b[at++] = (byte)((v >> 8) & 0xFF);
        }

        static short Take(byte[] b, ref int at)
        {
            short v = (short)(b[at] | (b[at + 1] << 8));
            at += 2;
            return v;
        }

        static void Put(byte[] b, ref int at, float v)
        {
            var raw = BitConverter.GetBytes(v);
            Buffer.BlockCopy(raw, 0, b, at, 4);
            at += 4;
        }

        static float TakeFloat(byte[] b, ref int at)
        {
            float v = BitConverter.ToSingle(b, at);
            at += 4;
            return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        }

        /// <summary>The whole list and every bishop's gift, after the packet's number. <paramref name="numberOf"/>: a piece's number
        /// in the match (255: none).</summary>
        public static byte[] Write(byte number, IReadOnlyList<RagdollPawn> pawns, Func<RagdollPawn, int> numberOf)
        {
            int things = Mathf.Min(All.Count, Most), gifts = 0, bytes = Head;
            for (int i = 0; i < things; i++) bytes += Record + Mathf.Min(All[i].crew.Count, PrayerThing.CrewMost);
            foreach (var p in pawns) if (p != null && p.PrayerHeld != 0) gifts++;
            var b = new byte[bytes + gifts * 4];
            int at = 0;
            b[at++] = number;
            b[at++] = (byte)things;
            b[at++] = (byte)gifts;
            byte Of(RagdollPawn p)
            {
                int n = p != null ? numberOf(p) : 255;
                return (byte)(n >= 0 && n < 255 ? n : 255);
            }
            for (int i = 0; i < things; i++)
            {
                var t = All[i];
                b[at++] = (byte)(t.uid & 0xFF);
                b[at++] = (byte)(t.uid >> 8);
                b[at++] = (byte)t.id;
                b[at++] = t.phase;
                b[at++] = t.count;
                b[at++] = Of(t.owner);
                b[at++] = Of(t.target);
                b[at++] = Of(t.other);
                Put(b, ref at, Pack(t.age, 100f));
                Put(b, ref at, Pack(t.life, 100f));
                Put(b, ref at, t.at.x);
                Put(b, ref at, t.at.y);
                Put(b, ref at, t.at.z);
                Put(b, ref at, Pack(t.dir.x, 1000f));
                Put(b, ref at, Pack(t.dir.y, 1000f));
                Put(b, ref at, Pack(t.dir.z, 1000f));
                Put(b, ref at, Pack(t.size, 100f));
                int crew = Mathf.Min(t.crew.Count, PrayerThing.CrewMost);
                b[at++] = (byte)crew;
                for (int k = 0; k < crew; k++) b[at++] = Of(t.crew[k]);
            }
            foreach (var p in pawns)
            {
                if (p == null || p.PrayerHeld == 0) continue;
                b[at++] = Of(p);
                b[at++] = (byte)p.PrayerHeld;   // (what he has drawn or picked, or the step he may still pick of)
                b[at++] = (byte)p.PrayerGiftSlot;
                b[at++] = (byte)Mathf.Clamp(Mathf.CeilToInt(p.PrayerGiftLeft * 5f), 0, 255);
            }
            return b;
        }

        static readonly HashSet<ushort> told = new HashSet<ushort>();

        /// <summary>The host's list taken over (another PC): the ones it still has are brought up to date, new ones come in, the
        /// others go. False for a packet that does not hold together (nothing changed then).</summary>
        public static bool Read(byte[] b, IReadOnlyList<RagdollPawn> pawns, Func<int, RagdollPawn> pawnOf)
        {
            if (b == null || b.Length < Head || b[1] > Most) return false;
            int things = b[1], gifts = b[2], at = Head;
            // (Looked through whole before anything is taken.)
            for (int i = 0; i < things; i++)
            {
                if (at + Record > b.Length) return false;
                int id = b[at + 2], crew = b[at + Record - 1];
                if (!PawnRushPrayer.IsGift(id) && id != PawnRushSkillIds.TitheWalk && id != PawnRushSkillIds.Roulette || crew > PrayerThing.CrewMost) return false;   // (his sack and his wheel are things too)
                at += Record + crew;
            }
            if (at + gifts * 4 != b.Length) return false;
            at = Head;
            told.Clear();
            for (int i = 0; i < things; i++)
            {
                ushort uid = (ushort)(b[at] | (b[at + 1] << 8));
                at += 2;
                told.Add(uid);
                PrayerThing t = null;
                foreach (var each in All) if (each.uid == uid) { t = each; break; }
                bool fresh = t == null;
                if (fresh)
                {
                    t = new PrayerThing { uid = uid, bornAt = Time.time };
                    All.Add(t);
                    if (uid > nextUid || nextUid - uid > 30000) nextUid = uid;
                }
                t.id = b[at++];
                t.phase = b[at++];
                t.count = b[at++];
                t.owner = pawnOf(b[at++]);
                t.target = pawnOf(b[at++]);
                t.other = pawnOf(b[at++]);
                t.age = Take(b, ref at) / 100f;
                t.life = Take(b, ref at) / 100f;
                Vector3 was = t.at;
                t.at = new Vector3(TakeFloat(b, ref at), TakeFloat(b, ref at), TakeFloat(b, ref at));
                t.dir = new Vector3(Take(b, ref at) / 1000f, Take(b, ref at) / 1000f, Take(b, ref at) / 1000f);
                t.size = Take(b, ref at) / 100f;
                if (fresh) t.from = t.at;
                int crew = b[at++];
                t.crew.Clear();
                for (int k = 0; k < crew; k++)
                {
                    var p = pawnOf(b[at++]);
                    if (p != null) t.crew.Add(p);
                }
            }
            for (int i = All.Count - 1; i >= 0; i--) if (!told.Contains(All[i].uid)) All.RemoveAt(i);
            foreach (var p in pawns) if (p != null) p.SetPrayerGift(0, 0, 0f);
            for (int i = 0; i < gifts; i++)
            {
                var p = pawnOf(b[at]);
                if (p != null && (PawnRushPrayer.IsGift(b[at + 1]) || b[at + 1] <= PawnRushPrayer.Steps)) p.SetPrayerGift(b[at + 1], b[at + 2], b[at + 3] / 5f);
                at += 4;
            }
            return true;
        }
    }
}
