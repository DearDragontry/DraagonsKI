"""Pictures of the finished buildings for the build window: python make_previews.py <folder with slots> [id ...]
The slots come from the game: Unity menu "Villages/Write slots for previews" writes one text file per building.
Run it again whenever a building in Plans.cs or one of its models changes."""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import make_models as mm
from mathutils import Matrix, Quaternion, Vector

MODELS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Models/")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Previews/")
FLIP = Matrix.Rotation(math.pi / 2, 4, "X") @ Matrix.Diagonal((-1, 1, 1, 1))   # Unity: left-handed, y up
DETAILS = {"hut": ["d_hut"], "oven": ["d_oven"], "well": ["d_well"], "granary": ["d_granary"], "pen": ["d_pen"], "workshop": ["d_workshop"], "hall": ["d_hall"], "mill": ["d_mill"], "timber": ["d_timber"],
           **{n: ["d_" + n] for n in ("pile", "smokehouse", "stall", "foundry", "barrow", "loghouse", "smithy", "store", "striphouse", "villa", "bath", "watchtower", "motte", "church", "pithouse", "townhall", "postmill", "stonechurch", "printing", "fountain")}}   # as in SiteView.cs
SIDE = {"mill": 60, "timber": -35, "house4": 212, "house5": 212, "house9": 212, "banner": 212}   # where the camera stands, 0 is in front


def material(name):
    m = mm.mat(name)
    if "_" in name and name.split("_")[1] in ("broad", "needle", "wheat", "tuft", "fern", "ivy", "reed") and not m.get("cut"):   # a leaf cut out of its card
        m["cut"] = 1
        n, l = m.node_tree.nodes, m.node_tree.links
        uv, xyz, f = n.new("ShaderNodeUVMap"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeMath")
        wave, half, off = n.new("ShaderNodeMath"), n.new("ShaderNodeMath"), n.new("ShaderNodeMath")
        l.new(uv.outputs[0], xyz.inputs[0])
        off.operation, off.inputs[1].default_value = "SUBTRACT", 0.5
        l.new(xyz.outputs[0], off.inputs[0])
        half.operation = "ABSOLUTE"
        l.new(off.outputs[0], half.inputs[0])
        wave.operation, wave.inputs[1].default_value = "PINGPONG", 0.5
        l.new(xyz.outputs[1], wave.inputs[0])
        f.operation = "LESS_THAN"
        l.new(half.outputs[0], f.inputs[0])
        l.new(wave.outputs[0], f.inputs[1])
        l.new(f.outputs[0], n["Principled BSDF"].inputs["Alpha"])
    return m


def model(name, cache):
    file, _, group = name.partition("/")
    if file not in cache:
        bpy.ops.object.select_all(action="DESELECT")
        bpy.ops.wm.obj_import(filepath=MODELS + file + ".obj", forward_axis="NEGATIVE_Z", up_axis="Y", use_split_groups=True)
        cache[file] = list(bpy.context.selected_objects)
        for o in cache[file]:
            o.data.transform(FLIP.inverted() @ o.matrix_world)
            o.hide_render = True
            if o.data.has_custom_normals:   # leaves and cloth are lit from above in the game, here by their own faces
                o.data.attributes.remove(o.data.attributes["custom_normal"])
                o.data.shade_flat()
            for i, m in enumerate(o.data.materials):
                o.data.materials[i] = material(m.name.split(".")[0])
    return [o for o in cache[file] if not group or o.name.split(".")[0] == group]


def picture(slots, name, wide=512, path=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene, cache, corners = bpy.context.scene, {}, []
    parts = [line.split() for line in open(os.path.join(slots, name + ".txt"))]
    parts = [(p[1], [float(x) for x in p[2:]]) for p in parts] + [(d, [0, 0, 0, 0, 0, 0, 1, 1, 1, 1]) for d in DETAILS.get(name, [])]
    for part, f in parts:
        at = Matrix.Translation(f[:3]) @ Quaternion((f[6], f[3], f[4], f[5])).to_matrix().to_4x4() @ Matrix.Diagonal((*f[7:10], 1))
        for o in model(part, cache):
            c = bpy.data.objects.new("part", o.data)
            scene.collection.objects.link(c)
            c.matrix_world = FLIP @ at
            corners += [c.matrix_world @ Vector(b) for b in c.bound_box]
    yaw = math.radians(SIDE.get(name, 32))
    look = Quaternion((0, 0, 1), -yaw) @ Quaternion((1, 0, 0), math.radians(64))
    right, up = look @ Vector((1, 0, 0)), look @ Vector((0, 1, 0))
    x, y = [right.dot(c) for c in corners], [up.dot(c) for c in corners]
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.type, camera.data.ortho_scale, camera.data.clip_end = "ORTHO", max(max(x) - min(x), (max(y) - min(y)) * wide / 256) * 1.06, 500
    camera.rotation_mode, camera.rotation_quaternion = "QUATERNION", look
    camera.location = right * (max(x) + min(x)) / 2 + up * (max(y) + min(y)) / 2 + look @ Vector((0, 0, 100))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.data.color = 3.3, 0.03, (1, 0.93, 0.8)
    sun.rotation_mode, sun.rotation_quaternion = "QUATERNION", Quaternion((0, 0, 1), -yaw - 0.75) @ Quaternion((1, 0, 0), 0.85)
    for o in (camera, sun):
        scene.collection.objects.link(o)
    scene.world = bpy.data.worlds.new("world")
    scene.world.use_nodes = True
    sky = scene.world.node_tree.nodes["Background"].inputs
    sky[0].default_value, sky[1].default_value = (0.62, 0.74, 0.95, 1), 0.75
    scene.camera, scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = camera, "CYCLES", 48, False
    scene.render.resolution_x, scene.render.resolution_y, scene.render.film_transparent = wide, 256, True
    scene.view_settings.view_transform, scene.render.image_settings.color_mode = "Standard", "RGBA"
    scene.render.filepath = path or os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    folder, ids = sys.argv[1], sys.argv[2:]
    for one in ids or sorted(f[:-4] for f in os.listdir(folder)):
        picture(folder, one)
    if not ids:
        picture(folder, "hut", 256, os.path.join(OUT, "../../Icon.png"))   # the icon of the game
