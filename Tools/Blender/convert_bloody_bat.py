import bpy
import json
from pathlib import Path
from mathutils import Vector

ROOT = Path('D:/GitProjects/Can_Em_All')
OUT = ROOT / 'Assets/CanEmAll/Art/Bat/BloodyBaseballBat'
SOURCE = ROOT / 'SourceArt/BloodyBaseballBat'
OUT.mkdir(parents=True, exist_ok=True)
SOURCE.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath='C:/Users/SNT Developer/Downloads/bloody_baseball_bat.glb')
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
assert len(meshes) == 1
obj = meshes[0]
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
world = obj.matrix_world.copy()
obj.parent = None
obj.matrix_world = world
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
obj.name = 'BloodyBaseballBat'
obj.data.name = 'BloodyBaseballBat_Mesh'
old = obj.data.materials[0]
bsdf = next(n for n in old.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
tex = bsdf.inputs['Base Color'].links[0].from_node.image
tex.name = 'BloodyBaseballBat_BaseColor'
tex.filepath_raw = str(OUT / 'BloodyBaseballBat_BaseColor.png')
tex.file_format = 'PNG'
tex.save()
mat = bpy.data.materials.new('BloodyBaseballBat_Mobile')
mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
bsdf.inputs['Roughness'].default_value = 0.75
bsdf.inputs['Metallic'].default_value = 0.0
node = mat.node_tree.nodes.new('ShaderNodeTexImage')
node.image = tex
mat.node_tree.links.new(node.outputs['Color'], bsdf.inputs['Base Color'])
obj.data.materials.clear()
obj.data.materials.append(mat)
for face in obj.data.polygons:
    face.material_index = 0
obj.data.calc_loop_triangles()
stats = {'triangles': len(obj.data.loop_triangles), 'vertices': len(obj.data.vertices), 'materials': 1, 'texture_size': list(tex.size), 'dimensions_m': list(obj.dimensions)}
bpy.ops.object.select_all(action='DESELECT')
obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT / 'BloodyBaseballBat.fbx'), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='FACE', use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode='RELATIVE', embed_textures=False)
tex.pack()
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / 'BloodyBaseballBat.blend'))
# Render a preview of the exact exported material and mesh.
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 24
scene.cycles.use_denoising = True
scene.world.color = (0.18, 0.18, 0.18)
center = sum((obj.matrix_world @ Vector(c) for c in obj.bound_box), Vector()) / 8
bpy.ops.object.camera_add(location=center + Vector((1.15, -1.6, 0.4)))
camera = bpy.context.object
camera.rotation_euler = (center-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.type = 'ORTHO'
camera.data.ortho_scale = 1.04
scene.camera = camera
for offset, power, size in [((1,-2,2),180,2),((-1,-0.4,1),90,1.5)]:
    bpy.ops.object.light_add(type='AREA', location=center+Vector(offset))
    lamp=bpy.context.object
    lamp.data.energy=power
    lamp.data.shape='DISK'
    lamp.data.size=size
    lamp.rotation_euler=(center-lamp.location).to_track_quat('-Z','Y').to_euler()
scene.render.resolution_x=640
scene.render.resolution_y=800
scene.render.resolution_percentage=100
scene.render.filepath=str(SOURCE / 'Preview.png')
bpy.ops.render.render(write_still=True)
(SOURCE / 'Conversion.json').write_text(json.dumps(stats, indent=2))
print('CONVERSION_RESULT', json.dumps(stats))
