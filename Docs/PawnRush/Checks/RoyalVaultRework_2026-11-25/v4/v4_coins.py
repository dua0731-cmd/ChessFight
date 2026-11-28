import importlib.util, math, random, sys
spec = importlib.util.spec_from_file_location("v4", sys.argv[1])
m = importlib.util.module_from_spec(spec)
import io, contextlib
with contextlib.redirect_stdout(io.StringIO()):
    spec.loader.exec_module(m)
def run(label, moving, amp, per):
    m.MOVING[:] = moving; m.A = amp; m.T = per
    random.seed(11)
    careful = [m.careful_chain(random.uniform(0, 100), m.RUN) for _ in range(300)]
    sprint = [m.careful_chain(random.uniform(0, 100), m.SPRINT) for _ in range(300)]
    falls = 0; first_half = 0
    for _ in range(3000):
        t = random.uniform(0, 100)
        for k in range(8):
            ok, _ = m.hop_ok(k, t, m.RUN, 0.0)
            if not ok:
                falls += 1
                if k < 4: first_half += 1
                break
            t += m.air_to(0.5) + 0.6
    st = m.static_chain(m.RUN)
    print("%-38s careful run +%.1f s, sprint +%.1f s; blind crossings falling %.0f %% (in rows 1-4: %.0f %%)" % (
        label, sum(careful)/len(careful) - st, sum(sprint)/len(sprint) - st, 100*falls/3000, 100*first_half/3000))
F, Tt = False, True
run("all rows 0.35 m / 4 s", [F,Tt,Tt,Tt,F,Tt,Tt,Tt,F], 0.35, 4.0)
run("all rows 0.25 m / 4 s", [F,Tt,Tt,Tt,F,Tt,Tt,Tt,F], 0.25, 4.0)
run("rows 5-7 only 0.35 m / 4 s", [F,F,F,F,F,Tt,Tt,Tt,F], 0.35, 4.0)
run("rows 5-7 only 0.30 m / 3.6 s", [F,F,F,F,F,Tt,Tt,Tt,F], 0.30, 3.6)
run("rows 1-3 0.20, 5-7 0.35 (two amps)", [F,Tt,Tt,Tt,F,Tt,Tt,Tt,F], 0.35, 4.0)
