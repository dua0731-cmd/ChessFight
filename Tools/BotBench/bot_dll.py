"""ChessFight.BotPlay.dll built on its own, in seconds, for a player that is already built (R1156).

A bot run needs nothing else rebuilt: the bots are one assembly (Assets/Scripts/BotPlay) and the player is a Mono build,
so another version of them is one other DLL in <player>_Data/Managed. This script compiles one with the Roslyn of the
Unity install and puts it into a copy of the player whose other files are hard links (no disk space, the player it came
from is not touched).

  python bot_dll.py --unity "C:/Program Files/Unity/Hub/Editor/<version>/Editor" --player D:/game/ChessFight.exe
                    --source tree|<commit> --into D:/game-bots-x

  On Linux (a cloud session) leave --unity out: the .NET SDK's Roslyn does it (apt install dotnet-sdk-8.0).

  --source tree      the working tree's bots
  --source <commit>  that commit's bots (main's 4c863f62 ...). The bench files of the working tree go with them, and the
                     few lines the bench hangs on (PATCHES), so that both are measured by the same code.
  --sources-only DIR only the sources, to DIR

The new RuntimeInitializeOnLoadMethod or serialized class a DLL brings is unknown to a player built before it: the bench
hangs on methods every build has (PawnRushBotRunner.Boot, BotHostBench.Boot), so build the player once from a tree that
has this folder.
"""
import argparse, glob, json, os, re, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
BOTS = "Assets/Scripts/BotPlay"
# the bench, the same for every version of the bots
BENCH = ["BotHostBench.cs", "BenchTrace.cs", "PawnRushBotRunner.HostBench.cs", "PawnRushBotRunner.HostBenchBook.cs"]
# (file, what is there, what goes there instead) for bots of before the bench
PATCHES = [
    ("PawnRushBotRunner.Host.cs", "public HostRace(PawnRushBotRunner runner) { this.runner = runner; }",
     "public HostRace(PawnRushBotRunner runner) { this.runner = runner; }\n"
     "            public PawnRushBotRunner Runner => runner;\n"
     "            public bool WantsBack(ulong id) => false;\n"
     "            public void SentBack(ulong id) { }"),
    ("PawnRushBotRunner.cs", "if (hosted) { HostedUpdate(); return; }", "if (hosted) { HostedFrame(); return; }"),
    ("BotPlayConfig.cs", "c.Out = \"\";\n            return c;",
     "c.Out = \"\";\n            if (Array.IndexOf(Args, \"-botHostOld\") >= 0) c.Eyes = c.Way = c.WayPrebuild = false;\n            return c;"),
]


def git(*args):
    return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, check=True).stdout


def sources(source, to):
    shutil.rmtree(to, ignore_errors=True)
    os.makedirs(to)
    tree = os.path.join(ROOT, BOTS)
    if source == "tree":
        for f in glob.glob(tree + "/*.cs"):
            shutil.copy(f, to)
        return
    for f in git("ls-tree", "--name-only", source, BOTS + "/").decode().split("\n"):
        if f.endswith(".cs"):
            with open(os.path.join(to, os.path.basename(f)), "wb") as o:
                o.write(git("show", f"{source}:{f}"))
    old = not os.path.exists(os.path.join(to, "PawnRushBotRunner.HostBenchBook.cs"))
    for f in BENCH:
        shutil.copy(os.path.join(tree, f), to)
    if not old:
        return
    for name, was, now in PATCHES:
        p = os.path.join(to, name)
        with open(p, encoding="utf-8-sig", newline="") as i:
            t = i.read().replace("\r\n", "\n")
        if t.count(was) != 1:
            sys.exit(f"{name}: '{was[:50]}...' is there {t.count(was)} times, not once - the patch does not fit {source}")
        with open(p, "w", encoding="utf-8", newline="\n") as o:
            o.write(t.replace(was, now))


def compiler(unity):
    if not unity:
        found = sorted(glob.glob("/usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll") + glob.glob("/usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll"))
        if not found:
            sys.exit("no --unity, and no .NET SDK in /usr/lib/dotnet (apt install dotnet-sdk-8.0)")
        return "dotnet", found[-1], "6000.3"
    data = os.path.join(unity, "Data")
    csc = os.path.join(data, "DotNetSdkRoslyn", "csc.dll")
    dotnet = os.path.join(data, "NetCoreRuntime", "dotnet.exe")
    if not os.path.exists(csc) or not os.path.exists(dotnet):
        sys.exit(f"no Roslyn under {data}")
    return dotnet, csc, os.path.basename(os.path.dirname(os.path.normpath(unity)))


def compile_dll(unity, managed, src, out):
    dotnet, csc, version = compiler(unity)
    major = version.split(".")[0]
    defines = ["UNITY_STANDALONE", "UNITY_STANDALONE_WIN", "UNITY_64", "ENABLE_MONO", "PLATFORM_STANDALONE", "PLATFORM_STANDALONE_WIN",
               "NET_STANDARD", "NET_STANDARD_2_0", "NET_STANDARD_2_1", "CSHARP_7_3_OR_NEWER", "STEAMWORKS_NET"]
    defines += [f"UNITY_{y}_{m}_OR_NEWER" for y in range(2017, 2024) for m in range(1, 5)]
    defines += ["UNITY_6000", "UNITY_6000_0_OR_NEWER"] + [f"UNITY_6000_{m}_OR_NEWER" for m in range(1, int(version.split(".")[1]) + 1)] if major == "6000" else []
    refs = [r for r in glob.glob(managed + "/*.dll") if os.path.basename(r) != "ChessFight.BotPlay.dll"]
    rsp = out + ".rsp"
    with open(rsp, "w", encoding="utf-8") as o:
        o.write("-nologo -noconfig -nostdlib+ -target:library -optimize+ -debug- -langversion:9.0 -unsafe- -nowarn:0169,0414,0649,0618,1701,1702\n")
        o.write(f'-out:"{out}"\n-define:{";".join(defines)}\n')
        for r in refs:
            o.write(f'-r:"{r}"\n')
        for f in sorted(glob.glob(src + "/*.cs")):
            o.write(f'"{f}"\n')
    r = subprocess.run([dotnet, "exec", csc, "@" + rsp], capture_output=True, text=True, encoding="utf-8", errors="replace")
    lines = [l for l in (r.stdout + r.stderr).splitlines() if "error" in l]
    if r.returncode != 0:
        sys.exit("\n".join(lines[:40]) or r.stdout[-2000:])


def link_copy(player, into):
    root = os.path.dirname(os.path.abspath(player))
    into = os.path.abspath(into)
    if os.path.exists(into):
        sys.exit(f"{into} is there already")
    for folder, dirs, files in os.walk(root):
        dirs[:] = [d for d in dirs if d not in ("PlayRecords", "PlayLogs")]
        to = os.path.join(into, os.path.relpath(folder, root))
        os.makedirs(to, exist_ok=True)
        for f in files:
            os.link(os.path.join(folder, f), os.path.join(to, f))
    return os.path.join(into, os.path.basename(player))


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--unity", help="the Unity install's Editor folder (none on Linux)")
    a.add_argument("--player")
    a.add_argument("--source", default="tree")
    a.add_argument("--into")
    a.add_argument("--sources-only")
    a = a.parse_args()
    if a.sources_only:
        sources(a.source, a.sources_only)
        return
    managed = os.path.join(os.path.splitext(os.path.abspath(a.player))[0] + "_Data", "Managed")
    if not os.path.exists(os.path.join(managed, "ChessFight.BotPlay.dll")):
        sys.exit(f"no ChessFight.BotPlay.dll in {managed} (an IL2CPP build?)")
    exe = link_copy(a.player, a.into)
    work = os.path.join(os.path.abspath(a.into), "bot_src")
    sources(a.source, work)
    dll = os.path.join(work, "ChessFight.BotPlay.dll")
    compile_dll(a.unity, managed, work, dll)
    to = os.path.join(os.path.splitext(exe)[0] + "_Data", "Managed", "ChessFight.BotPlay.dll")
    os.remove(to)            # (the link, not the other player's file)
    shutil.copy(dll, to)
    pdb = to[:-4] + ".pdb"
    if os.path.exists(pdb):
        os.remove(pdb)
    print(json.dumps({"player": exe, "source": a.source, "dll_bytes": os.path.getsize(to)}))


if __name__ == "__main__":
    main()
