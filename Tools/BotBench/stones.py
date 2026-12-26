"""The things to leap over that a bot reckons (Stones.cs, R1152) crossed without the game. See README.md. Linux with mono and dotnet.

  python3 stones.py [all|dishes|trumpets|censers|sieves|row1|row2] [--bodies 400] [--kept .6] [--off .6] [--frame .02] [--seed 3] [--tale]

One body after the other waits on its stone, runs up and leaps as RoutePilot.Stones.cs has it do, at any moment and in any round of
the map: how many come over, how long that takes, what the others fall of. `kept` is the part of its speed over the stone that a body
has left as it comes down, `off` how untrue it leaps off (m/s), `frame` the seconds between two looks at what to do. `--tale` writes down each crossing: when it stood on which. Exit code 1
if more than one in ten fell.
"""
import argparse, glob, os, re, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.join(HERE, "..", "..", "Assets", "Scripts")
MONO = "/usr/lib/mono/4.5"


def workshop():
    """The jewel workshop's sieves and grindstones, cut out of the sources they stand in among Unity's own things."""
    movers = open(os.path.join(SCRIPTS, "PawnRush", "RoyalJewelWorkshopMovers.cs"), encoding="utf-8").read()
    times = re.search(r"    public static partial class RoyalJewelWorkshopTimes\s*\n    \{.*?\n    \}\n", movers, re.S).group(0)
    builder = open(os.path.join(SCRIPTS, "PawnRush", "RoyalJewelWorkshopBuilder.cs"), encoding="utf-8").read()
    measures = "\n".join(re.findall(r"^        public const float [^;]*?\b(?:GrindY|HallX1|StripX0|Row1Z0) = [^;]*;", builder, re.M))
    return ("using System;\nusing System.Collections.Generic;\nusing UnityEngine;\nusing B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;\nusing T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;\nnamespace ChessFight.PawnRush\n{\n" + times
            + "    public static class RoyalJewelWorkshopBuilder\n    {\n" + measures + "\n    }\n}\n")


def main():
    a = argparse.ArgumentParser()
    a.add_argument("stones", nargs="?", default="all")
    a.add_argument("--bodies", type=int, default=400)
    a.add_argument("--kept", type=float, default=.6)
    a.add_argument("--off", type=float, default=.6)
    a.add_argument("--frame", type=float, default=.02)
    a.add_argument("--seed", type=int, default=3)
    a.add_argument("--tale", action="store_true")
    o = a.parse_args()
    csc = sorted(glob.glob("/usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll"))
    if not csc:
        sys.exit("no Roslyn: apt install dotnet-sdk-8.0 mono-complete")
    with tempfile.TemporaryDirectory() as tmp:
        cut, exe = os.path.join(tmp, "Workshop.cs"), os.path.join(tmp, "stones.exe")
        open(cut, "w", encoding="utf-8").write(workshop())
        bots = [os.path.join(SCRIPTS, "BotPlay", f) for f in ("Stones.cs", "ChapelStones.cs", "WorkshopStones.cs")]
        made = subprocess.run(["dotnet", "exec", csc[-1], "-nologo", "-noconfig", "-nostdlib+", "-langversion:preview", "-optimize+", "-nowarn:414,649,169,8632"]
                              + ["-r:%s/%s.dll" % (MONO, r) for r in ("mscorlib", "System", "System.Core")] + ["-out:" + exe]
                              + sorted(glob.glob(os.path.join(SCRIPTS, "Core", "*.cs"))) + bots
                              + [os.path.join(HERE, "floor", "Unity.cs"), os.path.join(HERE, "stone", "Cross.cs"), cut])
        if made.returncode:
            sys.exit(made.returncode)
        sys.exit(subprocess.run(["mono", exe, o.stones, str(o.bodies), str(o.kept), str(o.off), str(o.seed), str(o.frame), "tale" if o.tale else "-"]).returncode)


if __name__ == "__main__":
    main()
