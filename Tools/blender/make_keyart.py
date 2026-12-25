"""Store pictures from the models of the game: python make_keyart.py <folder with slots> <folder with the village> <out.png> width height x y z tx ty tz [lens] [samples]
The camera stands at x y z and looks at tx ty tz, in the coordinates of the game. The slots come from the Unity menu "Villages/3 Write slots for previews", the arranged village lies in Tools/blender/keyart:
sites (plan x y z yaw), trees (model x y z yaw size), extras (model x z yaw size [height]), ground (heights, one per metre, from x -120, z -70)."""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import make_models as mm
import make_previews as mp
from mathutils import Matrix, Quaternion, Vector

slots, village, out = sys.argv[1:4]
wide, high, *view = [float(x) for x in sys.argv[4:]]
eye, aim, lens, samples = Vector(view[:3]), Vector(view[3:6]), (view[6:] or [30])[0], int((view[7:] or [24])[0])
rnd, FLIP = random.Random(3), mp.FLIP
bpy.ops.wm.read_factory_settings(use_empty=True)
scene, cache = bpy.context.scene, {}


def put(name, at):
    for o in mp.model(name, cache):
        c = bpy.data.objects.new("part", o.data)
        scene.collection.objects.link(c)
        c.matrix_world = FLIP @ at


def turn(yaw):
    return Matrix.Rotation(math.radians(yaw), 4, "Y")


def read(folder, name):
    return [line.split() for line in open(os.path.join(folder, name + ".txt"))]


# the ground, coloured by where it lies, and one sheet of water
rows = [[float(x) for x in line] for line in read(village, "ground")]
H = lambda x, z: rows[max(0, min(len(rows) - 1, round(z + 70)))][max(0, min(270, round(x + 120)))]
verts = [FLIP @ Vector((-120 + i, y + rnd.uniform(-0.05, 0.08) * (y > -0.05), -70 + k)) for k, row in enumerate(rows) for i, y in enumerate(row)]
n = len(rows[0])
mesh = bpy.data.meshes.new("ground")
mesh.from_pydata(verts, [], [t for k in range(len(rows) - 1) for i in range(n - 1) for a in (k * n + i,) for t in ((a, a + n, a + 1), (a + 1, a + n, a + n + 1))])
for m in ("grass", "grass2", "clay"):
    mm.PALETTE.setdefault("grass2", "88AF57")
    mesh.materials.append(mm.mat(m))
for f in mesh.polygons:
    y = sum(mesh.vertices[v].co.z for v in f.vertices) / 3
    f.material_index = 2 if y < -0.09 else f.index % 5 == 0
scene.collection.objects.link(bpy.data.objects.new("ground", mesh))
water = mm.mat("water")
water.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.06
bpy.ops.mesh.primitive_plane_add(size=600, location=(0, 0, -0.18))
bpy.context.object.data.materials.append(water)

for kind, x, y, z, yaw in read(village, "sites"):
    at = Matrix.Translation((float(x), float(y), float(z))) @ turn(float(yaw))
    for p in read(slots, kind) + [["", d] + ["0"] * 6 + ["1"] * 4 for d in mp.DETAILS.get(kind, [])]:
        f = [float(q) for q in p[2:]]
        put(p[1], at @ Matrix.Translation(f[:3]) @ Quaternion((f[6], f[3], f[4], f[5])).to_matrix().to_4x4() @ Matrix.Diagonal((*f[7:10], 1)))
for name, x, y, z, yaw, size in read(village, "trees"):
    x, y, z, size = float(x), float(y), float(z), float(size)
    if (Vector((x, 0, z)) - Vector((eye.x, 0, eye.z))).length > 5:
        put(name, Matrix.Translation((x, y, z)) @ turn(float(yaw)) @ Matrix.Scale(size, 4))
for line in read(village, "extras") if os.path.exists(os.path.join(village, "extras.txt")) else []:   # model x z yaw size [height above the ground]
    x, z, yaw, size, up = [float(q) for q in (line[1:] + ["0"])[:5]]
    put(line[0], Matrix.Translation((x, H(x, z) + up, z)) @ turn(yaw) @ Matrix.Scale(size, 4))

# grass around the camera
tuft = mm.Model("tuft")
for i in range(26):
    a, r = rnd.uniform(0, 6.28), 0.5 * math.sqrt(rnd.random())
    foot, lean = Vector((r * math.cos(a), 0, r * math.sin(a))), Vector((rnd.uniform(-0.1, 0.1), rnd.uniform(0.16, 0.36), rnd.uniform(-0.1, 0.1)))
    side = Vector((math.cos(a * 7), 0, math.sin(a * 7))) * 0.016
    tuft.face(("grass", "leafLight", "leaf")[i % 3], (foot - side, foot + side, foot + lean))
blades = tuft.done()
blades.hide_render = True
homes = [(float(s[1]), float(s[3])) for s in read(village, "sites")]
for i in range(9000):
    a, r = rnd.uniform(0, 6.28), 60 * rnd.random() ** 0.8
    x, z = eye.x + r * math.cos(a), eye.z + r * math.sin(a)
    y = H(x, z)
    if y < -0.02 or any(abs(a - x) < 3 and abs(b - z) < 3 for a, b in homes):
        continue
    c = bpy.data.objects.new("grass", blades.data)
    scene.collection.objects.link(c)
    c.matrix_world = FLIP @ Matrix.Translation((x, y, z)) @ turn(rnd.uniform(0, 360)) @ Matrix.Scale(rnd.uniform(0.7, 1.3), 4)

look = (FLIP @ aim - FLIP @ eye).normalized()
camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
camera.data.lens, camera.data.clip_end = lens, 900
camera.location, camera.rotation_mode, camera.rotation_quaternion = FLIP @ eye, "QUATERNION", look.to_track_quat("-Z", "Y")
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy, sun.data.angle, sun.data.color = 5.5, 0.02, (1, 0.72, 0.42)
heading = math.atan2(look.x, look.y)
sun.rotation_mode, sun.rotation_euler = "XYZ", (math.radians(68), 0, -heading + math.radians(float(os.environ.get("SUN", "120"))))
for o in (camera, sun):
    scene.collection.objects.link(o)
scene.world = bpy.data.worlds.new("world")
scene.world.use_nodes = True
nodes, links = scene.world.node_tree.nodes, scene.world.node_tree.links
where, part, ramp = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeValToRGB")
links.new(where.outputs["Generated"], part.inputs[0])
links.new(part.outputs[2], ramp.inputs[0])
links.new(ramp.outputs[0], nodes["Background"].inputs[0])
ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (1, 0.62, 0.32, 1), (0.16, 0.33, 0.62, 1)
ramp.color_ramp.elements[1].position = 0.55
ramp.color_ramp.elements.new(0.12).color = (0.95, 0.74, 0.55, 1)
nodes["Background"].inputs[1].default_value = 0.85
scene.camera, scene.render.engine, scene.cycles.samples = camera, "CYCLES", samples
scene.cycles.use_denoising, scene.cycles.max_bounces = os.environ.get("DENOISE", "1") == "1", 4
scene.render.resolution_x, scene.render.resolution_y = int(wide), int(high)
scene.view_settings.view_transform = "Standard"
scene.render.filepath = os.path.abspath(out)
bpy.ops.render.render(write_still=True)
