# Sword skins Set3: one material for the whole sword. What a point is made of comes from vertex fields
# (lac / shl / prl: > 0 = that material, silver otherwise) or, where use_img is 1 (blade), from the sheet's class image.
import bpy
def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(n, ident, out=False): return next(s for s in (n.outputs if out else n.inputs) if s.identifier == ident)
C = dict(silver=(0.90, 0.905, 0.92), lac=(0.0002, 0.0002, 0.0003), pearl=(0.93, 0.90, 0.87))
def make(name, col_img, fld_img, opt=None, sheen_img=None, tint_img=None):
    o = dict(ao=0.95, ao_d=0.014, shell_gain=0.93, shell_sat=1.05, r_silver=0.30, r_lac=0.16, r_shell=0.42, m_shell=0.0); o.update(opt or {})
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N = nt.nodes; K = nt.links.new
    def val(v): n = N.new("ShaderNodeValue"); n.outputs[0].default_value = v; return n.outputs[0]
    def rgb(v): n = N.new("ShaderNodeRGB"); n.outputs[0].default_value = (*v, 1); return n.outputs[0]
    def math(op, a, b=None):
        n = N.new("ShaderNodeMath"); n.operation = op
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: K(v, n.inputs[i])
        return n.outputs[0]
    def mix(kind, f, a, b, blend='MIX'):
        n = N.new("ShaderNodeMix"); n.data_type = kind; t = "Color" if kind == 'RGBA' else "Float"
        if kind == 'RGBA': n.blend_type = blend
        for ident, v in (("Factor_Float", f), ("A_" + t, a), ("B_" + t, b)):
            s = sock(n, ident)
            if isinstance(v, bpy.types.NodeSocket): K(v, s)
            else: s.default_value = v
        return sock(n, "Result_" + t, True)
    def attr(a): n = N.new("ShaderNodeAttribute"); n.attribute_name = a; return n.outputs["Fac"]
    uv = N.new("ShaderNodeUVMap"); uv.uv_map = "sheet"
    def tex(img, nc): n = N.new("ShaderNodeTexImage"); n.image = img; n.extension = 'EXTEND'; img.colorspace_settings.name = "Non-Color" if nc else "sRGB"; K(uv.outputs[0], n.inputs[0]); return n
    ct = tex(col_img, False); col_img.alpha_mode = 'CHANNEL_PACKED'; ft = tex(fld_img, True); sp = N.new("ShaderNodeSeparateColor"); K(ft.outputs[0], sp.inputs[0]); use = attr("use_img")
    def fac(a, img):                                       # a signed field in sword lengths -> crisp edge, or the image
        n = N.new("ShaderNodeMapRange"); K(attr(a), n.inputs[0]); n.inputs["From Min"].default_value = -0.0004; n.inputs["From Max"].default_value = 0.0004
        return mix('FLOAT', use, n.outputs[0], img)
    fl, fs, fp = fac("lac", sp.outputs[0]), fac("shl", sp.outputs[1]), fac("prl", sp.outputs[2])
    fs = math('MULTIPLY', fs, math('SUBTRACT', 1.0, attr("nosh")))
    fi = math('MULTIPLY', use, ft.outputs[1])              # silver inlay on the blade panel (alpha)
    fl = math('MULTIPLY', fl, math('SUBTRACT', 1.0, fi))
    hs = N.new("ShaderNodeHueSaturation"); hs.inputs["Saturation"].default_value = o["shell_sat"]; hs.inputs["Value"].default_value = o["shell_gain"]; K(ct.outputs[0], hs.inputs["Color"])
    # drawn shading of the carved silver (sheet), only where the surface was cut from the sheet or a part asks for it
    ng = N.new("ShaderNodeNewGeometry"); nx = N.new("ShaderNodeSeparateXYZ"); K(ng.outputs["Normal"], nx.inputs[0]); fr = N.new("ShaderNodeMapRange"); fa = math('ABSOLUTE', math('ADD', math('MULTIPLY', nx.outputs[0], attr("ax")), math('MULTIPLY', nx.outputs[1], attr("ay")))); K(fa, fr.inputs[0]); fr.inputs["From Min"].default_value = 0.08; fr.inputs["From Max"].default_value = 0.35
    front = fr.outputs[0]                                    # walls that turn away from the sheet: plain metal, no stretched drawing
    shd = mix('FLOAT', math('MULTIPLY', attr("shade"), front), 0.52, math('MULTIPLY', math('MULTIPLY', ct.outputs[1], ct.outputs[1]), 1.25)); shd = math('MULTIPLY', mix('FLOAT', attr("shade"), 0.73, shd), attr("tone")); cs = N.new("ShaderNodeCombineColor")
    for i in range(3): K(shd, cs.inputs[i])
    f3 = N.new("ShaderNodeMapRange"); K(fa, f3.inputs[0]); f3.inputs["From Min"].default_value, f3.inputs["From Max"].default_value = o.get("sheen_from", (0.12, 0.36))
    sh = tex(sheen_img, True); cl = N.new("ShaderNodeCombineColor"); sv = math('MULTIPLY', math('MULTIPLY', sh.outputs[0], sh.outputs[0]), f3.outputs[0])    # the soft light the sheet shows on the lacquer
    tt = tex(tint_img, True); ts = N.new("ShaderNodeSeparateColor"); K(tt.outputs[0], ts.inputs[0])                          # half the hue the sheet shows there (1 = grey)
    for i in range(3): K(math('MAXIMUM', C["lac"][i], math('MULTIPLY', sv, math('MULTIPLY', ts.outputs[i], 2.0))), cl.inputs[i])
    lacq = cl.outputs[0]
    col = mix('RGBA', fl, mix('RGBA', 1.0, mix('RGBA', math('MULTIPLY', attr("shade"), front), rgb(C["silver"]), mix('RGBA', 1.0, tt.outputs[0], (1.8, 1.8, 1.8, 1), 'MULTIPLY')), cs.outputs[0], 'MULTIPLY'), lacq); ao = N.new("ShaderNodeAmbientOcclusion"); ao.samples = 16; ao.inputs["Distance"].default_value = o["ao_d"]
    aop = math('POWER', ao.outputs["AO"], 2.0); drawn = math('MULTIPLY', attr("shade"), front); aop = math('SUBTRACT', 1.0, math('MULTIPLY', math('SUBTRACT', 1.0, aop), math('SUBTRACT', 1.0, math('MULTIPLY', drawn, 0.7))))    # where the sheet already drew the shadow, only a little more
    col = mix('RGBA', aop, mix('RGBA', 1.0, col, (*(1 - o["ao"],) * 3, 1), 'MULTIPLY'), col)
    # shell that turns away from the sheet: the sheet's own shell colours as a pattern in space, nothing stretched
    tc = N.new("ShaderNodeTexCoord"); nz = N.new("ShaderNodeTexNoise"); K(tc.outputs["Object"], nz.inputs["Vector"]); nz.inputs["Scale"].default_value = 42; nz.inputs["Detail"].default_value = 1; nz.inputs["Distortion"].default_value = 0.5
    rp = N.new("ShaderNodeValToRGB"); K(nz.outputs[0], rp.inputs[0]); el = rp.color_ramp.elements; pal = C["nacre"]; el[0].position, el[0].color = 0.32, (*pal[0], 1); el[1].position, el[1].color = 0.68, (*pal[4], 1)
    for p_, c_ in ((0.42, pal[2]), (0.50, pal[1]), (0.58, pal[3])): e_ = el.new(p_); e_.color = (*c_, 1)
    fs2 = N.new("ShaderNodeMapRange"); K(math('SUBTRACT', fa, math('MULTIPLY', attr("nac"), 0.25)), fs2.inputs[0]); fs2.inputs["From Min"].default_value = 0.10; fs2.inputs["From Max"].default_value = 0.36
    hsc = mix('RGBA', fs2.outputs[0], rp.outputs[0], hs.outputs[0]); shc = mix('RGBA', aop, mix('RGBA', 1.0, hsc, (0.45, 0.45, 0.5, 1), 'MULTIPLY'), hsc)
    col = mix('RGBA', fs, col, shc); # pearl: white heart, warm grey rim (front and back alike)
    ge = N.new("ShaderNodeNewGeometry"); sx = N.new("ShaderNodeSeparateXYZ"); K(ge.outputs["Normal"], sx.inputs[0])
    pf = math('ADD', math('MULTIPLY', math('ABSOLUTE', sx.outputs[1]), 0.85), math('ADD', math('MULTIPLY', sx.outputs[2], 0.32), math('MULTIPLY', sx.outputs[0], -0.18)))
    ph = N.new("ShaderNodeMapRange"); K(math('ABSOLUTE', sx.outputs[0]), ph.inputs[0]); ph.inputs["From Min"].default_value = 0.80; ph.inputs["From Max"].default_value = 0.97    # seen from the side a pearl has a white heart too
    pr = N.new("ShaderNodeMapRange"); K(pf, pr.inputs[0]); pr.inputs["From Min"].default_value = 0.25; pr.inputs["From Max"].default_value = 0.92
    col = mix('RGBA', fp, col, mix('RGBA', use, mix('RGBA', pr.outputs[0], rgb((0.50, 0.44, 0.41)), rgb((1.0, 0.985, 0.97))), mix('RGBA', front, mix('RGBA', ph.outputs[0], rgb((0.60, 0.55, 0.52)), rgb((0.97, 0.95, 0.93))), mix('RGBA', 1.0, ct.outputs[0], (0.90, 0.90, 0.90, 1), 'MULTIPLY'))))
    dk = N.new("ShaderNodeMapRange"); K(shd, dk.inputs[0]); dk.inputs["From Min"].default_value = 0.03; dk.inputs["From Max"].default_value = 0.22      # what the sheet draws black is no metal: metal seen aslant would turn it grey
    met = mix('FLOAT', fl, dk.outputs[0], 0.0); met = mix('FLOAT', fs, met, o["m_shell"]); met = mix('FLOAT', fp, met, 0.0)
    rgh = mix('FLOAT', fl, mix('FLOAT', drawn, o["r_silver"], 0.48), o["r_lac"]); rgh = mix('FLOAT', fs, rgh, o["r_shell"]); rgh = mix('FLOAT', fp, rgh, 0.34)
    oc = N.new("ShaderNodeMix"); oc.data_type = 'RGBA'; oc.name = "OUT_ALB"; sock(oc, "Factor_Float").default_value = 0; K(col, sock(oc, "A_Color"))
    om = N.new("ShaderNodeMath"); om.name = "OUT_MET"; om.inputs[1].default_value = 0; K(met, om.inputs[0])
    orr = N.new("ShaderNodeMath"); orr.name = "OUT_RGH"; orr.inputs[1].default_value = 0; K(rgh, orr.inputs[0])
    b = principled(m); K(sock(oc, "Result_Color", True), b.inputs["Base Color"]); K(om.outputs[0], b.inputs["Metallic"]); K(orr.outputs[0], b.inputs["Roughness"])
    sl_ = next(i for i in b.inputs if i.name.startswith('Specular IOR')); K(mix('FLOAT', math('MULTIPLY', fl, math('SUBTRACT', 1.0, fs)), mix('FLOAT', fs, mix('FLOAT', dk.outputs[0], 0.02, 0.38), 0.2), mix('FLOAT', front, 0.10, 0.0)), sl_)
    return m
