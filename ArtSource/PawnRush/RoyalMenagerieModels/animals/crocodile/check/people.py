"""2026-12-25 (the user: "악어 난이도가 너무 쉬움 ... 모든 건 시간 판정 바꿔도 됨"): people crossing the crocodiles' bridge against the GAME'S OWN code.
Takes BridgeCrocodile out of RoyalMenagerieMovers.cs and RoyalMenagerieTimes*.cs as they are, compiles them with Unity's own
compiler against a small stand-in for Unity (people/Shim.cs) and lets people cross (people/People.cs): no port to keep in step.
    "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" check/people.py [trials=60] [n=1,6]
        [kinds=run,sprint,...] [src=<Assets/Scripts/PawnRush folder>] [look=kin|trace|client] [Knob=value ...]      (under a minute)
look=kin: how fast the root goes, speeds up and turns, stage by stage; trace: trial 0's stages as they come; client: as kin, on a PC that only
draws the characters, the other one judging every other close bite otherwise (BridgeCrocodile.SeeAgain).
Knob: any const of RoyalMenagerieTimes, changed for this run only (its value is changed in the copy that is compiled).
kinds=p22: the Play check's stand-ins and two real pawns, 15 s, every other start after somebody ran up first (who is bitten, how often
each crocodile hunts and misses). look=kin also tells how near the deck's edge its shoulders and snout come.
"""
import os, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
HERE = os.path.dirname(os.path.abspath(__file__)); REPO = os.path.abspath(os.path.join(HERE, *[".."] * 6))
DATA = "C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data"
opt = dict(a.split("=", 1) for a in sys.argv[1:] if "=" in a)
SRC = opt.pop("src", os.path.join(REPO, "Assets/Scripts/PawnRush")); trials = int(opt.pop("trials", 60)); ns = opt.pop("n", "1,6").split(",")
look = opt.pop("look", "")
kinds = opt.pop("kinds", "run,sprint,stop,watch,skilled,jump,jumprun,edge,dive,bait").split(",")

def build(out):
    movers = open(os.path.join(SRC, "RoyalMenagerieMovers.cs"), encoding="utf-8-sig").read()
    at = movers.index("public sealed class BridgeCrocodile")
    head = "using System;\nusing System.Collections.Generic;\nusing ChessFight.Gameplay;\nusing UnityEngine;\nusing T = ChessFight.PawnRush.RoyalMenagerieTimes;\nnamespace ChessFight.PawnRush\n{\n"
    files = {"Croc.cs": head + movers[at:]}
    for f in ("RoyalMenagerieTimes.cs", "RoyalMenagerieTimes.CrocodileCatch.cs", "RoyalMenagerieKangarooTable.cs"):
        if os.path.exists(os.path.join(SRC, f)): files[f] = open(os.path.join(SRC, f), encoding="utf-8-sig").read()
    # (the kangaroos' places and times are in a table of their own since 12-25; its types are with their mover)
    roos = os.path.join(SRC, "RoyalMenagerieKangaroos.cs")
    if os.path.exists(roos): files["Roos.cs"] = head + re.search(r"^    public static partial class KangarooTable\n    \{.*?^    \}\n", open(roos, encoding="utf-8-sig").read().replace("\r\n", "\n"), re.M | re.S).group(0) + "}\n"
    for k, v in opt.items():      # a knob asked for: its const's value changed
        hit = 0
        for f in files:
            files[f], c = re.subn(r"(\bconst (?:float|int)\b[^;]*?\b%s\s*=\s*)[^,;]+" % k, lambda m: m.group(1) + v, files[f]); hit += c
        if hit != 1: sys.exit("knob %s: found %d times" % (k, hit))
    for n, t in files.items(): open(os.path.join(out, n), "w", encoding="utf-8").write(t)
    refs = ["-r:" + os.path.join(DATA, "NetStandard/ref/2.1.0", d) for d in os.listdir(os.path.join(DATA, "NetStandard/ref/2.1.0")) if d.endswith(".dll")]
    cs = [os.path.join(out, n) for n in files] + [os.path.join(HERE, "people", n) for n in ("Shim.cs", "People.cs")]
    rsp = os.path.join(out, "a.rsp")
    open(rsp, "w", encoding="utf-8").write("\n".join('"%s"' % x for x in ["-nologo", "-nostdlib+", "-optimize+", "-langversion:latest", "-utf8output", "-nowarn:0649,0169,0414,0108,1701", "-out:" + os.path.join(out, "people.dll"), *refs, *cs]))
    r = subprocess.run([DATA + "/NetCoreRuntime/dotnet.exe", DATA + "/DotNetSdkRoslyn/csc.dll", "-noconfig", "@" + rsp], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode: sys.exit(r.stdout[-4000:])
    rt = os.listdir(DATA + "/NetCoreRuntime/shared/Microsoft.NETCore.App")[0]
    open(os.path.join(out, "people.runtimeconfig.json"), "w").write('{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"},"configProperties":{"System.GC.Concurrent":false}}}' % rt)

with tempfile.TemporaryDirectory() as out:
    build(out)
    def one(job): 
        r = subprocess.run([DATA + "/NetCoreRuntime/dotnet.exe", os.path.join(out, "people.dll"), job[0], job[1], str(trials * (6 if job[1] == "1" else 1)), *([look] if look else [])], capture_output=True, text=True, encoding="utf-8", errors="replace")
        return r.stdout.rstrip() or r.stderr[:300]
    with ThreadPoolExecutor(6) as ex:
        for line in ex.map(one, [(k, n) for n in ns for k in kinds]): print(line, flush=True)
