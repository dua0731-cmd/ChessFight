"""Paint the orders in jobs.json with Codex's built-in image tool, four at once. Runs on the PC where Codex is signed in, from the orders' folder.

python paint.py <name> [<name> ...]     A_wall B_wall ... first: the _over pictures take the _wall ones as a reference
"""

import concurrent.futures as cf
import glob
import json
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
CODEX = max(glob.glob(os.path.expandvars(r"%LOCALAPPDATA%\OpenAI\Codex\bin\*\codex.exe")), key=os.path.getmtime)
ASK = """Use your built-in image generation tool to make exactly ONE image from the order between the two lines below.
The attached images are, in this order, the order's {count}. Hand all of them to the image tool as references.
Give the tool the order word for word: do not shorten it, do not add anything. {shape}
Then copy the generated file to {out} (a path under the current folder) without resizing or converting it, and print that path.
Do not draw anything with code. Do not read or change any other file. If the image tool is not available, say so and stop.
----------
{order}
----------
"""


def paint(name, job):
    t = time.time()
    out = os.path.join("out", name + ".png")
    with open(os.path.join(HERE, job["prompt"]), encoding="utf-8") as f:
        order = f.read()
    refs = [os.path.join(HERE, r) for r in job["refs"]]
    missing = [r for r in refs if not os.path.exists(r)]
    if missing:
        return name, "MISSING " + ", ".join(missing), 0
    ask = ASK.format(count=", ".join(f"Image {i + 1}" for i in range(len(refs))), shape=job.get("shape", "Landscape format, 3:2."), out=out, order=order)
    cmd = [CODEX, "exec"]
    for r in refs:
        cmd += ["-i", r]
    for m in ("unityMCP", "tripo", "node_repl"):
        cmd += ["-c", f"mcp_servers.{m}.enabled=false"]
    cmd += ["-s", "workspace-write", "--skip-git-repo-check", "-C", HERE, "-"]
    r = subprocess.run(cmd, input=ask, capture_output=True, text=True, encoding="utf-8", errors="replace", cwd=HERE)
    with open(os.path.join(HERE, "out", name + "_log.txt"), "w", encoding="utf-8") as f:
        f.write((r.stdout or "") + "\n" + (r.stderr or ""))
    ok = os.path.exists(os.path.join(HERE, out))
    return name, "ok" if ok else f"NO PICTURE (exit {r.returncode}), see out/{name}_log.txt", round(time.time() - t)


if __name__ == "__main__":
    os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
    with open(os.path.join(HERE, "jobs.json"), encoding="utf-8") as f:
        jobs = json.load(f)
    with cf.ThreadPoolExecutor(4) as pool:
        for done in cf.as_completed([pool.submit(paint, n, jobs[n]) for n in sys.argv[1:]]):
            print(*done.result(), "s", flush=True)
