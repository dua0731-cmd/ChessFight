using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace ChessFight.BotPlay
{
    // R1216: the bots' code made ready to run behind the loading screen. In a Mono player a method is compiled when it is first
    // called: at the go twelve bots called most of theirs within two frames (40 and 58 ms, bench 12-28), and later each new
    // situation cost its own hitch. It only compiles; nothing the bots do changes. (Main thread only: compiling may set up a
    // class's statics.)
    public static class BotWarmUp
    {
        static readonly string[] Aside = { "Bench", "Film", "Trace", "Annotat" };   // the test tools' own
        static List<MethodBase> rest;
        static int next;

        public static bool Done { get; private set; }
        public static double Ms { get; private set; }     // spent on it so far
        public static int Methods => next;

        // Some more of it, for that long (a method that has begun is finished).
        public static void Work(double ms)
        {
            if (Done) return;
#if ENABLE_MONO
            long t0 = Stopwatch.GetTimestamp();
            double spent = 0.0;
            try { if (rest == null) rest = Find(); }
            catch (Exception) { Done = true; return; }
            while (next < rest.Count && spent < ms)
            {
                try { rest[next].MethodHandle.GetFunctionPointer(); }
                catch (Exception) { }                    // (one that cannot be made ahead is made at its first call, as ever)
                next++;
                spent = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            }
            Ms += spent;
            if (next < rest.Count) return;
            rest = null;
#endif
            Done = true;
        }

        static List<MethodBase> Find()
        {
            const BindingFlags all = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var found = new List<MethodBase>();
            foreach (var type in typeof(BotWarmUp).Assembly.GetTypes())
            {
                if (type.ContainsGenericParameters || type.IsInterface || Array.Exists(Aside, a => type.FullName.Contains(a))) continue;
                foreach (var m in type.GetMethods(all)) if (Fits(m)) found.Add(m);
                foreach (var m in type.GetConstructors(all)) if (!m.IsStatic && Fits(m)) found.Add(m);
            }
            return found;
        }

        static bool Fits(MethodBase m) => !m.IsAbstract && !m.ContainsGenericParameters && m.GetMethodBody() != null;
    }
}
