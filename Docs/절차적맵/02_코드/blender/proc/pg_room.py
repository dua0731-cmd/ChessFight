"""pg_room: the room grammar. A room is written as a short spec (JSON); this module expands it by rule:

  Hall   -> Floor + Wall(left) + Wall(right) + Wall(far) + Wall(near) + Ceiling + Ribs + Dressing + Light + Camera
  Wall   -> BaseCourse + Bay* + Entablature          (a bay = pier + opening; everything on the 0.6 m course lines)
  Bay    -> Pilaster [Banner] + (Window | BlindArch [Lantern])
  Far    -> Door(surround, leaves) + mirrored pairs of (Lantern | Pilaster | Banner | PedestalPot)
  Rib    -> Table(posts, cloth, runner, places, centre line) + Chair* (one per seat, both sides)

Nothing is placed by hand: change a number in the spec (bays, pitch, rib lengths, seed, palette) and the room
follows. The same grammar is meant to carry the other halls of the concept sheet with another spec.
"""
import bpy
import math
from mathutils import Vector
import pg_core as C
import pg_mats as MT
import pg_arch as A
import pg_furn as F
import pg_props as PR
import pg_tex as TX
import pg_render as R

FINISH = {
    'default': dict(bevel=0.012, seg=2),
    'ashlar': dict(bevel=0, smooth=False, edge_attr=False),
    'ashlar_back': dict(bevel=0, smooth=False, edge_attr=False),
    'plain': dict(bevel=0, smooth=False, edge_attr=False),
    'trim': dict(bevel=0.016, seg=2),
    'frame': dict(bevel=0.006, seg=1),
    'door': dict(bevel=0.012, seg=2),
    'wood': dict(bevel=0.016, seg=2),
    'beam': dict(bevel=0.03, seg=2),
    'woodrod': dict(bevel=0),
    'gold': dict(bevel=0.004, seg=2, angle=40.0),
    'silver': dict(bevel=0.0015, seg=1),
    'potgold': dict(bevel=0),
    'potblue': dict(bevel=0),
    'marble': dict(bevel=0.004, seg=1),
    'joint': dict(bevel=0, smooth=False, edge_attr=False),
    'tcloth': dict(bevel=0, solidify=0.006, weld=0.0004),
    'tcloth_top': dict(bevel=0.006, seg=2, mat='tcloth'),
    'runner_top': dict(bevel=0.002, seg=1),
    'runner_drop': dict(bevel=0, solidify=0.005),
    'banner': dict(bevel=0, solidify=0.006, subsurf=1),
    'cushion': dict(bevel=0.03, seg=3),
    'carpet': dict(bevel=0, smooth=False, edge_attr=False),
    'carpet_body': dict(bevel=0.009, seg=3),
    'fringe': dict(bevel=0, edge_attr=False),
    'fruit': dict(bevel=0, edge_attr=False),
    'flower': dict(bevel=0, edge_attr=False),
    'leaf': dict(bevel=0, edge_attr=False),
    'wax': dict(bevel=0.002, seg=1),
    'wick': dict(bevel=0, edge_attr=False),
    'flame': dict(bevel=0, edge_attr=False),
    'lamp': dict(bevel=0, edge_attr=False),
    'backdrop': dict(bevel=0, smooth=False, edge_attr=False),
}


def materials(spec):
    p = spec['palette']
    b = spec.get('banner', {})
    m = {}
    m['ashlar'] = MT.ashlar('M_Ashlar', p['stone'], joint=p['stone_joint'], brick=(spec.get('block', 1.2), A.COURSE),
                            rough=0.6, height_shade=(0.0, 3.2, 0.06))
    m['ashlar_back'] = MT.ashlar('M_AshlarBack', p.get('stone_back', p['stone']), joint=p['stone_joint'], brick=(spec.get('block', 1.2), A.COURSE), rough=0.62)
    m['plain'] = MT.toy('M_Plaster', [p['ceiling']], rough=0.7, edge_light=0, cav_dark=0)
    m['trim'] = MT.toy('M_StoneTrim', [p['stone_trim']], rough=0.52, tone_val=0.04, tone_hue=0.006, edge_light=0.22, cav_dark=0.3,
                       cav_tint=p.get('stone_cav', '#a98672'))
    m['frame'] = MT.toy('M_Frame', [p['frame']], rough=0.42, tone_val=0.0, edge_light=0.15)
    m['door'] = MT.toy('M_DoorWood', [p['door']], rough=0.46, tone_val=0.085, tone_hue=0.008, edge_light=0.22, edge_tint=p['wood_edge'],
                       coat=0.25, coat_rough=0.25)
    m['wood'] = MT.toy('M_Wood', [p['wood']], rough=0.47, tone_val=0.10, tone_hue=0.010, edge_light=0.36, edge_tint=p['wood_edge'],
                       cav_dark=0.4, cav_tint='#2e1810', coat=0.12, coat_rough=0.3)
    m['beam'] = MT.toy('M_Beam', [p['beam']], rough=0.6, tone_val=0.06, edge_light=0.2, edge_tint=p['wood_edge'])
    m['woodrod'] = MT.toy('M_Rod', [p['rod']], rough=0.4, edge_light=0, cav_dark=0, coat=0.3)
    m['gold'] = MT.toy('M_Gold', [p['gold']], rough=0.26, metal=1.0, tone_val=0.035, tone_rough=0.04, edge_light=0.25, edge_tint='#fff2c8',
                       edge_rough=-0.08, cav_dark=0.3, cav_tint='#7a4a1c')
    m['silver'] = MT.toy('M_Silver', [p['silver']], rough=0.22, metal=1.0, tone_val=0.02, tone_rough=0.03, edge_light=0.2, cav_dark=0.2, cav_tint='#6c6f7c')
    m['potgold'] = MT.toy('M_PotGold', [p['pot_gold']], rough=0.3, metal=1.0, tone_val=0.03, edge_light=0, cav_dark=0)
    m['potblue'] = MT.toy('M_PotBlue', [p['pot_blue']], rough=0.25, tone_val=0.03, edge_light=0, cav_dark=0, coat=1.0, coat_rough=0.05)
    fl = spec['floor']
    m['marble'] = MT.toy('M_Marble', [p['marble_a'], p['marble_b'], p['marble_c'], p['marble_d']], rough=fl.get('rough', 0.06),
                         metal=fl.get('metal', 0.0), tone_val=0.035, tone_hue=0.004, tone_rough=fl.get('tone_rough', 0.02), edge_light=0.10,
                         edge_rough=0.08, cav_dark=0, mottle=(0.5, 0.02, 0.012), spec=fl.get('spec', 1.0), coat=fl.get('coat', 0.6), coat_rough=0.02)
    m['joint'] = MT.toy('M_FloorJoint', [p['floor_joint']], rough=0.7, edge_light=0, cav_dark=0)
    m['tcloth'] = MT.toy('M_TableCloth', [p['cloth_white'], p['cloth'], p['thread']], rough=0.78, tone_val=0.0, edge_light=0.0, cav_dark=0.0, sheen=0.35)
    m['runner_top'] = MT.toy('M_Runner', [p['cloth'], p['thread']], rough=0.75, tone_val=0.0, edge_light=0.0, cav_dark=0.0, sheen=0.6)
    m['cushion'] = MT.toy('M_Cushion', [p['cushion']], rough=0.72, tone_val=0.04, edge_light=0.08, edge_tint='#e9c6f5', cav_dark=0.2, cav_tint='#3a1c52', sheen=0.8)
    m['carpet_body'] = MT.toy('M_CarpetBody', [p['carpet_edge']], rough=0.85, edge_light=0.0, cav_dark=0.0, sheen=0.5)
    bw, bl, bt = b.get('w', 1.0), b.get('length', 2.4), b.get('tip', 0.45)
    m['banner'] = MT.cloth('M_Banner', p['banner'], p['thread'], TX.banner_mask('TX_BannerMask', bw, bl, bt, emblem=b.get('emblem', 'fleur'),
                                                                               emblem_h=b.get('emblem_h', 0.72)), sheen=0.7)
    rd = spec.get('runner', {})
    m['runner_drop'] = MT.cloth('M_RunnerDrop', p['cloth'], p['thread'],
                                TX.banner_mask('TX_RunnerMask', rd.get('w', 0.72), rd.get('drop', 0.56), 0.0, emblem=b.get('emblem', 'fleur'),
                                               emblem_h=rd.get('emblem_h', 0.36), emblem_y=rd.get('drop', 0.56) * 0.5, inset=0.03, band=0.035, top_open=True), sheen=0.6)
    m['wax'] = MT.toy('M_Wax', [p['wax']], rough=0.5, tone_val=0.0, edge_light=0.0, cav_dark=0.0, sss=0.6)
    m['wick'] = MT.toy('M_Wick', ['#2a1d18'], rough=0.9, edge_light=0, cav_dark=0)
    m['flame'] = MT.glow('M_Flame', p['flame'], spec['light'].get('flame', 8.0))
    m['lamp'] = MT.glow('M_Lamp', p['lamp'], spec['light'].get('lamp', 4.0), camera_strength=spec['light'].get('lamp_seen', 9.0))
    m['fruit'] = MT.toy('M_Fruit', p.get('fruits', ['#d8342c', '#f08a24', '#7a2f8e', '#8fbf3a']), rough=0.3, tone_val=0.06, tone_hue=0.012,
                        edge_light=0, cav_dark=0, coat=0.4, coat_rough=0.1)
    m['fringe'] = MT.toy('M_Fringe', [p['thread']], rough=0.6, tone_val=0.08, edge_light=0, cav_dark=0, sheen=0.4)
    for side in ('left', 'right'):                         # a side wall may hang its own size of banner
        ob = spec['walls'].get(side, {}).get('banner')
        if ob:
            bb = dict(b)
            bb.update(ob)
            m['banner_' + side] = MT.cloth('M_Banner_' + side, p['banner'], p['thread'],
                                           TX.banner_mask('TX_BannerMask_' + side, bb['w'], bb['length'], bb['tip'], emblem=bb.get('emblem', 'fleur'),
                                                          emblem_h=bb.get('emblem_h', 0.72), inset=bb.get('inset', 0.045), band=bb.get('band', 0.05)), sheen=0.7)
            FINISH['banner_' + side] = FINISH['banner']
    m['flower'] = MT.toy('M_Flower', p['flowers'], rough=0.55, tone_val=0.06, tone_hue=0.012, edge_light=0, cav_dark=0, sss=0.2)
    m['leaf'] = MT.toy('M_Leaf', p['leaves'], rough=0.45, tone_val=0.08, tone_hue=0.01, edge_light=0, cav_dark=0)
    m['pawn'] = MT.toy('M_Pawn', [p['pawn']], rough=0.28, tone_val=0, edge_light=0, cav_dark=0, coat=0.5, coat_rough=0.08, sss=0.15)
    m['pawn_dark'] = MT.toy('M_PawnDark', [p['pawn_dark']], rough=0.32, tone_val=0, edge_light=0, cav_dark=0, coat=0.4)
    m['pawn_eye'] = MT.toy('M_PawnEye', ['#121214'], rough=0.2, edge_light=0, cav_dark=0)
    m['pawn_shine'] = MT.toy('M_PawnShine', ['#ffffff'], rough=0.3, edge_light=0, cav_dark=0)
    m['pawn_cheek'] = MT.toy('M_PawnCheek', ['#f3a7a0'], rough=0.5, edge_light=0, cav_dark=0)
    m['scarf_blue'] = MT.toy('M_ScarfBlue', [p['team_a']], rough=0.5, edge_light=0, cav_dark=0, sheen=0.4)
    m['scarf_red'] = MT.toy('M_ScarfRed', [p['team_b']], rough=0.5, edge_light=0, cav_dark=0, sheen=0.4)
    return m


def carpet_material(name, spec, w, l, emblem=None):
    p = spec['palette']
    return MT.cloth(name, p['carpet'], p['thread'], TX.carpet_mask('TX_' + name, w, l, emblem=emblem, emblem_h=min(w, l) * 0.34), rough=0.88, sheen=0.5, trim_metal=0.15, trim_rough=0.6, relief=0.001)


# ------------------------------------------------------------------ walls
def side_wall(spec, col, mats, rng, side):
    """A long wall of bays: pier, opening, pier, opening ... Returns lantern light positions (world)."""
    h = spec['hall']
    W, n, pitch, margin, H, ZE = h['w'], h['bays'], h['pitch'], h['margin'], h['h'], h['entablature']
    L = n * pitch + 2 * margin
    ws = spec['walls'][side]
    o = ws['opening']
    P = A.Parts('Wall_' + side)
    M = (C.T(-W / 2, 0, 0) @ C.Rz(math.radians(90))) if side == 'left' else (C.T(W / 2, L, 0) @ C.Rz(math.radians(-90)))
    ops = [A.opening(margin + (k + 0.5) * pitch, o['w'], o['sill'], o['spring'], kind=o['kind']) for k in range(n)]
    thick = h.get('wall', 0.6)
    A.wall_face(P, L, H, ops)
    lights = []
    for k, op in enumerate(ops):
        r = rng.child('op%d' % k)
        if o['kind'] == 'window':
            A.reveal(P, op, thick, tone=r.tone())
            A.window_frame(P, op, thick * 0.62, r, row=o.get('row', 0.78))
        else:
            A.reveal(P, op, o.get('depth', 0.3), tone=r.tone(), back='ashlar_back')
            for item in o.get('inside', []):
                if item == 'lantern':                    # built at the wall face, then set back onto the recess
                    tmp = A.Parts('tmp')
                    pos = PR.lantern(tmp, op['u'], o.get('lantern_z', 2.7), r.child('lan'), off=0.24, scale=o.get('lantern_scale', 1.15))
                    back = C.T(0, o.get('depth', 0.3), 0)
                    for key, part in tmp.d.items():
                        P[key].merge(part, back)
                        part.bm.free()
                    lights.append(M @ back @ Vector(pos))
        A.surround(P, op, r.child('sur'), width=o.get('surround', 0.24), proj=0.07)
        A.sill(P, op, thick if o['kind'] == 'window' else o.get('depth', 0.3), tone=r.tone())
    piers = [margin + k * pitch for k in range(n + 1)]
    pw = ws.get('pilaster_w', 1.2)
    pd = ws.get('pilaster_d', 0.13)
    for k, u in enumerate(piers):
        r = rng.child('pier%d' % k)
        if 'pilaster' in ws['pier']:
            A.pilaster(P, u, ZE, r, width=pw, depth=pd)
        if 'banner' in ws['pier']:
            b = dict(spec.get('banner', {}))
            b.update(ws.get('banner', {}))
            PR.banner(P, u, b.get('top', 5.3), r.child('ban'), w=b.get('w', 1.0), length=b.get('length', 2.4), tip=b.get('tip', 0.45), off=pd + 0.11,
                      key=('banner_' + side) if ws.get('banner') else 'banner')
    A.entablature(P, 0, L, ZE, rng.child('ent'))
    A.course(P, 0, L, 0, A.COURSE, rng.child('base'), skip=[(u - pw / 2 - 0.1, u + pw / 2 + 0.1) for u in piers])
    P.build(col, mats, FINISH, M=M)
    return lights, L


def far_wall(spec, col, mats, rng, L):
    h = spec['hall']
    W, H, ZE = h['w'], h['h'], h['entablature']
    fw = spec['walls']['far']
    d = fw['door']
    P = A.Parts('Wall_far')
    M = C.T(-W / 2, L, 0)
    cu = W / 2
    door = A.opening(cu, d['w'], 0.0, d['spring'], rise=d['rise'], kind='door')
    A.wall_face(P, W, H, [door])
    A.reveal(P, door, 0.6, tone=rng.tone())
    A.surround(P, door, rng.child('ds0'), width=d.get('surround', 0.5) + 0.22, proj=0.07, voussoirs=9, jamb_stones=3)   # the outer step
    A.surround(P, door, rng.child('ds'), width=d.get('surround', 0.5), proj=0.21, voussoirs=9, jamb_stones=3,
               keystone=(0.2, 0.08), impost=(0.07, 0.06), base=(0.06, 0.05))
    A.door_leaves(P, door, rng.child('door'), y=0.28)
    P['door'].box((cu - d['w'] / 2 - 0.05, 0.42, 0.0), (cu + d['w'] / 2 + 0.05, 0.47, d['spring'] + d['rise'] + 0.05), 0.2)   # no light through the gaps
    lights = []
    skip = [(cu - d['w'] / 2 - 0.62, cu + d['w'] / 2 + 0.62)]
    floor_items = []
    for item in fw.get('sides', []):
        for s in (-1, 1):
            u = cu + s * item['at']
            r = rng.child('%s%d' % (item['put'], s))
            if item['put'] == 'pilaster':
                A.pilaster(P, u, item.get('top', ZE), r, width=item.get('w', 0.72))
                skip.append((u - item.get('w', 0.72) / 2 - 0.1, u + item.get('w', 0.72) / 2 + 0.1))
            elif item['put'] == 'lantern':
                pos = PR.lantern(P, u, item.get('z', 2.7), r)
                lights.append(M @ Vector(pos))
            elif item['put'] == 'banner':
                b = spec.get('banner', {})
                PR.banner(P, u, item.get('top', b.get('top', 5.3)), r, w=b.get('w', 1.0), length=b.get('length', 2.4), tip=b.get('tip', 0.45))
            elif item['put'] == 'pedestal_pot':
                PR.pedestal(P, C.T(u, -item.get('out', 0.75), 0), r, h=item.get('h', 1.1), w=item.get('w', 0.56))
                PR.vase(P, C.T(u, -item.get('out', 0.75), item.get('h', 1.1)) @ C.Rz(r.u(0, C.TAU)), r, key='potblue', scale=item.get('scale', 1.9), heads=19)
    od = d.get('overdoor')
    if od:                                                   # the door's own little entablature, carried by its pilasters
        A.entablature(P, cu - od['half'], cu + od['half'], od['z'], rng.child('overdoor'), scale=od.get('scale', 0.55), piece=1.6)
    for u in (0.36, W - 0.36):                              # corner pilasters close the wall
        A.pilaster(P, u, ZE, rng.child('corner%.1f' % u), width=0.72)
        skip.append((u - 0.5, u + 0.5))
    A.entablature(P, 0, W, ZE, rng.child('ent'))
    A.course(P, 0, W, 0, A.COURSE, rng.child('base'), skip=skip)
    if fw.get('dado', True):                                # a dado course ties the wall together at sill height
        A.course(P, 0, W, 1.06, 1.2, rng.child('dado'), proj=0.05, skip=skip)
    P.build(col, mats, FINISH, M=M)
    return lights


def near_wall(spec, col, mats, rng):
    h = spec['hall']
    W, H, ZE = h['w'], h['h'], h['entablature']
    P = A.Parts('Wall_near')
    A.wall_face(P, W, H, [])
    A.entablature(P, 0, W, ZE, rng.child('ent'))
    A.course(P, 0, W, 0, A.COURSE, rng.child('base'))
    P.build(col, mats, FINISH, M=C.T(W / 2, 0, 0) @ C.Rz(math.radians(180)))


def ceiling(spec, col, mats, rng, L):
    h = spec['hall']
    W, H, n, pitch, margin = h['w'], h['h'], h['bays'], h['pitch'], h['margin']
    P = A.Parts('Ceiling')
    P['plain'].poly([(-W / 2, 0, H), (-W / 2, L, H), (W / 2, L, H), (W / 2, 0, H)])
    for k in range(n + 1):
        y = margin + k * pitch
        P['beam'].box((-W / 2, y - 0.2, H - 0.5), (W / 2, y + 0.2, H + 0.05), rng.tone())
    for x in (-W / 6, W / 6):
        P['beam'].box((x - 0.16, 0, H - 0.32), (x + 0.16, L, H + 0.05), rng.tone())
    P.build(col, mats, FINISH)


# ------------------------------------------------------------------ floor
def floor(spec, col, mats, rng, L):
    h = spec['hall']
    W = h['w']
    f = spec['floor']
    P = A.Parts('Floor')
    cy = L * f.get('medallion_y', 0.6)
    ring = f.get('ring', 4)

    def figure(i, j):
        m = max(abs(i), abs(j))
        if m == 0:
            return 3.0                                  # the centre stone
        if (abs(i), abs(j)) in ((1, 0), (0, 1), (1, 1)):
            return 2.0                                  # a small star round it
        if m == ring:
            return 2.0                                  # one quiet ring of the border stone
        return float((i + j) % 2)
    n = F.floor_diamond(P, (-W / 2, 0, W / 2, L), rng.child('floor'), tile=f.get('tile', 0.85), border=f.get('border', 0.6),
                        centre=(0.0, cy), figure=figure, tilt=f.get('tilt', 0.05), joint=f.get('joint', 0.006))
    objs = P.build(col, mats, FINISH)
    for k, c in enumerate(f.get('carpets', [])):
        PC = A.Parts('Carpet%d' % k)
        y0 = c['y0'] if c['y0'] >= 0 else L + c['y0']
        y1 = c['y1'] if c['y1'] > 0 else L + c['y1']
        w, l = c['w'], y1 - y0
        F.carpet(PC, w, l, rng=rng.child('carpet%d' % k))
        cm = dict(mats)
        cm['carpet'] = carpet_material('Carpet%d' % k, spec, w, l, emblem=c.get('emblem'))
        PC.build(col, cm, FINISH, M=C.T(c.get('x', 0.0), (y0 + y1) / 2, 0))
    return n


# ------------------------------------------------------------------ ribs: tables and chairs
def ribs(spec, col, mats, rng, L):
    h = spec['hall']
    W, pitch, margin = h['w'], h['pitch'], h['margin']
    t = spec['tables']
    protos = {}
    chair_root = None
    count = 0
    for rib in t['ribs']:
        y = margin + (rib['bay'] + 0.5) * pitch
        for s in (-1, 1):
            ln = rib['len']
            key = (ln, (rib['bay'] + (0 if s < 0 else 1)) % t.get('variants', 2))
            x = s * (W / 2 - t.get('wall_gap', 0.9) - ln / 2)
            rot = math.radians(-90 if s < 0 else 90)
            if key not in protos:
                r = rng.child('table%s_%d' % (ln, key[1]))
                P = A.Parts('Table_%s_%d' % (str(ln).replace('.', ''), key[1]))
                seats = rib.get('seats', max(2, int(round((ln - 0.9) / 0.82))))
                info = F.table(P, r, length=ln, seats=seats, ends=(0, 1), lit=t.get('lit', True))
                root = C.empty('TableSet_%s_%d' % (ln, key[1]), col)
                P.build(col, mats, FINISH, parent=root)
                if chair_root is None:
                    PC = A.Parts('Chair')
                    F.chair(PC, rng.child('chair'))
                    chair_root = C.empty('Chair', col)
                    PC.build(col, mats, FINISH, parent=chair_root)
                    first = True
                else:
                    first = False
                for k in range(info['seats']):
                    yy = -(info['seats'] - 1) / 2 * info['pitch'] + k * info['pitch']
                    for sx in (-1, 1):
                        loc = (sx * (info['hx'] + 0.43 + r.u(-0.03, 0.05)), yy + r.u(-0.03, 0.03), 0)
                        rz = math.radians(90 * sx + r.u(-5, 5))
                        if first:
                            chair_root.parent = root
                            chair_root.location = loc
                            chair_root.rotation_euler = (0, 0, rz)
                            first = False
                        else:
                            C.instance(chair_root, col, loc, rz, parent=root)
                root.location = (x, y, 0)
                root.rotation_euler = (0, 0, rot)
                protos[key] = root
            else:
                C.instance(protos[key], col, (x, y, 0), rot)
            count += 1
    return count


# ------------------------------------------------------------------ chandeliers
def chandeliers(spec, col, mats, rng):
    ch = spec.get('chandeliers')
    if not ch:
        return []
    H = spec['hall']['h']
    z = ch.get('z', 4.3)
    P = A.Parts('Chandelier')
    PR.chandelier(P, C.T(0, 0, 0), rng, radius=ch.get('radius', 0.95), candles=ch.get('candles', 8), chain=H - z - 1.5)
    root = C.empty('Chandelier', col)
    P.build(col, mats, FINISH, parent=root)
    out = []
    for k, y in enumerate(ch['at']):
        if k == 0:
            root.location = (ch.get('x', 0.0), y, z)
        else:
            C.instance(root, col, (ch.get('x', 0.0), y, z), rng.u(0, 0.6))
        out.append(Vector((ch.get('x', 0.0), y, z + 0.5)))
    return out


# ------------------------------------------------------------------ light, backdrop, camera
def lighting(spec, col, mats, lights, L, hung=()):
    h = spec['hall']
    W, H = h['w'], h['h']
    li = spec['light']
    MT.world(top=li.get('sky_top', '#5fb0f5'), horizon=li.get('sky_low', '#cfe6ff'), ground=li.get('ground', '#d9c7ad'),
             light=li.get('sky', 1.0), seen=li.get('sky_seen', 1.0))
    sun = R.sun('SUN', li['sun_elev'], li['sun_azim'], li['sun'], colour=tuple(li.get('sun_colour', (1.0, 0.92, 0.78))), angle_deg=li.get('sun_angle', 1.5), col=col)
    skips = li.get('sun_skips', [])
    if skips:
        # the window light on the floor is a designed light: thin furniture named here takes the sun but does not cut
        # the pools (in the game the same job is done by a window light cookie)
        blk = bpy.data.collections.new('SUN_Blockers')
        for o in bpy.data.objects:
            if o.type == 'MESH' and not any(k in o.name for k in skips):
                blk.objects.link(o)
        try:
            sun.light_linking.blocker_collection = blk
        except Exception as exc:
            print('shadow linking not set:', exc)
    if li.get('fill', 0) > 0:
        R.area('FILL_Ceiling', (0, L / 2, H - 0.7), (W * 0.8, L * 0.85), li['fill'], colour=tuple(li.get('fill_colour', (1.0, 0.95, 0.88))), col=col)
    for k, pos in enumerate(hung):
        R.point('CHANDELIER_%d' % k, tuple(pos), li.get('chandelier_watt', 350.0), colour=tuple(li.get('lamp_colour', (1.0, 0.70, 0.40))), radius=0.5, col=col)
    for k, pos in enumerate(lights):
        R.point('LAMP_%d' % k, tuple(pos), li.get('lamp_watt', 60.0), colour=tuple(li.get('lamp_colour', (1.0, 0.70, 0.40))), radius=li.get('lamp_radius', 0.2), col=col)
    # what the windows look out on: a painted card, seen by the camera and mirrored by the floor, giving no light
    if li.get('card', True):
        img = TX.sky_card('TX_SkyCard', top=li.get('card_top', '#74bbf5'), low=li.get('card_low', '#e9f3fc'), seed=spec.get('seed', 1))
        mat = MT.backdrop('M_Backdrop', image=img, strength=li.get('card_strength', 1.0))
        P = C.Part('Backdrop')
        side = -1 if spec['walls']['left']['opening']['kind'] == 'window' else 1
        x = side * (W / 2 + 26)
        y0, y1, z0, z1 = -60.0, L + 220.0, -6.0, 34.0           # long enough for the flattest look through a far window
        rpt = (y1 - y0) / 62.0                                  # the eye line (about 1.9 m) sits at 0.2 of the card
        P.poly([(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)], uvs=[(0, 0.02), (rpt, 0.02), (rpt, 1), (0, 1)])
        o = P.build(col, mat, bevel=0, smooth=False, edge_attr=False)
        o.visible_shadow = False
        o.visible_diffuse = False


def people(spec, col, mats):
    for k, p in enumerate(spec.get('pawns', [])):
        PR.pawn(col, mats, (p['x'], p['y'], 0.0), math.radians(p.get('rot', 180)), scarf='scarf_' + p.get('team', 'blue'),
                stride=p.get('stride', 0.0), name='Pawn%d' % k)


def camera(spec, col):
    c = spec['camera']
    return R.camera('CAM_Main', tuple(c['at']), tuple(c['look']), lens=c.get('lens', 22.0), col=col, shift_y=c.get('shift_y', 0.0))


def build(spec, clay=False):
    C.reset()
    col = C.collection(spec['name'])
    rng = C.Rng(spec.get('seed', 1))
    mats = materials(spec)
    lights_l, L = side_wall(spec, col, mats, rng.child('left'), 'left')
    lights_r, _ = side_wall(spec, col, mats, rng.child('right'), 'right')
    lights_f = far_wall(spec, col, mats, rng.child('far'), L)
    near_wall(spec, col, mats, rng.child('near'))
    ceiling(spec, col, mats, rng.child('ceil'), L)
    tiles = floor(spec, col, mats, rng, L)
    tables_n = tables(spec, col, mats, rng.child('tables'), L)
    people(spec, col, mats)
    hung = chandeliers(spec, col, mats, rng.child('chandelier'))
    lighting(spec, col, mats, lights_l + lights_r + lights_f, L, hung)
    camera(spec, col)
    if clay:
        R.clay_override(MT.clay())
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    info = {'length': L, 'tiles': tiles, 'tables': tables_n, 'objects': len(bpy.data.objects), 'meshes': len(bpy.data.meshes),
            'triangles': int(sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)), 'materials': len(mats)}
    return info


# ------------------------------------------------------------------ tables: rows along the hall or ribs across it
def _table_set(spec, col, mats, rng, key, ln, ends, state):
    """One table with its chairs as a root object; the first of each kind is built, later ones share its meshes."""
    t = spec['tables']
    r = rng.child('table%s' % str(key))
    P = A.Parts('Table_%s' % '_'.join(str(k).replace('.', '') for k in key))
    seats = max(2, int(round((ln - 0.9) / t.get('seat_pitch', 0.82))))
    info = F.table(P, r, length=ln, seats=seats, ends=ends, lit=t.get('lit', True), runner_w=spec.get('runner', {}).get('w', 0.72),
                   drop=spec.get('runner', {}).get('drop', 0.56))
    root = C.empty('TableSet_%s' % '_'.join(str(k) for k in key), col)
    P.build(col, mats, FINISH, parent=root)
    if state.get('chair') is None:
        PC = A.Parts('Chair')
        F.chair(PC, rng.child('chair'))
        state['chair'] = C.empty('Chair', col)
        PC.build(col, mats, FINISH, parent=state['chair'])
        state['chair_free'] = True
    for k in range(info['seats']):
        yy = -(info['seats'] - 1) / 2 * info['pitch'] + k * info['pitch']
        for sx in (-1, 1):
            loc = (sx * (info['hx'] + 0.43 + r.u(-0.03, 0.05)), yy + r.u(-0.03, 0.03), 0)
            rz = math.radians(90 * sx + r.u(-5, 5))
            if state.get('chair_free'):
                ch = state['chair']
                ch.parent = root
                ch.location = loc
                ch.rotation_euler = (0, 0, rz)
                state['chair_free'] = False
            else:
                C.instance(state['chair'], col, loc, rz, parent=root)
    return root


def tables(spec, col, mats, rng, L):
    h = spec['hall']
    W, pitch, margin = h['w'], h['pitch'], h['margin']
    t = spec['tables']
    sc = t.get('scale', 1.0)
    protos, state, count = {}, {}, 0

    def put(key, ln, ends, loc, rot):
        if key not in protos:
            root = _table_set(spec, col, mats, rng, key, ln, ends, state)
            root.location, root.rotation_euler, root.scale = loc, (0, 0, rot), (sc, sc, sc)
            protos[key] = root
        else:
            C.instance(protos[key], col, loc, rot, scale=sc)
    for row in t.get('rows', []):                       # rows run along the hall, mirrored on both sides
        ln = row['len']
        y = row['from']
        for k in range(row['count']):
            for s in ((-1, 1) if row.get('mirror', True) else (1,)):
                key = ('row', ln, (k + (0 if s < 0 else 1)) % t.get('variants', 2))
                put(key, ln, (1, 1), (s * row['x'], y + ln * sc / 2, 0), math.radians(0 if (k + (s > 0)) % 2 == 0 else 180))
                count += 1
            y += ln * sc + row.get('gap', 1.5)
    for rib in t.get('ribs', []):                       # ribs stand across the hall, one per bay, end toward the aisle
        y = margin + (rib['bay'] + 0.5) * pitch
        ln = rib['len']
        for s in (-1, 1):
            key = ('rib', ln, (rib['bay'] + (0 if s < 0 else 1)) % t.get('variants', 2))
            put(key, ln, (0, 1), (s * (W / 2 - t.get('wall_gap', 0.9) - ln * sc / 2), y, 0), math.radians(-90 if s < 0 else 90))
            count += 1
    return count
