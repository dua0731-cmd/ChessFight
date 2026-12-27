using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal menagerie online (R1121, 2026-12-26; the user: "세공실 동물원도 돌려줘", after the ice pond's look-over): what the
    // elephants, the bridge's crocodiles, the crabs and the orangutans do comes from whom they see, and each PC decided it by
    // the pawns it drew, a moment late. Once two PCs had decided otherwise nothing brought them together again (an elephant
    // hunting on one PC and grazing on the other for 19 s, a crocodile biting 7 m from the one it had on the host). Now the
    // host's word goes with the course state, one animal of each kind a time (a few times a second each, one that has just
    // changed its mind first): what it does and since when, where it is and how it goes. The others do as told: their own clips
    // and steps from the same clock, what is off eased away (MenagerieSlip). No word for a while (MenagerieWords.LedFor): each
    // PC by what it sees, as before.
    public sealed class MenagerieNet : MonoBehaviour, ISectionNetPart
    {
        // when (ms, 65 s round), then an animal of each kind: its number in the first two bits
        const int ElephantBytes = 11, CrocodileBytes = 12, CrabBytes = 12, OrangutanBytes = 5;
        public const int Bytes = 2 + ElephantBytes + CrocodileBytes + CrabBytes + OrangutanBytes;
        // One that has just changed is sent first for JustNow s.
        public const double JustNow = .2;
        const int Elephants = 0, Crabs = 1, Orangutans = 2;

        HuntingElephant[] elephants;
        BridgeCrocodile[] crocodiles;
        BeachCrab[] crabs;
        OrangutanBody[] orangutans;
        readonly double[] changed = new double[4];
        readonly bool[] busy = new bool[4];
        readonly int[] said = new int[3];      // how many words of each kind have gone
        int states;
        double stepped = double.NaN;

        void Find()
        {
            if (elephants != null) return;
            var section = GetComponentInParent<PawnRushSection>(true);
            var all = section != null ? section.transform : transform;
            elephants = all.GetComponentsInChildren<HuntingElephant>(true).OrderBy(a => a.Index).Take(4).ToArray();
            crocodiles = all.GetComponentsInChildren<BridgeCrocodile>(true).OrderBy(a => a.Index).Take(4).ToArray();
            crabs = all.GetComponentsInChildren<BeachCrab>(true).OrderBy(a => a.Index).Take(4).ToArray();
            orangutans = all.GetComponentsInChildren<OrangutanBody>(true).OrderBy(a => a.Orang).Take(4).ToArray();
        }

        // The clock the animals last stepped at: what they are now is of that moment.
        void FixedUpdate() => stepped = ObstacleClock.Now;

        public int NetBytes => Bytes;

        // Whose turn it is of `count` of a kind (`changed`, `busy`: how it is with each). Of five words one goes round all of
        // them; of the others three are for those that have just changed (in turn) and the rest for those on the move - a word
        // is enough for one that lies still or swims round.
        int Turn(double now, int kind, int count)
        {
            if (count <= 0) return 0;
            int tick = said[kind]++ & 0xffffff, round = tick / 5, s = tick % 5, fresh = 0, moving = 0;
            for (int k = 0; k < count; k++)
            {
                if (now - changed[k] < JustNow && now >= changed[k] - .5) fresh |= 1 << k;
                if (busy[k]) moving |= 1 << k;
            }
            if (s == 4) return round % count;
            if (fresh != 0 && s < 3) return Of(fresh, round * 3 + s, count);
            if (moving != 0) return Of(moving, fresh != 0 ? round : round * 4 + s, count);
            return fresh != 0 ? Of(fresh, round, count) : tick % count;
        }

        // The n-th of those in `set`, round and round.
        static int Of(int set, int n, int count)
        {
            int many = 0;
            for (int k = 0; k < count; k++) if ((set & (1 << k)) != 0) many++;
            int left = n % many;
            for (int k = 0; k < count; k++) if ((set & (1 << k)) != 0 && left-- == 0) return k;
            return 0;
        }

        public void WriteNet(ref NetBlock block)
        {
            Find();
            double now = ObstacleClock.Now;
            if (now - stepped >= 0.0 && now - stepped < .1) now = stepped;
            block.U16((int)((long)System.Math.Round(now * 1000.0) & 65535));

            for (int k = 0; k < elephants.Length; k++) { changed[k] = elephants[k].ChangedAt(now); busy[k] = elephants[k].OnTheMove; }
            int turn = Turn(now, Elephants, elephants.Length);
            var bits = new MenagerieBits();
            bits.Put(turn, 2);
            if (turn < elephants.Length) elephants[turn].Say(ref bits, now);
            bits.Write(ref block, ElephantBytes);

            // The crabs' place is a second crocodile's three times in four while no crab strikes, else once in three: a crocodile
            // swims at 3.8 m/s and turns 130 degrees a second.
            bool strikes = false;
            for (int k = 0; k < crabs.Length; k++) strikes |= crabs[k].OnTheMove || now - crabs[k].ChangedAt(now) < JustNow;
            bool second = crocodiles.Length > 1 && (crabs.Length == 0 || (strikes ? states % 3 == 2 : states % 4 != 3));
            states = (states + 1) % 12;

            turn = Neediest(now);
            bits = new MenagerieBits();
            Crocodile(ref bits, turn, now);
            bits.Write(ref block, CrocodileBytes);

            bits = new MenagerieBits();
            bits.Flag(second);
            if (second) Crocodile(ref bits, Neediest(now), now);
            else
            {
                for (int k = 0; k < crabs.Length; k++) { changed[k] = crabs[k].ChangedAt(now); busy[k] = crabs[k].OnTheMove; }
                turn = Turn(now, Crabs, crabs.Length);
                bits.Put(turn, 2);
                if (turn < crabs.Length) crabs[turn].Say(ref bits, now);
            }
            bits.Write(ref block, CrabBytes);

            for (int k = 0; k < orangutans.Length; k++) { changed[k] = orangutans[k].ChangedAt(now); busy[k] = orangutans[k].OnTheMove; }
            turn = Turn(now, Orangutans, orangutans.Length);
            bits = new MenagerieBits();
            bits.Put(turn, 2);
            if (turn < orangutans.Length) orangutans[turn].Say(ref bits, now);
            bits.Write(ref block, OrangutanBytes);
        }

        // The crocodile that is farthest from where its last word has it by now (they swim fast: turns in a row left one half a
        // metre off).
        int Neediest(double now)
        {
            int best = 0;
            float most = -1f;
            for (int k = 0; k < crocodiles.Length; k++)
            {
                float need = crocodiles[k].Need(now);
                if (need > most) { most = need; best = k; }
            }
            return best;
        }

        void Crocodile(ref MenagerieBits bits, int k, double now)
        {
            bits.Put(k, 2);
            if (k < crocodiles.Length) crocodiles[k].Say(ref bits, now);
        }

        public void ReadNet(ref NetBlock block)
        {
            Find();
            double now = ObstacleClock.Now;
            long off = block.ReadU16() - ((long)System.Math.Round(now * 1000.0) & 65535);
            if (off > 32768) off -= 65536;
            else if (off < -32768) off += 65536;
            // (when it was, on this PC's clock: mostly a little ahead of it - it draws the playback delay behind - and then it
            // waits until the clock is there; one far off is of another clock)
            double at = System.Math.Round(now * 1000.0) / 1000.0 + off / 1000.0;
            bool good = System.Math.Abs(off) < 1500;

            var bits = MenagerieBits.Read(ref block, ElephantBytes);
            int k = bits.Get(2);
            if (good && k < elephants.Length) elephants[k].Hear(ref bits, at);
            bits = MenagerieBits.Read(ref block, CrocodileBytes);
            k = bits.Get(2);
            if (good && k < crocodiles.Length) crocodiles[k].Hear(ref bits, at);
            bits = MenagerieBits.Read(ref block, CrabBytes);
            bool second = bits.Flag();
            k = bits.Get(2);
            if (second) { if (good && k < crocodiles.Length) crocodiles[k].Hear(ref bits, at); }
            else if (good && k < crabs.Length) crabs[k].Hear(ref bits, at);
            bits = MenagerieBits.Read(ref block, OrangutanBytes);
            k = bits.Get(2);
            if (good && k < orangutans.Length) orangutans[k].Hear(ref bits, at);
        }
    }

    // Up to 128 bits, a few for each number.
    struct MenagerieBits
    {
        ulong lo, hi;
        int at;

        public void Put(int value, int bits)
        {
            ulong v = (ulong)Mathf.Clamp(value, 0, (1 << bits) - 1);
            if (at < 64)
            {
                lo |= v << at;
                if (at + bits > 64) hi |= v >> (64 - at);
            }
            else hi |= v << (at - 64);
            at += bits;
        }

        public int Get(int bits)
        {
            ulong v = at < 64 ? lo >> at : hi >> (at - 64);
            if (at < 64 && at + bits > 64) v |= hi << (64 - at);
            at += bits;
            return (int)(v & ((1ul << bits) - 1));
        }

        public void Flag(bool on) => Put(on ? 1 : 0, 1);
        public bool Flag() => Get(1) != 0;

        // A number from `from` to `to`.
        public void Span(float v, float from, float to, int bits) => Put(Mathf.RoundToInt(Mathf.Clamp01((v - from) / (to - from)) * ((1 << bits) - 1)), bits);
        public float Span(float from, float to, int bits) => from + (to - from) * Get(bits) / ((1 << bits) - 1);

        // A number from -most to most, nought exactly.
        public void Sign(float v, float most, int bits)
        {
            int half = (1 << (bits - 1)) - 1;
            Put(Mathf.RoundToInt(Mathf.Clamp(v / most, -1f, 1f) * half) + half, bits);
        }
        public float Sign(float most, int bits)
        {
            int half = (1 << (bits - 1)) - 1;
            return Mathf.Clamp((float)(Get(bits) - half) / half, -1f, 1f) * most;
        }

        // How long ago (s), `per` steps a second; the most of it: that long or longer.
        public void Ago(double s, int per, int bits) => Put((int)System.Math.Round(System.Math.Max(0.0, System.Math.Min(s, 1000.0)) * per), bits);
        public double Ago(int per, int bits, out bool longer)
        {
            int v = Get(bits);
            longer = v == (1 << bits) - 1;
            return (double)v / per;
        }

        public void Write(ref NetBlock block, int bytes)
        {
            for (int k = 0; k < bytes; k++) block.U8((int)((k < 8 ? lo >> (8 * k) : hi >> (8 * (k - 8))) & 255));
        }

        public static MenagerieBits Read(ref NetBlock block, int bytes)
        {
            var b = new MenagerieBits();
            for (int k = 0; k < bytes; k++)
            {
                ulong v = (ulong)block.ReadU8();
                if (k < 8) b.lo |= v << (8 * k);
                else b.hi |= v << (8 * (k - 8));
            }
            return b;
        }
    }

    // The host's words about one animal, each kept until this PC's clock is where it was said.
    sealed class MenagerieWords<T>
    {
        public const double LedFor = 1.2;   // without one for this long it is on its own again

        readonly List<(double at, T word)> kept = new List<(double, T)>();
        double last = double.NegativeInfinity;

        public void Add(double at, T word)
        {
            if (kept.Count > 32) kept.Clear();
            int k = kept.Count;
            while (k > 0 && kept[k - 1].at > at) k--;
            kept.Insert(k, (at, word));
        }

        // The newest one said by now, once; false when there is none since the last.
        public bool Take(double now, out double at, out T word)
        {
            at = 0.0;
            word = default;
            int n = 0;
            while (n < kept.Count && kept[n].at <= now + 1e-3) n++;
            if (n == 0) return false;
            (at, word) = kept[n - 1];
            kept.RemoveRange(0, n);
            if (now < last - 1.0) last = double.NegativeInfinity;   // (another clock)
            if (at <= last) return false;
            last = at;
            return true;
        }

        // This PC only draws them and the host's words come (or one waits that the clock is about to reach).
        public bool Led(double now) =>
            !ObstacleClock.Authority && (now - last < LedFor && now > last - 1.0 || kept.Count > 0 && kept[0].at <= now + 1e-3);
    }

    // What is off as a word puts an animal elsewhere: it goes on from where it was drawn, as fast, and the rest dies down
    // (critically damped, worked out: any moment is known).
    struct MenagerieSlip
    {
        Vector3 off, speed;
        double from;
        float w;

        public static MenagerieSlip Of(Vector3 off, Vector3 speed, double from, float w) => new MenagerieSlip { off = off, speed = speed, from = from, w = w };
        public static MenagerieSlip Of(float off, float speed, double from, float w) => Of(new Vector3(off, 0f, 0f), new Vector3(speed, 0f, 0f), from, w);

        public Vector3 At(double t)
        {
            float s = Mathf.Max(-.02f, (float)(t - from));
            if (!(w > 0f) || w * s > 14f) return Vector3.zero;
            return (off + (speed + w * off) * s) * Mathf.Exp(-w * s);
        }

        public Vector3 SpeedAt(double t)
        {
            float s = Mathf.Max(-.02f, (float)(t - from));
            if (!(w > 0f) || w * s > 14f) return Vector3.zero;
            return (speed - w * (speed + w * off) * s) * Mathf.Exp(-w * s);
        }
    }
}
