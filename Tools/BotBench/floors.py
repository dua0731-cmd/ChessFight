"""The moving floors a bot reckons (MovingFloor.cs, R1152) walked over without the game. See README.md. Linux with mono and dotnet.

  python3 floors.py [all|shears|beam|skylight|light|stem|joints|pots] [--bodies 2000] [--top 3.6] [--noise .12] [--shoves 2.5]

A floor that is new, or a rule of one that changed, shows here in seconds what a match shows in five minutes: how long it takes over, how
many of a thousand bodies fall and of what. `top` is how fast they run (m/s), `noise` how untrue their leaps are (.12: a dive meant to go
5.7 m goes 5.0 to 6.4, and as much to one side), `shoves` the seconds between one shove and the next (0: nobody else is there). Exit code 1 if more than one in ten fell.
"""
import argparse, glob, os, re, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.join(HERE, "..", "..", "Assets", "Scripts")
MONO = "/usr/lib/mono/4.5"


def gallery():
    """The portrait gallery's clock and measures, cut out of the sources they stand in among Unity's own things."""
    movers = open(os.path.join(SCRIPTS, "PawnRush", "PortraitGalleryMovers.cs"), encoding="utf-8").read()
    times = re.search(r"    public static class PortraitGalleryTimes\s*\n    \{.*?\n    \}\n", movers, re.S).group(0)
    builder = open(os.path.join(SCRIPTS, "PawnRush", "PortraitGalleryBuilder.cs"), encoding="utf-8").read()
    measures = "\n".join(re.findall(r"^        public (?:const float|static readonly Vector3) .*?;", builder, re.M | re.S))
    return ("using System;\nusing System.Collections.Generic;\nusing UnityEngine;\nnamespace ChessFight.PawnRush\n{\n" + times
            + "    public static class PortraitGalleryBuilder\n    {\n" + measures + "\n    }\n}\n")


def laboratory():
    """The alchemy lab's clock and measures, the same way."""
    movers = open(os.path.join(SCRIPTS, "PawnRush", "RoyalAlchemyLabMovers.cs"), encoding="utf-8").read()
    times = re.search(r"    public static class RoyalAlchemyLabTimes\s*\n    \{.*?\n    \}\n", movers, re.S).group(0)
    builder = open(os.path.join(SCRIPTS, "PawnRush", "RoyalAlchemyLabBuilder.cs"), encoding="utf-8").read()
    measures = "\n".join(re.findall(r"^        public (?:const float|static readonly (?:Vector2|Vector3|float)(?:\[\])?) .*?;|^        public static float StemY.*?;", builder, re.M | re.S))
    return ("using System;\nusing UnityEngine;\nnamespace ChessFight.PawnRush\n{\n" + times + "    public static class RoyalAlchemyLabBuilder\n    {\n" + measures + "\n    }\n}\n")


def main():
    a = argparse.ArgumentParser()
    a.add_argument("floor", nargs="?", default="all")
    a.add_argument("--bodies", type=int, default=2000)
    a.add_argument("--top", type=float, default=3.6)
    a.add_argument("--noise", type=float, default=.12)
    a.add_argument("--shoves", type=float, default=2.5)
    o = a.parse_args()
    csc = sorted(glob.glob("/usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll"))
    if not csc:
        sys.exit("no Roslyn: apt install dotnet-sdk-8.0 mono-complete")
    with tempfile.TemporaryDirectory() as tmp:
        exe, cut = os.path.join(tmp, "walk.exe"), []
        for name, text in (("Gallery.cs", gallery()), ("Laboratory.cs", laboratory())):
            cut.append(os.path.join(tmp, name))
            open(cut[-1], "w", encoding="utf-8").write(text)
        bots = [os.path.join(SCRIPTS, "BotPlay", f) for f in ("MovingFloor.cs", "ShearFloor.cs", "GalleryFloors.cs", "ChapelFloor.cs", "LabFloors.cs")]
        made = subprocess.run(["dotnet", "exec", csc[-1], "-nologo", "-noconfig", "-nostdlib+", "-langversion:preview", "-optimize+", "-nowarn:414,649,169,8632"]
                              + ["-r:%s/%s.dll" % (MONO, r) for r in ("mscorlib", "System", "System.Core")] + ["-out:" + exe]
                              + sorted(glob.glob(os.path.join(SCRIPTS, "Core", "*.cs"))) + bots + sorted(glob.glob(os.path.join(HERE, "floor", "*.cs"))) + cut)
        if made.returncode:
            sys.exit(made.returncode)
        sys.exit(subprocess.run(["mono", exe, o.floor, str(o.bodies), str(o.top), str(o.noise), str(o.shoves)]).returncode)


if __name__ == "__main__":
    main()
