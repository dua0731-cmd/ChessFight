"""People through the crab file outside Unity: how many are caught, by how they go (12-25, "게 판정이 너무 쉬워").

Compiles the game's own BeachCrab and CrabGrip (cut out of the repository, nothing is written there) with stand-in pawns
(Bench.cs) over a small stand-in for Unity (Shim.cs), with Unity's own compiler, and runs them. Numbers to compare one
setting with another; the real pawns' are the Play check's P16h (RM_CRAB_CROSS).

  python crab_bench.py rate [n=300]              one at a time: run, sprint, hop, leap, stop, back, jump away, slantwise
  python crab_bench.py six  [n=80]               six at once                       (mix: six of all kinds)
  python crab_bench.py lane [n=300] sway=.024    straight at a crab, the neck swaying as it runs (.012 without): how far off it the jaws close
  python crab_bench.py link [n=60] [fps=60]      how far another PC's crab is from the host's through a catch (n x 60 s)
  python crab_bench.py link speed=2.5 fps=30     the same with someone running for the gap; hitch=.2: slow frames; aside=1: seen aside as the jaws close
  python crab_bench.py feet [n=300] [fps=60]     the crabs' feet meanwhile (CrabMotion.Feet): how many stand, whether they slide
  ... g.SideMost=.45 g.LeadMost=1.2 g.PinchAgain=2   another value of a CrabGrip constant (or PinchAgain)
  ... hz=50  seed=2  react=.25 (s from a claw's start to their stopping)  only=Run,Hop  repo=<another checkout>
  ... giraffe=before: off the giraffes as they were until 12-25 (1.3 m up, slantwise)
"""
import os, re, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = "C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data"
HEAD = "using System;\nusing System.Collections.Generic;\nusing ChessFight.Gameplay;\nusing UnityEngine;\n"


def read(path):
    return open(path, encoding="utf-8-sig").read()


def write(path, text):
    open(path, "w", encoding="utf-8").write(text)


def dial(text, dials):
    for name in list(dials):
        text, n = re.subn(r"(const float (?:\w+ = [^,;]+, )*" + name + r" = )[^,;]+", lambda m: m.group(1) + dials[name] + "f", text)
        if n == 1: del dials[name]
    return text


def sources(repo, out, dials):
    src = repo + "/Assets/Scripts/PawnRush/"
    movers, times = read(src + "RoyalMenagerieMovers.cs"), read(src + "RoyalMenagerieTimes.cs")
    crab = movers[movers.index("    // ⑤ A crab in the beach's file"):movers.index("    // ⑤ A crocodile in the pond beside")]
    write(out + "/BeachCrab.cs", HEAD + "using T = ChessFight.PawnRush.RoyalMenagerieTimes;\nnamespace ChessFight.PawnRush\n{\n" + crab + "}\n")
    write(out + "/CrabGrip.cs", dial(read(src + "RoyalMenagerieCrabGrip.cs"), dials))
    write(out + "/CrabGripTable.cs", read(src + "RoyalMenagerieCrabGripTable.cs"))
    # the crab's picture: its feet alone (Feet.cs has the rest)
    draw = read(src + "RoyalMenagerieDressing.Crabs.cs")
    feet = draw[draw.index("        // ---- its feet on the sand"):draw.index("        void StandOnFeet()")]
    find = feet.index("        // The legs' bones, and how each stands")
    feet = feet[:find] + feet[feet.index("        // The clip's feet as it has them now"):]
    write(out + "/CrabFeet.cs", HEAD + "using T = ChessFight.PawnRush.RoyalMenagerieTimes;\nnamespace ChessFight.PawnRush\n{\n    sealed partial class CrabMotion\n    {\n" + feet + "    }\n}\n")
    line = lambda name: re.search(r"^.*public const float " + name + " = .*$", times, re.M).group(0) + "\n"
    part = lambda a, b: times[times.index(a):times.index(b)]
    body = (line("CZ") + line("L0") + line("TierR0")
            + part("        public static double Mod(", "        // ------------------------------------------------------------------ ② the wall")
            + part("        public const float CrabB = ", "        // The pond (the hippos'"))
    body = dial(body, dials)
    if dials: sys.exit("no such constant: " + ", ".join(dials))
    write(out + "/Times.cs", HEAD + "namespace ChessFight.PawnRush\n{\n    public static partial class RoyalMenagerieTimes\n    {\n" + body + "    }\n}\n")


def legs(path):
    """The walk clips' leg joints every frame, and how far each leg reaches, for Feet.cs."""
    import numpy as np
    sys.path.insert(0, HERE + "/../check")
    import crab_sim
    joints, _, phases = crab_sim.walks()
    reach = [crab_sim.longest(joints[0, int(round((1.0 + float(crab_sim.leg_at(0, 1.0, phases)[1][i])) * 30)), i]) for i in range(8)]
    np.concatenate([joints.ravel(), reach]).astype(np.float32).tofile(path)


def main():
    args, dials, repo = [], {}, os.path.abspath(HERE + "/../../../../../..")
    for a in sys.argv[1:]:
        if a.startswith("repo="): repo = a[5:]
        elif a.startswith("g."): dials.__setitem__(*a[2:].split("="))
        else: args.append(a)
    with tempfile.TemporaryDirectory() as out:
        sources(repo.replace("\\", "/"), out, dials)
        net = UNITY + "/NetCoreRuntime"
        fw = net + "/shared/Microsoft.NETCore.App/" + os.listdir(net + "/shared/Microsoft.NETCore.App")[0]
        libs = ("System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Linq", "System.Console", "System.Threading",
                "System.Runtime.Extensions", "System.Collections.Concurrent", "netstandard")
        cs = [HERE + "/Shim.cs", HERE + "/Bench.cs", HERE + "/Feet.cs", HERE + "/Link.cs"] + [out + "/" + f for f in os.listdir(out)]
        write(out + "/bench.rsp", "\n".join(['-r:"%s/%s.dll"' % (fw, l) for l in libs]
              + ["-nologo -nostdlib+ -optimize+ -langversion:latest -nowarn:CS0649,CS0414,CS0169,CS0660,CS0661,CS8632,CS0108,CS0114,CS1701,CS0162,CS0067 -target:exe",
                 '-out:"%s/bench.dll"' % out] + ['"%s"' % f for f in cs]))
        write(out + "/bench.runtimeconfig.json", '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}' % os.path.basename(fw))
        subprocess.run([net + "/dotnet.exe", UNITY + "/DotNetSdkRoslyn/csc.dll", "-noconfig", "@" + out + "/bench.rsp"], check=True)
        if args[:1] == ["feet"]:
            legs(out + "/legs.bin")
            args.append("legs=" + out + "/legs.bin")
        sys.exit(subprocess.run([net + "/dotnet.exe", out + "/bench.dll"] + args).returncode)


main()
