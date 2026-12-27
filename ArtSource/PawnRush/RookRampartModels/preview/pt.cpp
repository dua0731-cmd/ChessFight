// A small path tracer for look-dev stills: triangles, per-corner normals / colours / uvs, textures, a sun, a sky with
// clouds, GGX sun highlights, Khronos neutral tone map. No libraries. Usage: pt scene.bin out.ppm
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cmath>
#include <cstring>
#include <vector>
#include <thread>
#include <atomic>
#include <algorithm>
using namespace std;
struct V { float x, y, z; };
static inline V operator+(V a, V b) { return {a.x + b.x, a.y + b.y, a.z + b.z}; }
static inline V operator-(V a, V b) { return {a.x - b.x, a.y - b.y, a.z - b.z}; }
static inline V operator*(V a, float s) { return {a.x * s, a.y * s, a.z * s}; }
static inline V operator*(V a, V b) { return {a.x * b.x, a.y * b.y, a.z * b.z}; }
static inline float dot(V a, V b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static inline V cross(V a, V b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static inline V norm(V a) { float l = sqrtf(dot(a, a)); return l > 0 ? a * (1 / l) : a; }
static inline V mixv(V a, V b, float t) { return a * (1 - t) + b * t; }
struct Rng { uint64_t s; float f() { s ^= s << 13; s ^= s >> 7; s ^= s << 17; return (float)((s >> 40) * (1.0 / 16777216.0)); } };
struct Mat { float rough, spec, metal, emit; int tex, ntex; float nscale, pad; };
struct Tex { int w, h; vector<uint8_t> d; bool srgb; };
static vector<V> P, N, C; static vector<float> UV; static vector<int> TM; static vector<Mat> M; static vector<Tex> T;
static float s2l[256]; static vector<float> SKY; static int SW = 0, SH = 0; static float skyRot = 0, skyGain = 1, seeGain = 1; static vector<vector<uint8_t>> AL; static vector<int> MA;
struct Cam { V o, r, u, f; float tanx, tany; } cam;
static V sunD, sunC, skyTop, skyHor, skyGnd; static float sunR, cloudAmt, expo, cloudSeed; static int W, H, SPP, BOUNCE; static float fogD; static V fogC, fillD, fillC; static bool GRADE = false;

struct Node { float lo[3], hi[3]; int l, n; };       // n > 0 leaf: l first; else children l, l + 1
static vector<Node> B; static vector<int> I;
struct TriF { V a, e1, e2; }; static vector<TriF> TF;
static void build() {
    int n = (int)TM.size(); I.resize(n); vector<V> ce(n), lo(n), hi(n);
    for (int i = 0; i < n; i++) { I[i] = i; V a = P[3 * i], b = P[3 * i + 1], c = P[3 * i + 2];
        lo[i] = {min(a.x, min(b.x, c.x)), min(a.y, min(b.y, c.y)), min(a.z, min(b.z, c.z))}; hi[i] = {max(a.x, max(b.x, c.x)), max(a.y, max(b.y, c.y)), max(a.z, max(b.z, c.z))}; ce[i] = (lo[i] + hi[i]) * .5f; }
    B.reserve(2 * n + 2); B.push_back({}); struct J { int node, a, b; }; vector<J> st{{0, 0, n}};
    while (!st.empty()) { J j = st.back(); st.pop_back(); float l[3] = {1e30f, 1e30f, 1e30f}, h[3] = {-1e30f, -1e30f, -1e30f}, cl[3] = {1e30f, 1e30f, 1e30f}, ch[3] = {-1e30f, -1e30f, -1e30f};
        for (int i = j.a; i < j.b; i++) { const float *L = &lo[I[i]].x, *Hh = &hi[I[i]].x, *c = &ce[I[i]].x; for (int k = 0; k < 3; k++) { l[k] = min(l[k], L[k]); h[k] = max(h[k], Hh[k]); cl[k] = min(cl[k], c[k]); ch[k] = max(ch[k], c[k]); } }
        Node &nd = B[j.node]; memcpy(nd.lo, l, 12); memcpy(nd.hi, h, 12); int cnt = j.b - j.a;
        float best = 1e30f; int bk = -1, bs = 0; const int NB = 16;
        if (cnt > 3) for (int k = 0; k < 3; k++) { float ext = ch[k] - cl[k]; if (ext < 1e-9f) continue; struct Bin { float l[3], h[3]; int n; } b[NB]; for (auto &q : b) { q.n = 0; for (int m = 0; m < 3; m++) q.l[m] = 1e30f, q.h[m] = -1e30f; }
            for (int i = j.a; i < j.b; i++) { int t = I[i]; int q = min(NB - 1, (int)(((&ce[t].x)[k] - cl[k]) / ext * NB)); b[q].n++; for (int m = 0; m < 3; m++) b[q].l[m] = min(b[q].l[m], (&lo[t].x)[m]), b[q].h[m] = max(b[q].h[m], (&hi[t].x)[m]); }
            float ra[NB]; int rn[NB]; float rl[3] = {1e30f, 1e30f, 1e30f}, rh[3] = {-1e30f, -1e30f, -1e30f}; int c = 0;
            auto area = [](float *a, float *bb) { float x = max(0.f, bb[0] - a[0]), y = max(0.f, bb[1] - a[1]), z = max(0.f, bb[2] - a[2]); return x * y + y * z + z * x; };
            for (int q = NB - 1; q > 0; q--) { for (int m = 0; m < 3; m++) rl[m] = min(rl[m], b[q].l[m]), rh[m] = max(rh[m], b[q].h[m]); c += b[q].n; ra[q] = area(rl, rh); rn[q] = c; }
            float ll[3] = {1e30f, 1e30f, 1e30f}, lh[3] = {-1e30f, -1e30f, -1e30f}; c = 0;
            for (int q = 0; q < NB - 1; q++) { for (int m = 0; m < 3; m++) ll[m] = min(ll[m], b[q].l[m]), lh[m] = max(lh[m], b[q].h[m]); c += b[q].n; if (!c || !rn[q + 1]) continue; float cost = area(ll, lh) * c + ra[q + 1] * rn[q + 1]; if (cost < best) best = cost, bk = k, bs = q; } }
        if (bk < 0) { nd.l = j.a; nd.n = cnt; if (cnt > 3 && cnt > 8) { /* identical centres: split in half */ int m = (j.a + j.b) / 2; int c0 = (int)B.size(); B.push_back({}); B.push_back({}); B[j.node].l = c0; B[j.node].n = 0; st.push_back({c0, j.a, m}); st.push_back({c0 + 1, m, j.b}); } continue; }
        float ext = ch[bk] - cl[bk]; float c0v = cl[bk]; auto mid = partition(I.begin() + j.a, I.begin() + j.b, [&](int t) { return min(NB - 1, (int)(((&ce[t].x)[bk] - c0v) / ext * NB)) <= bs; });
        int m = (int)(mid - I.begin()); int c0 = (int)B.size(); B.push_back({}); B.push_back({}); B[j.node].l = c0; B[j.node].n = 0; st.push_back({c0, j.a, m}); st.push_back({c0 + 1, m, j.b}); }
    TF.resize(n); for (int i = 0; i < n; i++) { int t = I[i]; TF[i] = {P[3 * t], P[3 * t + 1] - P[3 * t], P[3 * t + 2] - P[3 * t]}; }
}
struct Hit { float t, u, v; int tri; };
static inline bool boxhit(const Node &n, const V &o, const V &inv, float tmax, float &tn) {
    float a = (n.lo[0] - o.x) * inv.x, b = (n.hi[0] - o.x) * inv.x, t0 = min(a, b), t1 = max(a, b);
    a = (n.lo[1] - o.y) * inv.y; b = (n.hi[1] - o.y) * inv.y; t0 = max(t0, min(a, b)); t1 = min(t1, max(a, b));
    a = (n.lo[2] - o.z) * inv.z; b = (n.hi[2] - o.z) * inv.z; t0 = max(t0, min(a, b)); t1 = min(t1, max(a, b)); tn = t0; return t1 >= max(t0, 0.f) && t0 < tmax; }
static bool trace(V o, V d, float tmax, Hit &h, bool any) {
    V inv = {1 / (fabsf(d.x) < 1e-12f ? 1e-12f : d.x), 1 / (fabsf(d.y) < 1e-12f ? 1e-12f : d.y), 1 / (fabsf(d.z) < 1e-12f ? 1e-12f : d.z)}; int st[96], sp = 0; st[sp++] = 0; h.t = tmax; h.tri = -1; float tn;
    if (!boxhit(B[0], o, inv, h.t, tn)) return false;
    while (sp) { const Node &n = B[st[--sp]];
        if (n.n > 0) { for (int i = n.l; i < n.l + n.n; i++) { const TriF &t = TF[i]; V p = cross(d, t.e2); float det = dot(t.e1, p); if (fabsf(det) < 1e-12f) continue; float id = 1 / det; V s = o - t.a; float u = dot(s, p) * id; if (u < 0 || u > 1) continue; V q = cross(s, t.e1); float v = dot(d, q) * id; if (v < 0 || u + v > 1) continue; float tt = dot(t.e2, q) * id; if (tt > 1e-4f && tt < h.t) { int al = MA[TM[I[i]]]; if (al >= 0) { int k = I[i]; float w = 1 - u - v; float a = UV[6 * k] * w + UV[6 * k + 2] * u + UV[6 * k + 4] * v, b = UV[6 * k + 1] * w + UV[6 * k + 3] * u + UV[6 * k + 5] * v; const Tex &tx = T[al]; a -= floorf(a); b -= floorf(b); int xx = min(tx.w - 1, (int)(a * tx.w)), yy = min(tx.h - 1, (int)((1 - b) * tx.h)); if (AL[al][(size_t)yy * tx.w + xx] < 110) continue; } h.t = tt; h.u = u; h.v = v; h.tri = I[i]; if (any) return true; } } }
        else { float ta, tb; bool a = boxhit(B[n.l], o, inv, h.t, ta), b = boxhit(B[n.l + 1], o, inv, h.t, tb); if (a && b) { if (ta < tb) st[sp++] = n.l + 1, st[sp++] = n.l; else st[sp++] = n.l, st[sp++] = n.l + 1; } else if (a) st[sp++] = n.l; else if (b) st[sp++] = n.l + 1; } }
    return h.tri >= 0; }
static V texel(const Tex &t, float u, float v) { u -= floorf(u); v -= floorf(v); float x = u * t.w - .5f, y = (1 - v) * t.h - .5f; int x0 = (int)floorf(x), y0 = (int)floorf(y); float fx = x - x0, fy = y - y0; V r{0, 0, 0};
    for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { int xx = ((x0 + i) % t.w + t.w) % t.w, yy = ((y0 + j) % t.h + t.h) % t.h; const uint8_t *p = &t.d[3 * (yy * (size_t)t.w + xx)]; float w = (i ? fx : 1 - fx) * (j ? fy : 1 - fy); V c = t.srgb ? V{s2l[p[0]], s2l[p[1]], s2l[p[2]]} : V{p[0] / 255.f, p[1] / 255.f, p[2] / 255.f}; r = r + c * w; } return r; }
static float hash3(int x, int y, int z) { uint32_t h = (uint32_t)x * 374761393u + (uint32_t)y * 668265263u + (uint32_t)z * 2147483647u + (uint32_t)(cloudSeed * 977); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / 16777216.f; }
static float vnoise(float x, float y, float z) { int X = (int)floorf(x), Y = (int)floorf(y), Z = (int)floorf(z); float fx = x - X, fy = y - Y, fz = z - Z; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz); float r = 0; for (int k = 0; k < 2; k++) for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) r += hash3(X + i, Y + j, Z + k) * (i ? fx : 1 - fx) * (j ? fy : 1 - fy) * (k ? fz : 1 - fz); return r; }
static float billow(V p) { float a = .5f, r = 0; for (int i = 0; i < 5; i++) { r += a * (1 - fabsf(2 * vnoise(p.x, p.y, p.z) - 1)); p = p * 2.03f; a *= .5f; } return r; }
static V skyPic(V d) { float u = atan2f(d.x, d.z) / 6.2831853f + .5f + skyRot; u -= floorf(u); float v = acosf(max(-1.f, min(1.f, d.y))) / 3.14159265f; float x = u * SW - .5f, y = v * SH - .5f; int x0 = (int)floorf(x), y0 = (int)floorf(y); float fx = x - x0, fy = y - y0; V r{0, 0, 0}; for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { int xx = ((x0 + i) % SW + SW) % SW, yy = max(0, min(SH - 1, y0 + j)); const float *p = &SKY[3 * ((size_t)yy * SW + xx)]; float w = (i ? fx : 1 - fx) * (j ? fy : 1 - fy); r = r + V{p[0], p[1], p[2]} * w; } return r * skyGain; }
static V sky(V d, bool see) { if (SW) { if (d.y > -.002f) return skyPic(d) * (see ? seeGain : 1.f); V a = skyPic({d.x, 0.f, d.z}); return mixv(a, skyGnd, min(1.f, -d.y * 8)); } float t = max(0.f, d.y); V c = d.y >= 0 ? mixv(skyHor, skyTop, powf(min(1.f, t * 1.25f), .55f)) : mixv(skyHor, skyGnd, min(1.f, -d.y * 6));
    if (cloudAmt > 0 && d.y > .015f) { float k = 1 / (d.y + .16f); V q = {d.x * k * 1.15f, d.y * 2.2f, d.z * k * 1.15f}; float n = billow(q) ; float base = vnoise(q.x * .55f + 7, 3.1f, q.z * .55f); float m = (n * .55f + base * .75f) - (1.02f - cloudAmt); m = max(0.f, min(1.f, m * 5.5f)); m = m * m * (3 - 2 * m); m *= min(1.f, (d.y - .015f) * 14);
        V up = q + sunD * .22f; float n2 = billow(up) * .55f + vnoise(up.x * .55f + 7, 3.1f, up.z * .55f) * .75f; float lit = max(0.f, min(1.f, .62f + (n * .55f + base * .75f - n2) * 2.4f)); V cc = mixv(V{.62f, .70f, .86f}, V{1.25f, 1.2f, 1.13f}, lit); c = mixv(c, cc, m * .96f); }
    (void)see; return c; }
static V neutral(V c) { const float sc = .8f - .04f, ds = .15f; float x = min(c.x, min(c.y, c.z)); float o = x < .08f ? x - 6.25f * x * x : .04f; c = c - V{o, o, o}; float p = max(c.x, max(c.y, c.z)); if (p < sc) return c; float d = 1 - sc; float np = 1 - d * d / (p + d - sc); c = c * (np / p); float g = 1 - 1 / (ds * (p - np) + 1); return mixv(c, V{np, np, np}, g); }
// URP 17's grading as the game has it (GameGrade): exposure .3, contrast 28, saturation 26, then its Neutral tone map
static float logc(float x) { return x > .010591f ? .247190f * log10f(5.555556f * x + .052272f) + .385537f : 5.367655f * x + .092809f; }
static float unlogc(float x) { return x > .1496582f ? (powf(10.f, (x - .385537f) / .247190f) - .052272f) / 5.555556f : (x - .092809f) / 5.367655f; }
static float ntm(float x) { const float a = .2f, b = .29f, c = .24f, d = .272f, e = .02f, f = .3f; return (x * (a * x + c * b) + d * e) / (x * (a * x + b) + d * f) - e / f; }
static V urp(V c) { float *q = &c.x; for (int i = 0; i < 3; i++) q[i] = max(0.f, unlogc((logc(max(0.f, q[i]) * 1.2311f) - .4135884f) * 1.28f + .4135884f)); float y = c.x * .2126729f + c.y * .7151522f + c.z * .0721750f; const float ws = 1 / ntm(5.3f);
    for (int i = 0; i < 3; i++) q[i] = ntm(max(0.f, y + (q[i] - y) * 1.26f) * ws) * ws; return c; }
static V onb(V n, float x, float y, float z) { V a = fabsf(n.x) > .9f ? V{0, 1, 0} : V{1, 0, 0}; V t = norm(cross(a, n)), b = cross(n, t); return norm(t * x + b * y + n * z); }
struct Px { V c, alb, n; float z; };
static V radiance(V o, V d, Rng &r, Px *aux) {
    V L{0, 0, 0}, th{1, 1, 1}; float dist0 = 0;
    for (int b = 0; b <= BOUNCE; b++) { Hit h; if (!trace(o, d, 1e6f, h, false)) { V s = sky(d, b == 0); if (b == 0) { if (aux) { aux->alb = V{1, 1, 1}; aux->n = V{0, 0, 0}; aux->z = 1e6f; } return s; } L = L + th * s; break; }
        int t = h.tri; const Mat &m = M[TM[t]]; float w = 1 - h.u - h.v; V ng = norm(cross(P[3 * t + 1] - P[3 * t], P[3 * t + 2] - P[3 * t])); V n = norm(N[3 * t] * w + N[3 * t + 1] * h.u + N[3 * t + 2] * h.v); V al = C[3 * t] * w + C[3 * t + 1] * h.u + C[3 * t + 2] * h.v;
        if (m.tex >= 0 || m.ntex >= 0) { float u = UV[6 * t] * w + UV[6 * t + 2] * h.u + UV[6 * t + 4] * h.v, v = UV[6 * t + 1] * w + UV[6 * t + 3] * h.u + UV[6 * t + 5] * h.v; if (m.tex >= 0) al = al * texel(T[m.tex], u, v);
            if (m.ntex >= 0) { V q = texel(T[m.ntex], u, v); float nx = (q.x * 2 - 1) * m.nscale, ny = (q.y * 2 - 1) * m.nscale; V e1 = P[3 * t + 1] - P[3 * t], e2 = P[3 * t + 2] - P[3 * t]; float u1 = UV[6 * t + 2] - UV[6 * t], v1 = UV[6 * t + 3] - UV[6 * t + 1], u2 = UV[6 * t + 4] - UV[6 * t], v2 = UV[6 * t + 5] - UV[6 * t + 1]; float det = u1 * v2 - u2 * v1; if (fabsf(det) > 1e-14f) { V tg = (e1 * v2 - e2 * v1) * (1 / det), bt = (e2 * u1 - e1 * u2) * (1 / det); tg = norm(tg - n * dot(tg, n)); V b2 = cross(n, tg); if (dot(b2, bt) < 0) b2 = b2 * -1.f; float nz = sqrtf(max(.05f, 1 - nx * nx - ny * ny)); n = norm(tg * nx + b2 * ny + n * nz); } } }
        if (b > 0 && m.pad > 0) { float y = al.x * .3f + al.y * .55f + al.z * .15f; al = mixv(al, V{y * 1.06f, y, y * .92f}, m.pad); }   // the game's light has no coloured bounce
        if (dot(ng, d) > 0) ng = ng * -1.f; if (dot(n, ng) < 0) n = n - ng * (2 * dot(n, ng)); if (dot(n, d) > -.02f) n = norm(n - d * (dot(n, d) + .03f));
        V p = o + d * h.t; if (b == 0) { dist0 = h.t; if (aux) { aux->alb = al; aux->n = n; aux->z = h.t; } }
        if (m.emit > 0) L = L + th * al * m.emit;
        V dif = al * (1 - m.metal), f0 = V{.04f, .04f, .04f} * m.spec * (1 - m.metal) + al * m.metal;
        V po = p + ng * (1e-3f + 2e-5f * h.t);
        // the sun: a soft disc
        { float a = 6.2831853f * r.f(), q = sunR * sqrtf(r.f()); V sd = onb(sunD, cosf(a) * q, sinf(a) * q, 1); float c = dot(n, sd); if (c > 0 && dot(ng, sd) > 0) { Hit s; if (!trace(po, sd, 1e6f, s, true)) { V hv = norm(sd - d); float nh = max(0.f, dot(n, hv)), nv = max(.05f, -dot(n, d)), vh = max(0.f, dot(sd, hv)); float a2 = m.rough * m.rough; a2 *= a2; float D = a2 / (3.14159265f * powf(nh * nh * (a2 - 1) + 1, 2)); float k = (m.rough + 1) * (m.rough + 1) / 8; float G = 1 / ((c * (1 - k) + k) * (nv * (1 - k) + k)); V F = f0 + (V{1, 1, 1} - f0) * powf(1 - vh, 5) * m.spec; V sp = F * min(12.f, D * G * .25f); L = L + th * sunC * (dif * (1 / 3.14159265f) + sp) * c; } } }
        if (b == 0 && fillC.x > 0) { float c = dot(n, fillD); Hit s; if (c > 0 && dot(ng, fillD) > 0 && !trace(po, onb(fillD, .5f * (r.f() - .5f), .5f * (r.f() - .5f), 1), 1.2f, s, true)) L = L + th * fillC * dif * (c / 3.14159265f); }   // Unity's second light: no shadow of its own, the contact shade stands in for baked occlusion
        if (b == BOUNCE) break;
        float pm = m.metal > .5f ? 1.f : .0f; if (r.f() < pm) { V rf = d - n * (2 * dot(d, n)); float a = 6.2831853f * r.f(), q = m.rough * m.rough * sqrtf(r.f()) * 1.4f; d = onb(norm(rf), cosf(a) * q, sinf(a) * q, 1); if (dot(d, ng) < 0) d = d - ng * (2 * dot(d, ng)); th = th * f0; }
        else { float a = 6.2831853f * r.f(), q = sqrtf(r.f()); d = onb(n, cosf(a) * q, sinf(a) * q, sqrtf(max(0.f, 1 - q * q))); if (dot(d, ng) < 0) d = d - ng * (2 * dot(d, ng)); th = th * dif; }
        o = po; if (b > 1) { float pp = max(th.x, max(th.y, th.z)); if (pp < .5f) { if (r.f() > pp * 2) break; th = th * (1 / (pp * 2)); } } }
    if (fogD < 0 && dist0 > 0) L = mixv(L, fogC, max(0.f, min(1.f, (dist0 - 60) / (-fogD - 60))));   // the game's haze: linear from 60 m
    if (fogD > 0 && dist0 > 0) { float f = 1 - expf(-powf(dist0 / fogD, 1.6f)); L = mixv(L, fogC, f); }
    return L; }
template <class X> static void rd(FILE *f, X *p, size_t n) { if (fread(p, sizeof(X), n, f) != n) { fprintf(stderr, "short read\n"); exit(1); } }
int main(int c, char **v) { for (int i = 0; i < 256; i++) { float x = i / 255.f; s2l[i] = x <= .04045f ? x / 12.92f : powf((x + .055f) / 1.055f, 2.4f); }
    FILE *f = fopen(v[1], "rb"); int hd[8]; rd(f, hd, 8); W = hd[0]; H = hd[1]; SPP = hd[2]; BOUNCE = hd[3]; int nt = hd[4], nm = hd[5], nx = hd[6]; float g[40]; rd(f, g, 40);
    cam.o = {g[0], g[1], g[2]}; V tg = {g[3], g[4], g[5]}; float fov = g[6] * .0174532925f; cam.f = norm(tg - cam.o); cam.r = norm(cross(cam.f, V{0, 1, 0})); cam.u = cross(cam.r, cam.f); cam.tany = tanf(fov / 2); cam.tanx = cam.tany * W / H;
    sunD = norm(V{g[7], g[8], g[9]}); sunC = {g[10], g[11], g[12]}; sunR = g[13]; skyTop = {g[14], g[15], g[16]}; skyHor = {g[17], g[18], g[19]}; skyGnd = {g[20], g[21], g[22]}; cloudAmt = g[23]; expo = g[24]; fogD = g[25]; fogC = {g[26], g[27], g[28]}; cloudSeed = g[29]; if (g[30] > 0) seeGain = g[30]; GRADE = g[31] > 0; fillD = norm(V{g[32], g[33], g[34]}); fillC = {g[35], g[36], g[37]};
    P.resize(3 * (size_t)nt); N.resize(3 * (size_t)nt); C.resize(3 * (size_t)nt); UV.resize(6 * (size_t)nt); TM.resize(nt); M.resize(nm); rd(f, P.data(), P.size()); rd(f, N.data(), N.size()); rd(f, C.data(), C.size()); rd(f, UV.data(), UV.size()); rd(f, TM.data(), TM.size()); rd(f, M.data(), M.size());
    for (int i = 0; i < nx; i++) { int q[3]; rd(f, q, 3); Tex t; t.w = q[0]; t.h = q[1]; t.srgb = q[2] & 1; t.d.resize(3 * (size_t)t.w * t.h); rd(f, t.d.data(), t.d.size()); T.push_back(move(t)); AL.push_back({}); if (q[2] & 2) { AL.back().resize((size_t)q[0] * q[1]); rd(f, AL.back().data(), AL.back().size()); } }
    int sk[2]; if (fread(sk, 4, 2, f) == 2 && sk[0] > 0) { SW = sk[0]; SH = sk[1]; float g2[2]; rd(f, g2, 2); skyRot = g2[0]; skyGain = g2[1]; SKY.resize(3 * (size_t)SW * SH); rd(f, SKY.data(), SKY.size()); } fclose(f); for (auto &m : M) MA.push_back(m.tex >= 0 && AL[m.tex].size() ? m.tex : -1);
    build();
    if (c > 4 && !strcmp(v[2], "-rays")) { FILE *q = fopen(v[3], "rb"); int nr; rd(q, &nr, 1); vector<float> R(6 * (size_t)nr); rd(q, R.data(), R.size()); fclose(q); vector<float> O(4 * (size_t)nr); atomic<int> bl{0}; vector<thread> tq; for (int k = 0; k < (int)thread::hardware_concurrency(); k++) tq.emplace_back([&] { for (;;) { int b = bl++; if ((size_t)b * 4096 >= (size_t)nr) return; for (int i = b * 4096; i < min(nr, (b + 1) * 4096); i++) { Hit h; float *r = &R[6 * (size_t)i]; bool ok = trace({r[0], r[1], r[2]}, {r[3], r[4], r[5]}, 1e6f, h, false); float *o = &O[4 * (size_t)i]; o[0] = ok ? h.t : -1.f; o[1] = ok ? (float)h.tri : -1.f; o[2] = h.u; o[3] = h.v; } } }); for (auto &t : tq) t.join(); q = fopen(v[4], "wb"); fwrite(O.data(), 4, O.size(), q); fclose(q); return 0; }
    vector<Px> im((size_t)W * H); atomic<int> row{0}; int th = thread::hardware_concurrency(); vector<thread> ts;
    for (int k = 0; k < th; k++) ts.emplace_back([&] { for (;;) { int y = row++; if (y >= H) return; Rng r{(uint64_t)(y + 1) * 0x9E3779B97F4A7C15ull ^ 0xABCDEF1234567ull}; for (int i = 0; i < 8; i++) r.f();
        for (int x = 0; x < W; x++) { V s{0, 0, 0}, al{0, 0, 0}, nn{0, 0, 0}; float z = 0; for (int i = 0; i < SPP; i++) { float px = (x + r.f()) / W * 2 - 1, py = 1 - (y + r.f()) / H * 2; V d = norm(cam.f + cam.r * (px * cam.tanx) + cam.u * (py * cam.tany)); Px a; V l = radiance(cam.o, d, r, &a); float mx = max(l.x, max(l.y, l.z)); if (!(mx < 1e4f)) l = {0, 0, 0}; else if (mx > 12) l = l * (12 / mx); s = s + l; al = al + a.alb; nn = nn + a.n; z += min(a.z, 1e5f); } float q = 1.f / SPP; im[(size_t)y * W + x] = {s * q, al * q, nn * q, z * q}; } } });
    for (auto &t : ts) t.join();
    // a-trous joint filter on the light alone (colour divided by albedo)
    size_t n = im.size(); vector<V> cur(n), nxt(n); auto sd = [](float a) { return max(a, .02f); }; for (size_t i = 0; i < n; i++) cur[i] = {im[i].c.x / sd(im[i].alb.x), im[i].c.y / sd(im[i].alb.y), im[i].c.z / sd(im[i].alb.z)};
    int passes = hd[7]; const float kw[3] = {.375f, .25f, .0625f};
    for (int ps = 0; ps < passes; ps++) { int step = 1 << ps; float sl = .55f / (1 << ps); atomic<int> rw{0}; vector<thread> t2; for (int k = 0; k < th; k++) t2.emplace_back([&] { for (;;) { int y = rw++; if (y >= H) return; for (int x = 0; x < W; x++) { size_t i = (size_t)y * W + x; if (im[i].z > 9e4f) { nxt[i] = cur[i]; continue; } V s{0, 0, 0}; float ws = 0; float li = cur[i].x * .3f + cur[i].y * .6f + cur[i].z * .1f; for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int xx = x + dx * step, yy = y + dy * step; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue; size_t j = (size_t)yy * W + xx; if (im[j].z > 9e4f) continue; float wn = max(0.f, dot(im[i].n, im[j].n)); wn = powf(wn, 48); float wz = expf(-fabsf(im[i].z - im[j].z) / (im[i].z * .006f * step + 1e-3f)); float lj = cur[j].x * .3f + cur[j].y * .6f + cur[j].z * .1f; float wl = expf(-fabsf(li - lj) / (sl * (.25f + li))); float w = kw[abs(dx)] * kw[abs(dy)] * wn * wz * wl; s = s + cur[j] * w; ws += w; } nxt[i] = ws > 1e-6f ? s * (1 / ws) : cur[i]; } } }); for (auto &t : t2) t.join(); swap(cur, nxt); }
    f = fopen(v[2], "wb"); fprintf(f, "P6\n%d %d\n255\n", W, H); vector<uint8_t> out(3 * n); for (size_t i = 0; i < n; i++) { V l = {cur[i].x * sd(im[i].alb.x), cur[i].y * sd(im[i].alb.y), cur[i].z * sd(im[i].alb.z)}; l = GRADE ? urp(l * expo) : neutral(l * expo); float q[3] = {l.x, l.y, l.z}; for (int k = 0; k < 3; k++) { float a = max(0.f, min(1.f, q[k])); a = a <= .0031308f ? a * 12.92f : 1.055f * powf(a, 1 / 2.4f) - .055f; out[3 * i + k] = (uint8_t)(a * 255 + .5f); } } fwrite(out.data(), 1, out.size(), f); fclose(f); fprintf(stderr, "%d tris %dx%d %d spp\n", nt, W, H, SPP); }
