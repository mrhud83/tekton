"""Fixed views of the corner, path traced, with the island's own mist and an eye for paint.
    python tools/corner/shot.py scene.blend out_dir --cams front,door,lane,up [--width 1280 --height 720 --samples 40] [--hour dawn|dusk]"""
import sys, os, math, time; sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "lookdev"))
import bpy, numpy as np
from mathutils import Vector
A = sys.argv[1:]; opt = lambda k, d: A[A.index(k) + 1] if k in A else d
bpy.ops.wm.open_mainfile(filepath=os.path.abspath(A[0])); scene = bpy.context.scene; OUT = os.path.abspath(A[1]); os.makedirs(OUT, exist_ok=True); HOUR = opt("--hour", "dawn"); LIB = os.path.join(os.environ["TEKTON_ASSET_CACHE"], "polyhaven")
VIEWS = {"front": ((-1.6, -8.3, 1.62), (0.45, 0.0, 2.25), 72), "door": ((-0.75, -3.0, 2.02), (0.35, 0.3, 1.75), 66), "lane": ((-5.6, -7.0, 1.10), (6.0, -4.6, 2.5), 68), "up": ((0, -7.5, 21), (0, -1.2, 0), 58), "stone": ((2.0, -3.3, 1.75), (3.0, -1.0, 1.15), 55), "beds": ((-3.9, -4.6, 1.9), (-1.2, -0.6, 1.35), 64)}
SKY = {"dawn": ("kloofendal_misty_morning", 1.0, (1.0, 0.99, 0.97), 200), "dusk": ("kiara_1_dawn", 0.35, (0.62, 0.72, 1.0), 40)}[HOUR]
def light():
    w = bpy.data.worlds.new("w"); scene.world = w; w.use_nodes = True; nt = w.node_tree; N, L = nt.nodes.new, nt.links.new; bg = nt.nodes["Background"]; d = os.path.join(LIB, SKY[0]); d = os.path.join(d, "4k" if os.path.isdir(d + "/4k") else "1k"); f = [x for x in os.listdir(d) if x.endswith(".hdr")][0]
    tc, mp, e, m = N("ShaderNodeTexCoord"), N("ShaderNodeMapping"), N("ShaderNodeTexEnvironment"), N("ShaderNodeMix"); mp.inputs["Rotation"].default_value = (0, 0, math.radians(SKY[3])); e.image = bpy.data.images.load(os.path.join(d, f)); L(tc.outputs["Generated"], mp.inputs[0]); L(mp.outputs[0], e.inputs[0]); m.data_type = "RGBA"; m.blend_type = "MULTIPLY"; m.inputs[0].default_value = 1; L(e.outputs[0], m.inputs[6]); m.inputs[7].default_value = (*SKY[2], 1); L(m.outputs[2], bg.inputs[0]); bg.inputs[1].default_value = SKY[1]
    if HOUR == "dawn": s = bpy.data.lights.new("sun", "SUN"); s.energy = float(opt("--sun", "1.3")); s.color = (1.0, 0.86, 0.68); s.angle = 0.12; o = bpy.data.objects.new("sun", s); scene.collection.objects.link(o); o.rotation_euler = Vector((-0.80, 0.42, -0.42)).to_track_quat("-Z", "Y").to_euler()
if __name__ == "__main__":
    light(); c = scene.cycles; scene.render.engine = "CYCLES"; c.samples = int(opt("--samples", "40")); c.use_denoising = True; c.max_bounces = 6; c.diffuse_bounces = 3; c.glossy_bounces = 2; c.transmission_bounces = 3; c.sample_clamp_indirect = 4; c.use_adaptive_sampling = True; c.adaptive_threshold = 0.04
    scene.render.use_persistent_data = True; scene.render.film_transparent = True; vl = scene.view_layers[0]; vl.use_pass_z = True; vl.use_pass_normal = True; vl.use_pass_position = True; scene.render.resolution_x, scene.render.resolution_y = int(opt("--width", "1280")), int(opt("--height", "720")); scene.view_settings.view_transform = "Raw"; im = scene.render.image_settings; im.media_type = "MULTI_LAYER_IMAGE"; im.file_format = "OPEN_EXR_MULTILAYER"; im.color_depth = "32"
    cam = bpy.data.cameras.new("eye"); co = bpy.data.objects.new("eye", cam); scene.collection.objects.link(co); scene.camera = co; cam.clip_start = 0.05; T = time.time()
    for k in opt("--cams", "front").split(","):
        at, to, fov = VIEWS[k]; co.location = at; co.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); cam.angle = math.radians(fov); f = f"{OUT}/{HOUR}_{k}.exr"; scene.render.filepath = f; bpy.ops.render.render(write_still=True); print(k, round(time.time() - T), "s", flush=True)
