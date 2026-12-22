"""Normal and material-id frames for the ink pass (ink.py), made the way render.py's position_frame makes
positions: a very cheap second render with every surface showing one of its own properties.

As a hook in render.py, after the frame is rendered (three lines, where `pos, cover` are made for mist):

    import buffers
    nrm = buffers.normal_frame(scene, stem + "-nrm.exr"); ident = buffers.id_frame(scene, stem + "-id.exr")
    post = lambda lin: ink.apply(mist_or_lin(lin), pos, nrm, ident, cover, eye, T=T)      # see docs/INK.md

Run as a script it does that without touching render.py: it runs render.py with the same arguments and
then saves, per camera, the linear frame (after mist), positions, cover, normals, ids and the mist's
transmittance as .npy, so the pass can be worked on without rendering again:

    python buffers.py <slice dir> <out dir> --mode look --cams market --weather mist --samples 16 --width 960
"""
import math, os, sys

def _override(scene, name, build, path, samples):
    """Renders the scene with one emission material on everything; returns (h, w, 4) floats, top row first."""
    import bpy, numpy as np
    mt = bpy.data.materials.get(name)
    if not mt:
        mt = bpy.data.materials.new(name); mt.use_nodes = True; t = mt.node_tree; t.nodes.clear()
        e, o = t.nodes.new("ShaderNodeEmission"), t.nodes.new("ShaderNodeOutputMaterial")
        t.links.new(build(t), e.inputs["Color"]); t.links.new(e.outputs[0], o.inputs[0])
    vl, im, cy, r = scene.view_layers[0], scene.render.image_settings, scene.cycles, scene.render
    keep = (cy.samples, cy.use_denoising, r.film_transparent, im.color_mode, im.color_depth, r.filepath, cy.sample_clamp_direct, cy.sample_clamp_indirect)
    vl.material_override = mt; cy.samples = samples; cy.use_denoising = False; r.film_transparent = True
    im.color_mode = "RGBA"; im.color_depth = "32"; r.filepath = path; cy.sample_clamp_direct = cy.sample_clamp_indirect = 0
    bpy.ops.render.render(write_still=True)
    vl.material_override = None
    cy.samples, cy.use_denoising, r.film_transparent, im.color_mode, im.color_depth, r.filepath, cy.sample_clamp_direct, cy.sample_clamp_indirect = keep
    img = bpy.data.images.load(path); img.alpha_mode = "CHANNEL_PACKED"; w, h = img.size
    a = np.empty(w * h * 4, dtype="float32"); img.pixels.foreach_get(a); bpy.data.images.remove(img); os.remove(path)
    return a.reshape(h, w, 4)[::-1]

def normal_frame(scene, path):
    """World normal (unit, Blender axes, z up) of what each pixel sees; zero where nothing was hit."""
    import numpy as np
    def build(t):
        g, v = t.nodes.new("ShaderNodeNewGeometry"), t.nodes.new("ShaderNodeVectorMath")
        v.operation = "MULTIPLY_ADD"; v.inputs[1].default_value = (0.5,) * 3; v.inputs[2].default_value = (0.5,) * 3
        t.links.new(g.outputs["Normal"], v.inputs[0]); return v.outputs[0]
    a = _override(scene, "ink-normal", build, path, 4); c = a[..., 3:4]
    n = a[..., :3] / np.maximum(c, 1e-6) * 2 - 1; ln = np.linalg.norm(n, axis=-1, keepdims=True)
    return (n / np.maximum(ln, 1e-6) * (c > 0.02)).astype("float32")

def material_names(scene):
    return sorted({o.name.split(".")[0] for o in scene.objects if o.type == "MESH"})

SOFT = ("leaf", "grass", "reed")   # materials the ink leaves alone (ink.INK["soft"] takes their ids)
ROUGH = ("bark", "stone", "land")  # materials whose many small folds are drawn faintly (ink.INK["rough"])

def id_frame(scene, path):
    """Material id of what each pixel sees, a small whole number (0 = nothing). Objects are one per material
    in a slice (wall, timber, tile...), so the id is 1 + the place of the object's base name in names(scene).
    One sample per pixel: ids must not be averaged."""
    import numpy as np
    names = material_names(scene)
    for o in scene.objects:
        if o.type == "MESH": o.pass_index = names.index(o.name.split(".")[0]) + 1
    def build(t):
        i, m = t.nodes.new("ShaderNodeObjectInfo"), t.nodes.new("ShaderNodeMath")
        m.operation = "DIVIDE"; m.inputs[1].default_value = 256.0
        t.links.new(i.outputs["Object Index"], m.inputs[0]); return m.outputs[0]
    a = _override(scene, "ink-id", build, path, 1)
    return np.where(a[..., 3] > 0.5, np.rint(a[..., 0] * 256), 0).astype("int16")

if __name__ == "__main__":
    import numpy as np, json
    here = os.path.dirname(os.path.abspath(__file__)); src = os.path.join(here, "render.py")
    if "--keep-exr" not in sys.argv: sys.argv.append("--keep-exr")
    g = {"__name__": "__main__", "__file__": src}
    exec(compile(open(src).read(), src, "exec"), g)       # render.py is a script: run it, keep its scene and cameras
    import bpy, grade, mist
    scene, frames, L = g["scene"], g["frames"], g["L"]
    for name, _, png in g["results"]:
        stem = png[:-4]; cd = bpy.data.cameras[name]; co = next(o for o in scene.objects if o.data == cd); scene.camera = co   # a mesh may share the name
        lin = np.array(grade.load_exr(stem + ".exr")); os.remove(stem + ".exr")
        pos, cover = g["position_frame"](stem + "-pos.exr")
        nrm, ident = normal_frame(scene, stem + "-nrm.exr"), id_frame(scene, stem + "-id.exr")
        eye = np.array(co.location, "float32"); T = np.ones(cover.shape, "float32")
        if g["WEATHER"] == "mist":
            h, w = cover.shape; ty = math.tan(cd.angle / 2); m = np.array(co.matrix_world.to_3x3())
            xs = ((np.arange(w) + 0.5) / w * 2 - 1) * ty * w / h; ys = (1 - (np.arange(h) + 0.5) / h * 2) * ty
            r = np.stack([np.broadcast_to(xs, (h, w)), np.broadcast_to(ys[:, None], (h, w)), np.full((h, w), -1.0)], -1); r /= np.linalg.norm(r, axis=-1, keepdims=True)
            sun = tuple(-g["travel"]); one = np.ones_like(lin)
            lit = mist.apply(one, pos, cover, tuple(eye), r @ m.T, sun); air = mist.apply(one * 0, pos, cover, tuple(eye), r @ m.T, sun)
            T = (lit - air)[..., 1].astype("float32"); lin = lin * T[..., None] + air
        for k, v in (("lin", lin.astype("float32")), ("pos", pos), ("cover", cover), ("nrm", nrm), ("id", ident), ("T", T)): np.save(f"{stem}-{k}.npy", v)
        json.dump({"eye": [float(x) for x in eye], "exposure": L["exposure"], "knee": L["knee"], "fov": math.degrees(cd.angle), "names": material_names(scene),
                   "soft": [material_names(scene).index(n) + 1 for n in SOFT if n in material_names(scene)],
                   "rough": [material_names(scene).index(n) + 1 for n in ROUGH if n in material_names(scene)]}, open(stem + "-meta.json", "w"))
        print("buffers", stem)
