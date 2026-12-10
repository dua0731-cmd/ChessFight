"""Make one picture with Codex's built-in image generation ($imagegen, gpt-image-2), paid from JY's ChatGPT plan
(Codex usage limits), not from API credits. Tested 2026-11-28: about a minute a picture, 1254 x 1254 PNG.

  python C:/cf-art/tools/codeximg.py --prompt "..." --out C:/cf-art/gen/images/x.png [--ref a.png --ref b.png] [--dry-run]

- Reference pictures are attached in order: say in the prompt what each one is ("Image 1 is ..., Image 2 is ...").
- One picture uses the plan's Codex limits 3-5 times faster than a normal Codex turn, and shares them with JY's own
  Codex work: count pictures before a batch and ask JY for a large one. For large batches the API (gptimg.py) is the
  fallback, and it costs money: ask first.
- Quality: Codex's built-in tool is gpt-image-2 with no model/quality/size choice; with the same prompt and refs it
  came out softer and less detailed than the API's gpt-image-2.5 at high quality (2026-11-28). Use it for drafts, ideas
  and variants; final guide pictures through gptimg.py with JY's approval.
- Runs `codex exec` (the CLI that ships with the Codex desktop app) with low reasoning effort in a workspace-write
  sandbox inside the output folder; the run's events go to <out>.codex.jsonl, the cost note to C:/cf-art/gen/ledger.jsonl.
"""
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys
import time

LEDGER = 'C:/cf-art/gen/ledger.jsonl'
# The Unity MCP server in JY's Codex config is switched off for each picture run with -c (JY's config file is not
# changed; it also stops the connection errors while Unity is closed). Servers that come from plugins (the website
# admin plugin, computer use) cannot be switched off this way: `-c mcp_servers.<plugin server>.enabled=false` makes the
# config invalid ("invalid transport"). They stay available; the prompt limits the job to the picture.
OFF_MCP = ('unityMCP',)


def codex_exe():
    p = os.environ.get('CODEX_EXE')
    if p and os.path.exists(p):
        return p
    found = glob.glob(os.path.join(os.environ.get('LOCALAPPDATA', ''), 'OpenAI', 'Codex', 'bin', '*', 'codex.exe'))
    if not found:
        sys.exit('codex.exe not found (is the Codex desktop app installed?); set CODEX_EXE')
    return max(found, key=os.path.getmtime)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--prompt', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--ref', action='append', default=[])
    ap.add_argument('--effort', default='low')
    ap.add_argument('--ledger', default=LEDGER, help='where the cost line goes (default: the ChessFight art ledger)')
    ap.add_argument('--keep-mcp', action='store_true', help='leave Codex\'s MCP servers on (off by default for picture runs)')
    ap.add_argument('--dry-run', action='store_true')
    a = ap.parse_args()
    out = os.path.abspath(a.out)
    folder, name = os.path.split(out)
    os.makedirs(folder, exist_ok=True)
    refs = [os.path.abspath(r) for r in a.ref]
    for r in refs:
        if not os.path.exists(r):
            sys.exit('reference not found: ' + r)
    prompt = ('$imagegen ' + a.prompt.strip() + '\n\nOne image. Save it in the current folder as ' + name +
              '. Do nothing else: do not change or create any other file. When done, reply with the saved file\'s full path.\n')
    log = out + '.codex.jsonl'
    last = out + '.codex.txt'
    cmd = [codex_exe(), 'exec']
    for r in refs:
        cmd += ['-i', r]
    cmd += ['--json', '-o', last, '-C', folder, '-s', 'workspace-write', '-c', 'model_reasoning_effort="%s"' % a.effort,
            '--skip-git-repo-check']
    if not a.keep_mcp:
        for name in OFF_MCP:
            cmd += ['-c', 'mcp_servers.%s.enabled=false' % name]
    if a.dry_run:
        print('CODEXIMG dry run:', ' '.join('"%s"' % c if ' ' in c else c for c in cmd))
        print('CODEXIMG prompt on stdin:\n' + prompt)
        return
    t0 = time.time()
    with open(log, 'wb') as fo:
        res = subprocess.run(cmd, input=prompt.encode('utf-8'), stdout=fo, stderr=subprocess.PIPE)
    secs = round(time.time() - t0, 1)
    thread, usage = None, None
    for line in open(log, encoding='utf-8', errors='replace'):
        try:
            o = json.loads(line)
        except Exception:
            continue
        if o.get('type') == 'thread.started':
            thread = o.get('thread_id')
        if o.get('type') == 'turn.completed':
            usage = o.get('usage')
    if not os.path.exists(out) and thread:
        # the picture is always kept in Codex's own folder too: take the newest one of this run
        made = glob.glob(os.path.expanduser('~/.codex/generated_images/%s/*.png' % thread))
        if made:
            shutil.copy2(max(made, key=os.path.getmtime), out)
    ok = os.path.exists(out)
    os.makedirs(os.path.dirname(os.path.abspath(a.ledger)), exist_ok=True)
    with open(a.ledger, 'a', encoding='utf-8') as f:
        f.write(json.dumps(dict(when=time.strftime('%Y-%m-%d %H:%M'), tool='codex-imagegen', out=out, refs=refs,
                                prompt=a.prompt[:600], seconds=secs, ok=ok, thread=thread, usage=usage,
                                cost='ChatGPT plan (Codex limits), no API charge'), ensure_ascii=False) + '\n')
    if not ok:
        sys.stderr.write(res.stderr.decode('utf-8', 'replace')[-2000:])
        sys.exit('CODEXIMG failed after %.0f s (exit %d); events in %s' % (secs, res.returncode, log))
    print('CODEXIMG %s (%.0f s)' % (out, secs))


if __name__ == '__main__':
    main()
