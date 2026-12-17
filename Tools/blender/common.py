"""Shared helpers for the Water Wars Blender scripts (run with: blender -b -P <script>.py).
Every model faces -Y in Blender (its front), +Z is up, 1 unit = 1 meter. Exported FBX
lands in Assets/WaterWars/Resources/Models/, where the game loads it by name."""
import bpy, bmesh, math, os
from mathutils import Vector

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'WaterWars', 'Resources', 'Models'))
os.makedirs(OUT, exist_ok=True)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    return bpy.context.scene

def mat(name, rgb, rough=0.8, metal=0.0):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    m.diffuse_color = (*rgb, 1)   # what the FBX carries as the color
    return m

def box(name, loc, size, m, bevel=0.02, rot=None):
    bpy.ops.mesh.primitive_cube_add(location=loc)
    o = bpy.context.object; o.name = name
    o.scale = (size[0] / 2, size[1] / 2, size[2] / 2); bpy.ops.object.transform_apply(scale=True)
    if rot: o.rotation_euler = rot
    o.data.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new('b', 'BEVEL'); md.width = bevel; md.segments = 2; md.limit_method = 'ANGLE'
    return o

def cyl(name, loc, r, depth, m, rot=(0, 0, 0), verts=16, bevel=0.01, smooth=True):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.object; o.name = name; o.data.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new('b', 'BEVEL'); md.width = min(bevel, r * 0.3); md.segments = 2; md.limit_method = 'ANGLE'
    if smooth: bpy.ops.object.shade_smooth()
    return o

def ball(name, loc, r, m, scale=(1, 1, 1), subdiv=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=r, location=loc)
    o = bpy.context.object; o.name = name; o.scale = scale; bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(m); return o

def poly(name, pts, m, thick=0.1):
    """A flat polygon (list of xyz), made solid."""
    bm = bmesh.new(); v = [bm.verts.new(p) for p in pts]; bm.faces.new(v)
    me = bpy.data.meshes.new(name); bm.to_mesh(me)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.data.materials.append(m)
    if thick: md = o.modifiers.new('s', 'SOLIDIFY'); md.thickness = thick
    return o

def export(name, keep=False, origin=None):
    """Apply modifiers, join every object into one, export Models/<name>.fbx. Returns the object."""
    S = bpy.context.scene
    objs = [o for o in S.objects if o.type == 'MESH']
    for o in objs:
        bpy.context.view_layer.objects.active = o
        for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.object; ob.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if origin is not None:
        bpy.context.scene.cursor.location = origin
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)
    if not keep:
        bpy.data.objects.remove(ob, do_unlink=True)
    return ob

def render(path, target=(0, 0, 2), cam=(-14, -22, 8), lens=40, size=(1100, 700), ground=True):
    S = bpy.context.scene
    if ground:
        bpy.ops.mesh.primitive_plane_add(size=200); bpy.context.object.data.materials.append(mat('PreviewGrass', (0.35, 0.55, 0.25), 1))
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(55), 0, math.radians(-35)))
    bpy.context.object.data.energy = 3.5; bpy.context.object.data.angle = math.radians(3)
    w = bpy.data.worlds.new('w'); S.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.6, 0.75, 0.95, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.8
    bpy.ops.object.camera_add(location=cam); c = bpy.context.object
    c.rotation_euler = (Vector(target) - c.location).to_track_quat('-Z', 'Y').to_euler(); S.camera = c; c.data.lens = lens
    S.render.engine = 'CYCLES'; S.cycles.samples = 48; S.cycles.use_denoising = False; S.cycles.device = 'CPU'
    S.render.resolution_x, S.render.resolution_y = size
    S.render.filepath = path; bpy.ops.render.render(write_still=True)

def export_parts(name, parts):
    """Export several named parts as one model with children (for things the game moves,
    like a kid's arms and legs). parts: {part_name: (list_of_objects, joint_xyz)}.
    Each part's origin is put at its joint, so the game can swing it from there."""
    S = bpy.context.scene
    for o in [o for o in S.objects if o.type == 'MESH']:
        bpy.context.view_layer.objects.active = o
        for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    root = bpy.data.objects.new(name, None); S.collection.objects.link(root)
    made = []
    for pname, (objs, joint) in parts.items():
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        if len(objs) > 1: bpy.ops.object.join()
        ob = bpy.context.object; ob.name = pname
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        S.cursor.location = joint
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        ob.parent = root
        made.append(ob)
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for o in made: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False,
                             object_types={'EMPTY', 'MESH'})
    return made
