"""Build and export the ChemVR acid-dilution workbench pilot with Blender."""

import bpy
import math
import os
from mathutils import Vector


ROOT = os.path.dirname(os.path.abspath(__file__))
BLEND_PATH = os.path.abspath(os.path.join(
    ROOT, "..", "..", "..", "..", "BlenderSource", "AcidDilutionWorkbench.blend"
))
FBX_PATH = os.path.join(ROOT, "AcidDilutionWorkbench.fbx")
PREVIEW_PATH = os.path.join(ROOT, "AcidDilutionWorkbench_Preview.png")
os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)


# Start from an empty scene even when the factory startup file is used.
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)


def material(name, color, metallic=0.0, roughness=0.4):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1.0)
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*color, 1.0)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    return mat


MATS = {
    "casework": material("ChemVR Pale Ash Casework", (0.78, 0.84, 0.81), 0.03, 0.3),
    "ceramic": material("ChemVR Satin Ceramic", (0.86, 0.90, 0.87), 0.02, 0.24),
    "graphite": material("ChemVR Architectural Graphite", (0.12, 0.17, 0.17), 0.3, 0.32),
    "teal": material("ChemVR Mineral Teal", (0.12, 0.34, 0.33), 0.12, 0.3),
    "steel": material("ChemVR Brushed Stainless", (0.49, 0.57, 0.56), 0.72, 0.3),
}

parts = []


def add_box(name, center, size, mat_key, bevel=0.012):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(MATS[mat_key])
    if bevel > 0:
        mod = obj.modifiers.new("Small manufactured edge radius", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
        normal = obj.modifiers.new("Weighted corner normals", "WEIGHTED_NORMAL")
        normal.keep_sharp = True
        bpy.ops.object.modifier_apply(modifier=normal.name)
    parts.append(obj)
    return obj


def add_cylinder(name, center, radius, depth, mat_key, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=16, radius=radius, depth=depth, location=center,
        rotation=rotation
    )
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(MATS[mat_key])
    bevel = obj.modifiers.new("Soft machined ends", "BEVEL")
    bevel.width = 0.003
    bevel.segments = 2
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    parts.append(obj)
    return obj


# Overall envelope matches the 2.0 x 1.15 m acid-dilution station footprint.
# Blender Z is height; the workbench front faces negative Y (Unity negative Z).
add_box("Workbench carcass", (0, 0.025, 0.46), (1.88, 0.88, 0.72), "casework", 0.025)
add_box("Recessed graphite plinth", (0, 0.015, 0.075), (1.80, 0.80, 0.13), "graphite", 0.018)
add_box("Teal safety toe-kick", (0, -0.432, 0.105), (1.68, 0.025, 0.075), "teal", 0.008)

# One shallow full-width drawer and a pair of lower cabinet doors.
add_box("Upper drawer shadow reveal", (0, -0.423, 0.735), (1.79, 0.028, 0.018), "graphite", 0.004)
add_box("Upper drawer front", (0, -0.447, 0.675), (1.80, 0.045, 0.105), "casework", 0.014)
add_box("Drawer handle backplate", (0, -0.475, 0.675), (0.16, 0.012, 0.022), "steel", 0.005)
add_box("Drawer pull", (0, -0.495, 0.675), (0.22, 0.026, 0.014), "steel", 0.006)

for side, x in (("Left", -0.455), ("Right", 0.455)):
    add_box(f"{side} cabinet door", (x, -0.447, 0.405), (0.88, 0.045, 0.39), "casework", 0.016)
    handle_x = x + (0.34 if side == "Left" else -0.34)
    add_box(f"{side} door handle mount", (handle_x, -0.475, 0.405), (0.018, 0.012, 0.105), "steel", 0.005)
    add_box(f"{side} vertical pull", (handle_x, -0.493, 0.405), (0.012, 0.026, 0.14), "steel", 0.005)

# Thick, rounded, easy-to-clean ceramic work surface with a slim front edge.
add_box("Ceramic worktop", (0, 0, 0.895), (2.00, 1.15, 0.075), "ceramic", 0.025)
add_box("Front teal identification inlay", (0, -0.566, 0.852), (1.56, 0.012, 0.012), "teal", 0.004)
add_box("Rear splashback", (0, 0.535, 0.9925), (1.96, 0.065, 0.12), "casework", 0.018)
add_box("Splashback teal datum strip", (0, 0.497, 0.965), (1.72, 0.012, 0.014), "teal", 0.004)

# Compact stainless corner bumpers and low-profile feet finish the module.
for x in (-0.92, 0.92):
    for y in (-0.39, 0.39):
        add_box("Stainless cabinet corner", (x, y, 0.205), (0.035, 0.035, 0.20), "steel", 0.008)
for x in (-0.78, 0.78):
    for y in (-0.29, 0.29):
        add_cylinder("Leveling foot", (x, y, 0.035), 0.028, 0.07, "graphite")

# Join all details into one static mesh while preserving its five material slots.
bpy.ops.object.select_all(action="DESELECT")
for obj in parts:
    obj.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
workbench = bpy.context.object
workbench.name = "AcidDilutionWorkbench"
workbench.data.name = "AcidDilutionWorkbench_Mesh"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for poly in workbench.data.polygons:
    poly.use_smooth = False

# UV map generated per face so Unity's lightmapping has a usable UV channel.
if not workbench.data.uv_layers:
    workbench.data.uv_layers.new(name="UVMap")

# Studio render for quick visual review.
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = 1200
scene.render.resolution_y = 900
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = PREVIEW_PATH
scene.render.film_transparent = False
scene.world.color = (0.24, 0.29, 0.29)
scene.view_settings.view_transform = "AgX"

bpy.ops.object.camera_add(location=(3.1, -4.0, 2.55))
camera = bpy.context.object
camera.name = "PreviewCamera"
camera.rotation_euler = (Vector((0, 0, 0.48)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.lens = 52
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

# Remove unused factory-startup datablocks before saving the portable source file.
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
bpy.ops.render.render(write_still=True)

bpy.ops.object.select_all(action="DESELECT")
workbench.select_set(True)
bpy.context.view_layer.objects.active = workbench
bpy.ops.export_scene.fbx(
    filepath=FBX_PATH,
    use_selection=True,
    object_types={"MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z",
    axis_up="Y",
    mesh_smooth_type="FACE",
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="AUTO",
)

print(f"Saved Blender source: {BLEND_PATH}")
print(f"Exported Unity FBX: {FBX_PATH}")
print(f"Rendered preview: {PREVIEW_PATH}")
print(f"Vertices={len(workbench.data.vertices)} Faces={len(workbench.data.polygons)}")
