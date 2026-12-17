"""Zone 2's floors, made by hand in Blender (R1080 12-13, the user: "남은 모델링 작업 이어가" -> "구조적 모델링": the walked
floors of the net tower, the west gallery and the crossbar bridge were still the grey box's plain grey slabs).

The shared kit of the three floor models (Z2_A14 bridge deck, Z2_A15 landing floor, Z2_A16 gallery paving): the timber
and stone of the zone's other models, so the floors sit with them - the crossbar decks' honey planks (A01's grain), a
darker beam timber, the cream stone flags (A03's three stone shades, cut from the zone's sheet), zone 1's sheet wall for
side skirts, iron.

Every floor is made with its walked top 1 cm over the origin (the builder's floor top): the grey slab under it stops
drawing (FlagDrillYardDressing.Z2), its collider stays, and the model's sides stand 6 mm outside the slab's, so nothing of
the slab can show through or fight the model's faces.
"""
import os
import shutil

import z2_make_common as C

RES = os.path.join(C.REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models', 'Z2')
TOP = 0.01          # the walked top over the builder's floor top
OUT = 0.006         # the model's sides outside the slab's
BEAM = (0.15, 0.072, 0.03)     # linear: a dark oak brown on screen, as FD_C2's bridge beams
IRON = (0.12, 0.10, 0.09)


def _copy(src_model, src_suffix, folder, name, suffix):
    tex = os.path.join(folder, 'textures')
    os.makedirs(tex, exist_ok=True)
    dst = os.path.join(tex, name + suffix + '.png')
    shutil.copyfile(os.path.join(RES, src_model, src_model + src_suffix + '.png'), dst)
    import bpy
    return bpy.data.images.load(dst)


def kit(folder, name, stone=False, skirt=False, beam=False):
    k = {'plank': C.material(name + '_plank', (0.55, 0.25, 0.07), 0.7,
                             image=_copy('Z2_A01_crossbar_deck', '_wood', folder, name, '_plank')),
         'iron': C.material(name + '_iron', IRON, 0.45, 0.6)}
    if beam:
        img = C.wood_texture(os.path.join(folder, 'textures', name + '_beam.png'), BEAM, seed=9)
        k['beam'] = C.material(name + '_beam', BEAM, 0.75, image=img)
    if stone:
        k['stone'] = [C.material(name + '_stone%d' % i, (0.78, 0.62, 0.48), 0.85,
                                 image=_copy('Z2_A03_timber_rail', '_stone%d' % i, folder, name, '_stone%d' % i))
                      for i in range(3)]
    if skirt:
        k['wall'] = C.sheet_kit(folder)['wall']
    return k
