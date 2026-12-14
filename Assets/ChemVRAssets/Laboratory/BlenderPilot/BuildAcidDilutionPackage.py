"""Build the complete acid-dilution asset package in Blender 5.x.

Exports independent FBX files for a workbench and grab-ready labware. The
three reaction FBX files contain keyframed geometry intended as short Unity
legacy Animation clips. No Unity geometry is created by this script.
"""

import bpy
import math
import os
from mathutils import Vector

PROJECT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
SOURCE_DIR = os.path.join(PROJECT, "BlenderSource", "AcidDilution")
UNITY_DIR = os.path.join(PROJECT, "Assets", "ChemVRAssets", "Laboratory", "AcidDilutionBlender")
PREVIEW_DIR = os.path.join(UNITY_DIR, "Previews")
EFFECT_DIR = os.path.join(PROJECT, "Assets", "Resources", "ChemVR", "VFX", "Blender")
for path in (SOURCE_DIR, UNITY_DIR, PREVIEW_DIR, EFFECT_DIR):
    os.makedirs(path, exist_ok=True)

BLEND_PATH = os.path.join(SOURCE_DIR, "AcidDilutionLab.blend")
ASSET_FBX = os.path.join(UNITY_DIR, "AcidDilutionLabware.fbx")


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.cameras, bpy.data.lights):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)


def make_mat(name, color, metallic=0.0, roughness=0.35, alpha=1.0, transmission=0.0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (color[0], color[1], color[2], alpha)
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, alpha)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha
    if "Transmission Weight" in bsdf.inputs:
        bsdf.inputs["Transmission Weight"].default_value = transmission
    if alpha < 1:
        m.surface_render_method = "DITHERED"
    return m


MAT = {
    "case": make_mat("ChemVR Pale Ash Casework", (0.72, 0.80, 0.77), 0.04, 0.3),
    "ceramic": make_mat("ChemVR Satin Ceramic", (0.86, 0.90, 0.87), 0.03, 0.22),
    "graphite": make_mat("ChemVR Architectural Graphite", (0.12, 0.17, 0.17), 0.38, 0.31),
    "teal": make_mat("ChemVR Mineral Teal", (0.10, 0.34, 0.32), 0.12, 0.28),
    "steel": make_mat("ChemVR Brushed Stainless", (0.52, 0.61, 0.60), 0.78, 0.27),
    "glass": make_mat("ChemVR Blender Glass", (0.68, 0.86, 0.90), 0.04, 0.18, 0.64, 0.08),
    "label": make_mat("ChemVR Bottle Label", (0.92, 0.94, 0.90), 0.0, 0.48),
    "water": make_mat("ChemVR Distilled Water Cue", (0.30, 0.72, 0.84), 0.0, 0.18, 0.45, 0.25),
    "acid": make_mat("ChemVR Sulfuric Acid Cue", (0.83, 0.77, 0.37), 0.0, 0.21, 0.48, 0.12),
    "base": make_mat("ChemVR Sodium Hydroxide Cue", (0.38, 0.72, 0.75), 0.0, 0.2, 0.48, 0.18),
    "heat": make_mat("ChemVR Thermal Accent", (1.0, 0.40, 0.12), 0.12, 0.25, 0.72),
    "splash": make_mat("ChemVR Safety Splash Accent", (1.0, 0.22, 0.10), 0.0, 0.22, 0.78),
    "mix": make_mat("ChemVR Neutralization Accent", (0.19, 0.66, 0.60), 0.08, 0.2, 0.72),
}


def bevel(obj, width=0.01, segments=3):
    mod = obj.modifiers.new("Manufactured soft edge", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    n = obj.modifiers.new("Weighted corner normals", "WEIGHTED_NORMAL")
    n.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=n.name)
    return obj


def box(name, loc, size, mat, radius=0.008):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object
    o.name = name
    o.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(mat)
    if radius:
        bevel(o, radius, 3)
    return o


def cylinder(name, loc, radius, depth, mat, vertices=32, rotation=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=loc, rotation=rotation or (0, 0, 0))
    o = bpy.context.object
    o.name = name
    o.data.materials.append(mat)
    return bevel(o, min(radius * 0.14, depth * 0.16, 0.006), 2)


def lathe(name, profile, mat, segments=48, center=(0, 0), cap_bottom=True, cap_top=False):
    verts, faces = [], []
    for radius, z in profile:
        for i in range(segments):
            a = (2 * math.pi * i) / segments
            verts.append((center[0] + radius * math.cos(a), center[1] + radius * math.sin(a), z))
    for ring in range(len(profile) - 1):
        for i in range(segments):
            a = ring * segments + i
            b = ring * segments + (i + 1) % segments
            faces.append((a, b, b + segments, a + segments))
    if cap_bottom:
        faces.append(tuple(reversed(range(segments))))
    if cap_top:
        start = (len(profile) - 1) * segments
        faces.append(tuple(start + i for i in range(segments)))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for p in mesh.polygons:
        p.use_smooth = len(p.vertices) == 4
    return obj


def join_named(name, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    result = bpy.context.object
    result.name = name
    result.data.name = name
    bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # Place origin on the bottom center for predictable Unity grabs.
    min_z = min(v[2] for v in result.bound_box)
    result.location.z -= min_z
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return result


ASSETS = []


def build_workbench():
    start = set(bpy.context.scene.objects)
    box("Cabinet carcass", (0, 0.015, 0.4975), (1.86, 0.88, 0.755), MAT["case"], 0.026)
    box("Recessed plinth", (0, 0, 0.09), (1.78, 0.79, 0.13), MAT["graphite"], 0.016)
    box("Teal toe kick", (0, -0.43, 0.11), (1.67, 0.025, 0.065), MAT["teal"], 0.006)
    box("Ceramic top", (0, 0, 0.9125), (2.0, 1.15, 0.075), MAT["ceramic"], 0.025)
    box("Rear splash guard", (0, 0.53, 1.0125), (1.96, 0.065, 0.18), MAT["case"], 0.018)
    box("Splash guard teal inlay", (0, 0.492, 0.9975), (1.72, 0.012, 0.012), MAT["teal"], 0.003)
    box("Drawer shadow line", (0, -0.428, 0.70), (1.77, 0.025, 0.025), MAT["graphite"], 0.004)
    box("Drawer front", (0, -0.447, 0.635), (1.80, 0.045, 0.105), MAT["case"], 0.012)
    box("Drawer pull", (0, -0.48, 0.635), (0.19, 0.025, 0.014), MAT["steel"], 0.006)
    for side, cx in (("Left", -0.45), ("Right", 0.45)):
        box(side + " cabinet door", (cx, -0.447, 0.39), (0.87, 0.045, 0.39), MAT["case"], 0.014)
        hx = cx + (0.33 if side == "Left" else -0.33)
        box(side + " handle mount", (hx, -0.477, 0.39), (0.02, 0.012, 0.095), MAT["steel"], 0.004)
        box(side + " handle", (hx, -0.495, 0.39), (0.012, 0.025, 0.12), MAT["steel"], 0.004)
    for x in (-0.87, 0.87):
        for y in (-0.38, 0.38):
            box("Steel edge guard", (x, y, 0.22), (0.025, 0.03, 0.20), MAT["steel"], 0.005)
    obj = join_named("AcidDilutionWorkbench", list(set(bpy.context.scene.objects) - start))
    ASSETS.append(obj)


def build_work_surface():
    start = set(bpy.context.scene.objects)
    box("Ceramic work surface", (0, 0, 0.025), (1.50, 0.85, 0.08), MAT["ceramic"], 0.025)
    box("Graphite underside", (0, 0, -0.015), (1.46, 0.80, 0.025), MAT["graphite"], 0.008)
    box("Teal front inlay", (0, -0.423, -0.005), (1.30, 0.012, 0.012), MAT["teal"], 0.003)
    ASSETS.append(join_named("AcidDilutionWorkSurface", list(set(bpy.context.scene.objects) - start)))


def build_beaker(name="Beaker", height=1.0, radius=0.48):
    profile = [
        (radius * 0.76, 0.015), (radius * 0.89, 0.025), (radius * 0.94, 0.065),
        (radius, height * 0.84), (radius * 0.98, height * 0.94),
        (radius * 1.06, height * 0.96), (radius * 1.06, height * 0.985),
        (radius * 0.92, height * 0.985), (radius * 0.91, height * 0.94),
        (radius * 0.85, height * 0.83), (radius * 0.70, 0.11), (radius * 0.66, 0.06),
    ]
    obj = lathe(name, profile, MAT["glass"], 48, cap_bottom=True, cap_top=False)
    # Simple pouring lip and calibration ticks share one mesh while retaining steel material.
    details = [obj]
    for i in range(5):
        z = height * (0.30 + i * 0.105)
        details.append(box("Graduation", (radius * 0.995, 0, z), (radius * 0.09, 0.012, 0.006), MAT["steel"], 0.001))
    obj = join_named(name, details)
    ASSETS.append(obj)
    return obj


def build_graduated_cylinder():
    h, r = 1.0, 0.23
    p = [(r * 0.72, 0.012), (r * 0.92, 0.04), (r, 0.075), (r * 0.92, h * 0.91),
         (r * 1.06, h * 0.93), (r * 1.06, h * 0.96), (r * 0.82, h * 0.96),
         (r * 0.80, h * 0.91), (r * 0.73, 0.12)]
    obj = lathe("GraduatedCylinder", p, MAT["glass"], 40, cap_bottom=True)
    parts = [obj]
    for i in range(11):
        z = 0.18 + i * 0.065
        length = r * (0.62 if i % 5 == 0 else 0.36)
        parts.append(box("Graduation mark", (r * 0.96, 0, z), (length, 0.009, 0.004), MAT["steel"], 0.001))
    obj = join_named("GraduatedCylinder", parts)
    ASSETS.append(obj)


def build_rod():
    parts = [cylinder("Glass rod", (0, 0, 0.49), 0.018, 0.98, MAT["glass"], 20)]
    parts.append(cylinder("Teal grip ring", (0, 0, 0.82), 0.021, 0.025, MAT["teal"], 20))
    obj = join_named("StirringRod", parts)
    ASSETS.append(obj)


def build_thermometer():
    # Slender glass sheath, colored fluid column and silver scale/clip.
    parts = [cylinder("Glass sheath", (0, 0, 0.5), 0.055, 1.0, MAT["glass"], 24)]
    parts.append(cylinder("Thermometer stem", (0, 0, 0.47), 0.010, 0.78, MAT["heat"], 16))
    parts.append(cylinder("Thermometer bulb", (0, 0, 0.09), 0.045, 0.09, MAT["heat"], 24))
    parts.append(box("Thermometer scale backing", (0.026, -0.002, 0.55), (0.012, 0.012, 0.62), MAT["steel"], 0.002))
    obj = join_named("Thermometer", parts)
    ASSETS.append(obj)


def build_reagent_bottle(name, cue_mat, cap_color):
    # These shells match the legacy prefab's 0.105 x 0.16 x 0.105 root scale,
    # which yields an in-scene bottle close to 0.20 x 0.32 x 0.20 m.
    r, h = 0.98, 2.0
    profile = [(r * 0.76, 0.03), (r * 0.94, 0.07), (r, 0.20), (r, 1.26),
               (r * 0.90, 1.44), (r * 0.50, 1.66), (r * 0.45, 1.88),
               (r * 0.48, 1.92), (r * 0.48, 1.97), (r * 0.39, 1.97), (r * 0.39, 1.82)]
    body = lathe("Bottle shell", profile, MAT["glass"], 40, cap_bottom=True)
    parts = [body]
    parts.append(cylinder("Bottle cap", (0, 0, 1.94), r * 0.48, 0.12, cap_color, 32))
    parts.append(box("Bottle label", (0, -r * 0.99, 0.74), (r * 1.48, 0.018, 0.46), MAT["label"], 0.004))
    parts.append(box("Bottle color bar", (0, -r * 1.005, 0.56), (r * 1.45, 0.014, 0.07), cue_mat, 0.002))
    formula = {"WaterReagentBottle": "H2O", "SulfuricAcidBottle": "H2SO4", "SodiumHydroxideBottle": "NaOH"}.get(name, "LAB")
    bpy.ops.object.text_add(location=(-r * 0.43, -r * 1.018, 0.70), rotation=(math.radians(90), 0, 0))
    text_obj = bpy.context.object
    text_obj.name = "Bottle formula " + formula
    text_obj.data.body = formula
    text_obj.data.align_x = "CENTER"
    text_obj.data.align_y = "CENTER"
    text_obj.data.size = 0.22
    text_obj.data.extrude = 0.0006
    bpy.ops.object.convert(target="MESH")
    text_obj = bpy.context.object
    text_obj.data.materials.append(MAT["graphite"])
    parts.append(text_obj)
    obj = join_named(name, parts)
    ASSETS.append(obj)


def export_asset_group(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
        use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, bake_space_transform=True,
        path_mode="AUTO")


def animate_transform(obj, frames):
    for frame, loc, scale in frames:
        obj.location = loc
        obj.scale = scale
        obj.keyframe_insert(data_path="location", frame=frame)
        obj.keyframe_insert(data_path="scale", frame=frame)


def effect_material(name, color):
    return MAT[name]


def make_drop(name, loc, radius, mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=radius, location=loc)
    o = bpy.context.object
    o.name = name
    o.data.materials.append(mat)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def build_effect(reaction, mat, style):
    clear_scene()
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 36
    objects = []
    if style == "safe":
        # A narrow acid stream meets a calm water surface; two restrained heat rings expand.
        stream = cylinder("Acid stream", (0, 0, 0.28), 0.025, 0.52, mat, 16)
        animate_transform(stream, [(1, (0, 0, 0.52), (0.1, 0.1, 0.1)), (9, (0, 0, 0.28), (1, 1, 1)), (26, (0, 0, 0.28), (1, 1, 1)), (36, (0, 0, 0.18), (0.05, 0.05, 0.05))])
        objects.append(stream)
        for j in range(2):
            bpy.ops.mesh.primitive_torus_add(major_radius=0.17 + j * 0.07, minor_radius=0.009, major_segments=32, minor_segments=8, location=(0, 0, 0.07 + j * 0.018))
            ring = bpy.context.object
            ring.name = "Thermal mixing ring " + str(j + 1)
            ring.data.materials.append(mat)
            animate_transform(ring, [(1, (0, 0, 0.07 + j * 0.018), (0.18, 0.18, 0.18)), (12, (0, 0, 0.07 + j * 0.018), (1, 1, 1)), (36, (0, 0, 0.07 + j * 0.018), (1.35, 1.35, 0.45))])
            objects.append(ring)
    elif style == "danger":
        # Droplets arc outward/upward, then fall back; visual cue remains contained.
        for i in range(18):
            a = (2 * math.pi * i) / 18
            radial = 0.11 + 0.11 * (i % 3)
            start = (0, 0, 0.03)
            peak = (math.cos(a) * radial, math.sin(a) * radial, 0.24 + 0.14 * (i % 4) / 3)
            end = (math.cos(a) * radial * 1.3, math.sin(a) * radial * 1.3, 0.02)
            drop = make_drop("Contained splash droplet %02d" % i, start, 0.014 + 0.003 * (i % 4), mat)
            animate_transform(drop, [(1, start, (0.05, 0.05, 0.05)), (5, start, (1, 1, 1)), (15 + i % 5, peak, (1, 1, 1)), (30, end, (0.2, 0.2, 0.2)), (36, end, (0.02, 0.02, 0.02))])
            objects.append(drop)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.10, minor_radius=0.012, major_segments=32, minor_segments=8, location=(0, 0, 0.03))
        ring = bpy.context.object
        ring.name = "Contained splash boundary"
        ring.data.materials.append(mat)
        animate_transform(ring, [(1, (0, 0, 0.03), (0.1, 0.1, 0.1)), (7, (0, 0, 0.03), (1, 1, 1)), (36, (0, 0, 0.03), (1.1, 1.1, 0.45))])
        objects.append(ring)
    else:
        # Gentle, non-gas liquid swirl and readable thermal rings.
        for i in range(3):
            bpy.ops.mesh.primitive_torus_add(major_radius=0.12 + i * 0.035, minor_radius=0.008, major_segments=36, minor_segments=8, location=(0, 0, 0.07 + i * 0.018))
            ring = bpy.context.object
            ring.name = "Neutralization swirl %02d" % i
            ring.data.materials.append(mat)
            ring.rotation_euler[2] = i * 0.65
            animate_transform(ring, [(1, (0, 0, 0.07 + i * 0.018), (0.2, 0.2, 0.2)), (10, (0, 0, 0.07 + i * 0.018), (1, 1, 1)), (24, (0, 0, 0.07 + i * 0.018), (1.15, 1.15, 0.7)), (36, (0, 0, 0.07 + i * 0.018), (0.3, 0.3, 0.3))])
            objects.append(ring)
        for i in range(8):
            a = 2 * math.pi * i / 8
            drop = make_drop("Neutralization mixing bead %02d" % i, (0, 0, 0.07), 0.009, mat)
            p1 = (math.cos(a) * 0.13, math.sin(a) * 0.13, 0.07)
            p2 = (math.cos(a + 0.8) * 0.08, math.sin(a + 0.8) * 0.08, 0.16)
            animate_transform(drop, [(1, p1, (0.15, 0.15, 0.15)), (12, p1, (1, 1, 1)), (25, p2, (1, 1, 1)), (36, p2, (0.1, 0.1, 0.1))])
            objects.append(drop)
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(EFFECT_DIR, reaction + ".fbx"), use_selection=True,
        object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True, bake_space_transform=True,
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=False,
        bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE_DIR, reaction + ".blend"))
    # Render a representative animation moment against a glass vessel proxy.
    bpy.context.scene.frame_set(18)
    render_stage(reaction + "_Frame.png", objects, vessel=True)


def render_stage(filename, objects, vessel=False):
    scene = bpy.context.scene
    # Create a clean render-only stage around local origin.
    floor_mat = make_mat("Studio backdrop", (0.12, 0.17, 0.17), 0.0, 0.72)
    plane = box("Render stage", (0, 0, -0.06), (3.0, 3.0, 0.08), floor_mat, 0)
    if vessel:
        glass = lathe("Beaker preview glass", [(0.20, 0.0), (0.23, 0.03), (0.24, 0.5), (0.25, 0.52), (0.22, 0.52), (0.21, 0.05)], MAT["glass"], 48, cap_bottom=True)
        glass.location.z = 0.0
    # Frame small setup renders uniformly.
    bpy.ops.object.camera_add(location=(2.5, -3.5, 2.35))
    camera = bpy.context.object
    camera.rotation_euler = (Vector((0, 0, 0.38)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens = 55
    scene.camera = camera
    for loc, power, size in [((-2, -2, 3), 420, 2.2), ((2, 1, 2.8), 320, 2.0)]:
        bpy.ops.object.light_add(type="AREA", location=loc)
        light = bpy.context.object
        light.data.energy = power
        light.data.shape = "DISK"
        light.data.size = size
        light.rotation_euler = (Vector((0, 0, 0.3)) - light.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 900
    scene.render.resolution_y = 700
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
    scene.view_settings.view_transform = "AgX"
    scene.world.color = (0.12, 0.16, 0.16)
    bpy.ops.render.render(write_still=True)
    # delete stage-only objects so saved effect source remains authored FX.
    for o in [x for x in scene.objects if x.name.startswith("Render stage") or x.name.startswith("Beaker preview") or x.type in {"CAMERA", "LIGHT"}]:
        bpy.data.objects.remove(o, do_unlink=True)


def build_labware_source():
    clear_scene()
    build_workbench()
    build_work_surface()
    build_beaker("WaterBeaker", 1.0, 0.48)
    build_beaker("ReactionBeaker", 1.0, 0.48)
    build_graduated_cylinder()
    build_rod()
    build_thermometer()
    build_reagent_bottle("WaterReagentBottle", MAT["water"], MAT["teal"])
    build_reagent_bottle("SulfuricAcidBottle", MAT["acid"], MAT["graphite"])
    build_reagent_bottle("SodiumHydroxideBottle", MAT["base"], MAT["teal"])
    # The FBX keeps every apparatus part independently selectable/importable.
    export_asset_group(ASSET_FBX, ASSETS)
    for asset in ASSETS:
        export_asset_group(os.path.join(UNITY_DIR, asset.name + ".fbx"), [asset])
    # Keep the first pilot's historical Unity path populated with a freshly
    # exported, valid FBX. The source remains the editable Blender project.
    workbench = next(asset for asset in ASSETS if asset.name == "AcidDilutionWorkbench")
    export_asset_group(os.path.join(PROJECT, "Assets", "ChemVRAssets", "Laboratory", "BlenderPilot", "AcidDilutionWorkbench.fbx"), [workbench])
    # Render a coherent desktop layout from the actual Blender-authored models.
    bpy.ops.object.select_all(action="DESELECT")
    bench = next(o for o in ASSETS if o.name == "AcidDilutionWorkbench")
    bench.location = (0, 0, 0)
    placements = {
        "WaterBeaker": (-0.55, -0.08, 0.90), "ReactionBeaker": (0.0, -0.08, 0.90),
        "GraduatedCylinder": (0.52, -0.08, 0.90), "StirringRod": (0.76, 0.18, 0.92),
        "Thermometer": (0.83, -0.20, 0.90), "WaterReagentBottle": (-0.68, 0.25, 0.90),
        "SulfuricAcidBottle": (-0.34, 0.25, 0.90), "SodiumHydroxideBottle": (0.0, 0.25, 0.90),
    }
    for o in ASSETS:
        if o.name in placements:
            o.location = placements[o.name]
            o.scale = (0.26, 0.26, 0.26) if "Bottle" in o.name else (0.22, 0.22, 0.22) if o.name != "StirringRod" else (0.4, 0.4, 0.4)
    bpy.context.scene.frame_set(1)
    for o in ASSETS:
        o.hide_render = True
    old_platform = box("Original Unity Platform", (0, 0, 0.225), (2.0, 1.15, 0.45), MAT["case"], 0)
    old_top = box("Original Unity DeskTop", (0, 0, 0.92), (1.9, 1.05, 0.06), MAT["ceramic"], 0)
    render_stage("AcidDilution_Before.png", [old_platform, old_top], vessel=False)
    for o in (old_platform, old_top):
        bpy.data.objects.remove(o, do_unlink=True)
    for o in ASSETS:
        o.hide_render = False
    render_stage("AcidDilution_FullSetup.png", ASSETS, vessel=False)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)


build_labware_source()
build_effect("AcidIntoWater", MAT["heat"], "safe")
build_effect("WaterIntoAcidSplash", MAT["splash"], "danger")
build_effect("NeutralizationBlend", MAT["mix"], "neutral")
print("Acid dilution Blender package exported to", UNITY_DIR)
