"""pg_mats: procedural stylized-PBR materials. No photo textures and no noise-made detail.

One master material ("toy") is driven by what the geometry already knows:
  tone -> one step of value / hue / roughness per piece (block, plank, tile)
  var  -> which of up to four colours the piece takes (marble A/B, accents)
  edge -> paler, more polished cut-back edges;  cav -> a warm darker glaze in inner corners
Physical response (gloss, metal, coat, sheen) is set per material and left to the renderer.
The same inputs can be carried into Unity as vertex colours (R tone, G edge, B var, A cav).
"""
import bpy
import math
from pg_core import srgb


class G:
    """A tiny helper to wire shader nodes."""

    def __init__(self, mat):
        self.mat = mat
        self.nt = mat.node_tree
        self.x = -1400

    def node(self, kind, **props):
        n = self.nt.nodes.new(kind)
        self.x += 40
        n.location = (self.x, 0)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def link(self, a, b):
        self.nt.links.new(a, b)

    def val(self, v):
        n = self.node('ShaderNodeValue')
        n.outputs[0].default_value = v
        return n.outputs[0]

    def rgb(self, c):
        n = self.node('ShaderNodeRGB')
        n.outputs[0].default_value = c
        return n.outputs[0]

    def _in(self, sock, v):
        if hasattr(v, 'links') or hasattr(v, 'is_linked'):
            self.link(v, sock)
        else:
            sock.default_value = v

    def math(self, op, a, b=None, c=None, clamp=False):
        n = self.node('ShaderNodeMath', operation=op)
        n.use_clamp = clamp
        self._in(n.inputs[0], a)
        if b is not None:
            self._in(n.inputs[1], b)
        if c is not None:
            self._in(n.inputs[2], c)
        return n.outputs[0]

    def mix(self, fac, a, b, blend='MIX'):
        n = self.node('ShaderNodeMixRGB', blend_type=blend)
        self._in(n.inputs['Fac'], fac)
        self._in(n.inputs['Color1'], a)
        self._in(n.inputs['Color2'], b)
        return n.outputs['Color']

    def attr(self, name, out='Fac'):
        n = self.node('ShaderNodeAttribute', attribute_name=name)
        n.attribute_type = 'GEOMETRY'
        return n.outputs[out]

    def hsv(self, col, h=0.5, s=1.0, v=1.0):
        n = self.node('ShaderNodeHueSaturation')
        self._in(n.inputs['Hue'], h)
        self._in(n.inputs['Saturation'], s)
        self._in(n.inputs['Value'], v)
        self._in(n.inputs['Color'], col)
        return n.outputs['Color']

    def bsdf(self):
        b = self.nt.nodes.get('Principled BSDF')
        if b is None:
            b = self.nt.nodes.new('ShaderNodeBsdfPrincipled')
            out = self.nt.nodes.get('Material Output') or self.nt.nodes.new('ShaderNodeOutputMaterial')
            self.link(b.outputs[0], out.inputs['Surface'])
        return b

    def out(self):
        return self.nt.nodes.get('Material Output') or self.nt.nodes.new('ShaderNodeOutputMaterial')


def _new(name):
    m = bpy.data.materials.get(name)
    if m is not None:
        bpy.data.materials.remove(m)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m


def toy(name, colours, rough=0.5, metal=0.0, tone_val=0.05, tone_hue=0.006, tone_sat=0.0, tone_rough=0.04,
        edge_light=0.18, edge_rough=-0.12, cav_dark=0.25, coat=0.0, coat_rough=0.08, sheen=0.0, sheen_rough=0.5,
        spec=0.5, sss=0.0, mottle=None, edge_tint='#fff3e2', cav_tint='#8a5a4a', emission=0.0, height_shade=None,
        streak=None):
    """The master material. colours: 1 to 4 hex colours picked by `var`.
    mottle (scale, value_amount, rough_amount): a broad soft cloud, for marble only.
    height_shade (z0, z1, amount): a soft darker foot (z0) fading out by z1, as a painter grounds a wall.
    streak (scale_along, scale_across, amount): soft long streaks along the piece's own long axis (wood, cloth weave),
    read from the UV map when the piece has one."""
    m = _new(name)
    g = G(m)
    b = g.bsdf()
    tone = g.attr('tone')
    t2 = g.math('MULTIPLY', g.math('SUBTRACT', tone, 0.5), 2.0)          # -1 .. 1
    cols = [srgb(c) for c in colours]
    col = g.rgb(cols[0])
    if len(cols) > 1:
        var = g.attr('var')
        for i in range(1, len(cols)):
            col = g.mix(g.math('GREATER_THAN', var, i - 0.5), col, g.rgb(cols[i]))
    h = g.math('ADD', 0.5, g.math('MULTIPLY', t2, tone_hue))
    s = g.math('ADD', 1.0, g.math('MULTIPLY', t2, tone_sat))
    v = g.math('ADD', 1.0, g.math('MULTIPLY', t2, tone_val))
    rough_s = g.math('ADD', rough, g.math('MULTIPLY', t2, tone_rough))
    if mottle is not None:
        sc, va, ra = mottle
        tc = g.node('ShaderNodeTexCoord')
        nz = g.node('ShaderNodeTexNoise')
        nz.inputs['Scale'].default_value = sc
        nz.inputs['Detail'].default_value = 1.5
        nz.inputs['Roughness'].default_value = 0.45
        g.link(tc.outputs['Object'], nz.inputs['Vector'])
        c2 = g.math('MULTIPLY', g.math('SUBTRACT', nz.outputs['Fac'], 0.5), 2.0)
        v = g.math('ADD', v, g.math('MULTIPLY', c2, va))
        rough_s = g.math('ADD', rough_s, g.math('MULTIPLY', c2, ra))
    if streak is not None:
        su, sv, amt = streak
        tc = g.node('ShaderNodeTexCoord')
        mp = g.node('ShaderNodeMapping')
        mp.inputs['Scale'].default_value = (su, sv, 1.0)
        g.link(tc.outputs['UV'], mp.inputs['Vector'])
        off = g.node('ShaderNodeVectorMath', operation='ADD')
        g.link(mp.outputs['Vector'], off.inputs[0])
        cmb = g.node('ShaderNodeCombineXYZ')
        g.link(g.math('MULTIPLY', tone, 37.0), cmb.inputs['X'])
        g.link(g.math('MULTIPLY', tone, 91.0), cmb.inputs['Y'])
        g.link(cmb.outputs[0], off.inputs[1])
        nz = g.node('ShaderNodeTexNoise')
        nz.noise_dimensions = '2D'
        nz.inputs['Scale'].default_value = 1.0
        nz.inputs['Detail'].default_value = 1.0
        nz.inputs['Roughness'].default_value = 0.4
        g.link(off.outputs[0], nz.inputs['Vector'])
        c2 = g.math('MULTIPLY', g.math('SUBTRACT', nz.outputs['Fac'], 0.5), 2.0)
        v = g.math('ADD', v, g.math('MULTIPLY', c2, amt))
        rough_s = g.math('ADD', rough_s, g.math('MULTIPLY', c2, amt * 0.6))
    if height_shade is not None:
        z0, z1, amt = height_shade
        geo = g.node('ShaderNodeNewGeometry')
        sep = g.node('ShaderNodeSeparateXYZ')
        g.link(geo.outputs['Position'], sep.inputs[0])
        mr = g.node('ShaderNodeMapRange')
        mr.interpolation_type = 'SMOOTHSTEP'
        g.link(sep.outputs['Z'], mr.inputs[0])
        mr.inputs[1].default_value = z0
        mr.inputs[2].default_value = z1
        mr.inputs[3].default_value = 1.0 - amt
        mr.inputs[4].default_value = 1.0
        v = g.math('MULTIPLY', v, mr.outputs[0])
    col = g.hsv(col, h, s, v)
    edge = g.attr('edge')
    cav = g.attr('cav')
    if edge_light:
        col = g.mix(g.math('MULTIPLY', edge, edge_light), col, g.rgb(srgb(edge_tint)))
    if cav_dark:
        col = g.mix(g.math('MULTIPLY', cav, cav_dark), col, g.rgb(srgb(cav_tint)), blend='MULTIPLY')
    rough_s = g.math('ADD', rough_s, g.math('MULTIPLY', edge, edge_rough))
    rough_s = g.math('MAXIMUM', g.math('MINIMUM', rough_s, 1.0), 0.03)
    g.link(col, b.inputs['Base Color'])
    g.link(rough_s, b.inputs['Roughness'])
    b.inputs['Metallic'].default_value = metal
    b.inputs['Specular IOR Level'].default_value = spec
    if coat:
        b.inputs['Coat Weight'].default_value = coat
        b.inputs['Coat Roughness'].default_value = coat_rough
    if sheen:
        b.inputs['Sheen Weight'].default_value = sheen
        b.inputs['Sheen Roughness'].default_value = sheen_rough
    if sss:
        b.inputs['Subsurface Weight'].default_value = sss
        b.inputs['Subsurface Radius'].default_value = (0.05, 0.03, 0.02)
        b.inputs['Subsurface Scale'].default_value = 0.2
    if emission:
        g.link(col, b.inputs['Emission Color'])
        b.inputs['Emission Strength'].default_value = emission
    return m


def ashlar(name, colour, joint='#b89c84', brick=(1.2, 0.6), rough=0.58, tone_val=0.045, tone_hue=0.006,
           joint_w=0.012, groove=0.004, height_shade=None, tone_rough=0.05):
    """Cut-stone walling drawn by rule on the wall's own (u, z) coordinates in metres (its UV map): courses of equal
    height, half-lap bond, one tone step per block, a tight soft joint that is also a groove in the normal."""
    m = _new(name)
    g = G(m)
    b = g.bsdf()
    tc = g.node('ShaderNodeTexCoord')
    br = g.node('ShaderNodeTexBrick')
    br.offset = 0.5
    br.offset_frequency = 2
    br.squash = 1.0
    br.inputs['Color1'].default_value = (0, 0, 0, 1)
    br.inputs['Color2'].default_value = (1, 1, 1, 1)
    br.inputs['Mortar'].default_value = (0.5, 0.5, 0.5, 1)
    br.inputs['Scale'].default_value = 1.0
    br.inputs['Mortar Size'].default_value = joint_w
    br.inputs['Mortar Smooth'].default_value = 1.0
    br.inputs['Bias'].default_value = 0.0
    br.inputs['Brick Width'].default_value = brick[0]
    br.inputs['Row Height'].default_value = brick[1]
    g.link(tc.outputs['UV'], br.inputs['Vector'])
    sepc = g.node('ShaderNodeSeparateColor')
    g.link(br.outputs['Color'], sepc.inputs[0])
    t2 = g.math('MULTIPLY', g.math('SUBTRACT', sepc.outputs[0], 0.5), 2.0)
    fac = br.outputs['Fac']                                   # 1 in the joint
    v = g.math('ADD', 1.0, g.math('MULTIPLY', t2, tone_val))
    h = g.math('ADD', 0.5, g.math('MULTIPLY', t2, tone_hue))
    if height_shade is not None:
        z0, z1, amt = height_shade
        geo = g.node('ShaderNodeNewGeometry')
        sep = g.node('ShaderNodeSeparateXYZ')
        g.link(geo.outputs['Position'], sep.inputs[0])
        mr = g.node('ShaderNodeMapRange')
        mr.interpolation_type = 'SMOOTHSTEP'
        g.link(sep.outputs['Z'], mr.inputs[0])
        mr.inputs[1].default_value = z0
        mr.inputs[2].default_value = z1
        mr.inputs[3].default_value = 1.0 - amt
        mr.inputs[4].default_value = 1.0
        v = g.math('MULTIPLY', v, mr.outputs[0])
    col = g.hsv(g.rgb(srgb(colour)), h, 1.0, v)
    col = g.mix(fac, col, g.rgb(srgb(joint)))
    rough_s = g.math('ADD', g.math('ADD', rough, g.math('MULTIPLY', t2, tone_rough)), g.math('MULTIPLY', fac, 0.2))
    bump = g.node('ShaderNodeBump')
    bump.inputs['Strength'].default_value = 1.0
    bump.inputs['Distance'].default_value = groove
    g.link(g.math('SUBTRACT', 1.0, fac), bump.inputs['Height'])
    g.link(col, b.inputs['Base Color'])
    g.link(rough_s, b.inputs['Roughness'])
    g.link(bump.outputs['Normal'], b.inputs['Normal'])
    return m


def cloth(name, base, trim, mask_image=None, rough=0.82, sheen=0.6, trim_metal=0.35, trim_rough=0.45, relief=0.0015,
          tone_val=0.03, second=None):
    """Woven cloth with a drawn emblem and border: the mask image's red channel picks the trim colour (gold thread),
    its green channel a second cloth colour. The trim also stands a little proud (bump)."""
    m = _new(name)
    g = G(m)
    b = g.bsdf()
    tone = g.attr('tone')
    t2 = g.math('MULTIPLY', g.math('SUBTRACT', tone, 0.5), 2.0)
    col = g.hsv(g.rgb(srgb(base)), 0.5, 1.0, g.math('ADD', 1.0, g.math('MULTIPLY', t2, tone_val)))
    rough_s = g.val(rough)
    metal = g.val(0.0)
    if mask_image is not None:
        tc = g.node('ShaderNodeTexCoord')
        im = g.node('ShaderNodeTexImage')
        im.image = mask_image
        im.extension = 'EXTEND'
        g.link(tc.outputs['UV'], im.inputs['Vector'])
        sep = g.node('ShaderNodeSeparateColor')
        g.link(im.outputs['Color'], sep.inputs[0])
        r, gg = sep.outputs[0], sep.outputs[1]
        if second is not None:
            col = g.mix(gg, col, g.rgb(srgb(second)))
        col = g.mix(r, col, g.rgb(srgb(trim)))
        rough_s = g.mix(r, rough_s, g.val(trim_rough))
        metal = g.math('MULTIPLY', r, trim_metal)
        bump = g.node('ShaderNodeBump')
        bump.inputs['Strength'].default_value = 1.0
        bump.inputs['Distance'].default_value = relief
        g.link(r, bump.inputs['Height'])
        g.link(bump.outputs['Normal'], b.inputs['Normal'])
    g.link(col, b.inputs['Base Color'])
    g.link(rough_s, b.inputs['Roughness'])
    g.link(metal, b.inputs['Metallic'])
    b.inputs['Sheen Weight'].default_value = sheen
    b.inputs['Sheen Roughness'].default_value = 0.45
    return m


def glow(name, colour, strength, camera_strength=None):
    """A light-giving surface. camera_strength: how bright the camera sees it, when that should differ from the
    light it gives (a lantern glass that lights the wall softly but reads as a bright warm lamp)."""
    m = _new(name)
    g = G(m)
    nt = g.nt
    for n in list(nt.nodes):
        if n.type == 'BSDF_PRINCIPLED':
            nt.nodes.remove(n)
    em = g.node('ShaderNodeEmission')
    em.inputs['Color'].default_value = srgb(colour)
    if camera_strength is None:
        em.inputs['Strength'].default_value = strength
    else:
        lp = g.node('ShaderNodeLightPath')
        s = g.math('ADD', g.math('MULTIPLY', lp.outputs['Is Camera Ray'], camera_strength - strength), strength)
        g.link(s, em.inputs['Strength'])
    g.link(em.outputs[0], g.out().inputs['Surface'])
    return m


def backdrop(name, image=None, colour='#9fd0ff', strength=1.0):
    """What the camera sees through a window: a painted card that gives no light and takes none."""
    m = _new(name)
    g = G(m)
    nt = g.nt
    for n in list(nt.nodes):
        if n.type == 'BSDF_PRINCIPLED':
            nt.nodes.remove(n)
    em = g.node('ShaderNodeEmission')
    em.inputs['Strength'].default_value = strength
    if image is not None:
        tc = g.node('ShaderNodeTexCoord')
        im = g.node('ShaderNodeTexImage')
        im.image = image
        im.extension = 'REPEAT'
        g.link(tc.outputs['UV'], im.inputs['Vector'])
        g.link(im.outputs['Color'], em.inputs['Color'])
    else:
        em.inputs['Color'].default_value = srgb(colour)
    g.link(em.outputs[0], g.out().inputs['Surface'])
    return m


def clay(name='MAT_Clay', colour='#cfc8be'):
    m = _new(name)
    g = G(m)
    b = g.bsdf()
    b.inputs['Base Color'].default_value = srgb(colour)
    b.inputs['Roughness'].default_value = 0.75
    return m


def world(top='#5fb0f5', horizon='#cfe6ff', ground='#d8c8b0', light=1.0, seen=1.0):
    """The sky as light: a soft gradient. `light` is how strongly it lights the room, `seen` how bright the camera
    and mirrors see it."""
    w = bpy.data.worlds.new('WORLD_Sky')
    w.use_nodes = True
    nt = w.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputWorld')
    bg = nt.nodes.new('ShaderNodeBackground')
    geo = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(geo.outputs['Generated'], sep.inputs[0])
    up = nt.nodes.new('ShaderNodeMapRange')
    up.interpolation_type = 'SMOOTHSTEP'
    nt.links.new(sep.outputs['Z'], up.inputs[0])
    up.inputs[1].default_value = 0.0
    up.inputs[2].default_value = 0.6
    mix1 = nt.nodes.new('ShaderNodeMixRGB')
    nt.links.new(up.outputs[0], mix1.inputs['Fac'])
    mix1.inputs['Color1'].default_value = srgb(horizon)
    mix1.inputs['Color2'].default_value = srgb(top)
    dn = nt.nodes.new('ShaderNodeMapRange')
    nt.links.new(sep.outputs['Z'], dn.inputs[0])
    dn.inputs[1].default_value = 0.0
    dn.inputs[2].default_value = -0.08
    mix2 = nt.nodes.new('ShaderNodeMixRGB')
    nt.links.new(dn.outputs[0], mix2.inputs['Fac'])
    nt.links.new(mix1.outputs[0], mix2.inputs['Color1'])
    mix2.inputs['Color2'].default_value = srgb(ground)
    lp = nt.nodes.new('ShaderNodeLightPath')
    st = nt.nodes.new('ShaderNodeMath')
    st.operation = 'MULTIPLY_ADD'
    nt.links.new(lp.outputs['Is Camera Ray'], st.inputs[0])
    st.inputs[1].default_value = seen - light
    st.inputs[2].default_value = light
    nt.links.new(mix2.outputs[0], bg.inputs['Color'])
    nt.links.new(st.outputs[0], bg.inputs['Strength'])
    nt.links.new(bg.outputs[0], out.inputs['Surface'])
    bpy.context.scene.world = w
    return w
