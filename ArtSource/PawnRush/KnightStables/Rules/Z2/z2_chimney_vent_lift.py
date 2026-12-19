# Lift the forge chimney's vent (both faces) 0.56 m so it sits where the sparks come out (KnightStablesFx.Vent, RoofY + 1.7):
# the strip of front face holding the vent (z 1.70 - 2.70, between two block joints) and the strip just above it swap places.
import bpy, bmesh, sys, mathutils
src, dst = sys.argv[sys.argv.index('--') + 1:]
ZB, ZT, LIFT, HALF = 1.70, 2.70, 0.56, 0.42
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
o = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
before = [o.matrix_world @ v.co for v in o.data.vertices]
mw = o.matrix_world.copy(); inv = mw.inverted()
bm = bmesh.new(); bm.from_mesh(o.data)
for v in bm.verts: v.co = mw @ v.co          # work in the imported world frame (z up)
for side in (-1, 1):
    def front(f):
        return all(v.co.y * side > .5 and abs(v.co.x) < .66 and 1.4 < v.co.z < 3.29 for v in f.verts)
    for co, no in [((0, 0, ZB), (0, 0, 1)), ((0, 0, ZT), (0, 0, 1)), ((0, 0, ZT + LIFT), (0, 0, 1)), ((-HALF, 0, 0), (1, 0, 0)), ((HALF, 0, 0), (1, 0, 0))]:
        geom = [f for f in bm.faces if front(f)]
        geom = list({e for f in geom for e in f.edges}) + list({v for f in geom for v in f.verts}) + geom
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no)
    def inside(f, z0, z1):
        c = f.calc_center_median()
        return f in fronts and abs(c.x) < HALF and z0 < c.z < z1
    fronts = set(f for f in bm.faces if front(f))
    a = [f for f in bm.faces if inside(f, ZB, ZT)]
    b = [f for f in bm.faces if inside(f, ZT, ZT + LIFT)]
    print('side', side, 'vent strip faces', len(a), 'above', len(b))
    for faces, dz in ((a, LIFT), (b, -(ZT - ZB))):
        res = bmesh.ops.split(bm, geom=faces)
        moved = {v for e in res['geom'] if isinstance(e, bmesh.types.BMFace) for v in e.verts}
        for v in moved: v.co.z += dz
for v in bm.verts: v.co = inv @ v.co
bm.to_mesh(o.data); bm.free()
print('verts', len(before), '->', len(o.data.vertices), 'tris', sum(len(p.vertices) - 2 for p in o.data.polygons))
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'MESH'},
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                         add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
