using System;
using System.Collections;
using System.Collections.Generic;

namespace SteamLobbyProbe
{
    // Seconds; only the difference between two readings means anything. The tests put a clock of their own here.
    interface IClock { double Now { get; } }
    interface IScreen { void Say(string line); }

    // This item cannot be measured (any further): the run goes on with the next one.
    sealed class SkipItem : Exception { public SkipItem(string why) : base(why) { } }
    // The whole run ends here, with the results so far.
    sealed class StopRun : Exception { public StopRun(string why) : base(why) { } }

    // Steps that may be given up, and who is told why.
    sealed class Guarded
    {
        public readonly IEnumerator Steps; public readonly Action<string> GivenUp;
        public Guarded(IEnumerator steps, Action<string> givenUp) { Steps = steps; GivenUp = givenUp; }
    }

    // One chain of steps, run a little on every tick: `yield return null` waits for the next tick, `yield return steps` runs
    // those first. A SkipItem thrown anywhere inside ends the nearest Guarded steps and goes on after them.
    sealed class Script
    {
        sealed class Frame { public IEnumerator Steps; public Action<string> GivenUp; }
        readonly Stack<Frame> frames = new Stack<Frame>();

        public Script(IEnumerator steps) { frames.Push(new Frame { Steps = steps }); }
        public bool Done { get { return frames.Count == 0; } }

        public void Step()
        {
            while (frames.Count > 0)
            {
                IEnumerator top = frames.Peek().Steps;
                bool more;
                try { more = top.MoveNext(); }
                catch (SkipItem skip)
                {
                    Action<string> givenUp = null;
                    while (frames.Count > 0 && givenUp == null) givenUp = frames.Pop().GivenUp;
                    if (givenUp == null) throw new StopRun(skip.Message);
                    givenUp(skip.Message);
                    continue;
                }
                if (!more) { frames.Pop(); continue; }
                var guarded = top.Current as Guarded; var steps = top.Current as IEnumerator;
                if (guarded != null) frames.Push(new Frame { Steps = guarded.Steps, GivenUp = guarded.GivenUp });
                else if (steps != null) frames.Push(new Frame { Steps = steps });
                else return;
            }
        }
    }
}
