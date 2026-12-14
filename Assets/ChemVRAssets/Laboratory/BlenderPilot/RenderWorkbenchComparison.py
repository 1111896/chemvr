"""Render an apples-to-apples comparison of the original and Blender workbench."""

import bpy
import os
from mathutils import Vector


ROOT = os.path.dirname(os.path.abspath(__file__))
OUTPUT = os.path.join(ROOT, "Workbench_BeforeAfter.png")
TEMP = r"D:\Tools\Blender\comparison-temp"
os.makedirs(TEMP, exist_ok=True)

workbench = bpy.data.objects["AcidDilutionWorkbench"]
casework = bpy.data.materials["ChemVR Pale Ash Casework"]
ceramic = bpy.data.materials["ChemVR Satin Ceramic"]


def add_old_cube(name, dimensions, center, material):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(material)
    return obj


# Recreate the two Unity primitive meshes at the original station's serialized
# dimensions: Platform (2 x 0.45 x 1.15 at y=0.45) and DeskTop
# (1.9 x 0.06 x 1.05 at y=0.92). Blender Z is vertical.
old_platform = add_old_cube("Original Platform", (2.0, 1.15, 0.45), (0, 0, 0.45), casework)
old_top = add_old_cube("Original DeskTop", (1.9, 1.05, 0.06), (0, 0, 0.92), ceramic)

# Keep a floor and studio setup identical for both renders.
floor_mat = bpy.data.materials.new("Comparison neutral floor")
floor_mat.diffuse_color = (0.19, 0.23, 0.23, 1)
floor_mat.use_nodes = True
floor_bsdf = floor_mat.node_tree.nodes.get("Principled BSDF")
floor_bsdf.inputs["Base Color"].default_value = (0.19, 0.23, 0.23, 1)
floor_bsdf.inputs["Roughness"].default_value = 0.8
bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.025))
floor = bpy.context.object
floor.name = "Comparison floor"
floor.data.materials.append(floor_mat)

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = 1000
scene.render.resolution_y = 760
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False
scene.world.color = (0.16, 0.2, 0.21)
scene.view_settings.view_transform = "AgX"

# A shared camera and shared lights make geometry the only meaningful change.
for obj in list(scene.objects):
    if obj.type in {"CAMERA", "LIGHT"}:
        bpy.data.objects.remove(obj, do_unlink=True)
bpy.ops.object.camera_add(location=(3.1, -5.4, 2.85))
camera = bpy.context.object
camera.name = "Comparison camera"
camera.rotation_euler = (Vector((0, 0, 0.52)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.lens = 54
scene.camera = camera

for location, energy, size in [
    ((-2.5, -2.5, 3.5), 480, 3.2),
    ((2.0, 1.5, 3.0), 350, 2.5),
    ((0.0, 0.0, 3.8), 220, 2.0),
]:
    bpy.ops.object.light_add(type="AREA", location=location)
    light = bpy.context.object
    light.data.energy = energy
    light.data.shape = "DISK"
    light.data.size = size
    light.rotation_euler = (Vector((0, 0, 0.45)) - light.location).to_track_quat("-Z", "Y").to_euler()

old_path = os.path.join(TEMP, "workbench_before.png")
new_path = os.path.join(TEMP, "workbench_after.png")
workbench.hide_render = True
old_platform.hide_render = False
old_top.hide_render = False
scene.render.filepath = old_path
bpy.ops.render.render(write_still=True)

old_platform.hide_render = True
old_top.hide_render = True
workbench.hide_render = False
scene.render.filepath = new_path
bpy.ops.render.render(write_still=True)
print(f"Saved original view: {old_path}")
print(f"Saved Blender view: {new_path}")
