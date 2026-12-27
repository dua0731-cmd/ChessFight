"""The lowered head's drawn points, picked as RoyalMenagerieGiraffeCheck picks them; head_past.py runs its first part."""
import sys, os
sys.argv = [sys.argv[0], "--", "none"]
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import numpy as np
import rm_giraffe_model as M
low, rig, W, co = M.posed_low()
names = rig["names"]
col = {n: i for i, n in enumerate(names)}
u = np.stack([-co[:, 0], co[:, 2], -co[:, 1]], 1)
r = u
lerp = lambda a, b, t: a + (b - a) * t
keep = (r[:, 1] >= 8) & (r[:, 1] <= 11) & (r[:, 2] <= 4.2) & (np.abs(r[:, 0]) <= 1.6)
keep &= r[:, 2] >= lerp(2.44, 1.72, (r[:, 1] - 8.3) / 1.2) + .12
keep &= r[:, 1] >= lerp(8.44, 8.36, (r[:, 2] - 3.45) / .5) + np.where(r[:, 2] < 3.45, .24 * (3.45 - r[:, 2]), 0) + .03
ears = [((-.508, 9.175, 2.576), (-1.202, 9.574, 1.940)), ((.517, 9.361, 2.464), (1.347, 9.644, 2.470))]
for a, t in ears:
    a, t = np.array(a), np.array(t)
    L = np.linalg.norm(t - a)
    keep &= ~(((r - a) @ ((t - a) / L) > -.02) & (np.linalg.norm(r - a, axis=1) < L + .2))
idx = np.where(keep)[0]
parts = [p for p in M.load_json("parts.json") if p["bone"] == "head"]
best = np.full(len(idx), 9.0)
planes = []
for p in parts:
    v, t = np.array(p["v"]), np.array(p["t"])
    q = v[t]
    n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    L = np.linalg.norm(n, axis=1)
    ok = L > 1e-7
    n, q = n[ok] / L[ok][:, None], q[ok]
    d = (n * q[:, 0]).sum(1)
    if ((v.mean(0) @ n.T) - d).max() > 0:
        n, d = -n, -d
    planes.append((n, d, q.mean(1)))
    best = np.minimum(best, (co[idx] @ n.T - d).max(1))
o = np.argsort(-best)
print("HC n", len(idx), "over .05:", (best > .05).sum(), "over .1:", (best > .1).sum())
seen = []
for k in o[:4000]:
    if best[k] < .06:
        break
    if all(np.linalg.norm(co[idx[k]] - s) > .12 for s in seen):
        seen.append(co[idx[k]])
        w = W[idx[k]]
        top = np.argsort(-w)[:2]
        print("HC out %.3f at unity (%.2f %.2f %.2f)" % (best[k], *u[idx[k]]), [(names[j], round(float(w[j]), 2)) for j in top])
far = []
for i, (n, d, m) in enumerate(planes):
    for c in m:
        if any(j != i and (c @ planes[j][0].T - planes[j][1]).max() < .005 for j in range(len(planes))):
            continue
        far.append((np.sqrt(((co[idx] - c) ** 2).sum(1).min()), np.sqrt(((co - c) ** 2).sum(1).min()), parts[i]["name"], c))
far.sort(key=lambda f: -f[0])
for f in far[:14]:
    print("HC past %.3f (any drawn point %.3f) %s at unity (%.2f %.2f %.2f)" % (f[0], f[1], f[2], -f[3][0], f[3][2], -f[3][1]))
