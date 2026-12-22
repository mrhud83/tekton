"""Materials for the look-development renders.

grey: neutral values only, to judge form, depth, contact and shadow.
look: the chosen CC0 family (docs/assets/chosen.csv), graded to the albedo anchors from the Fable
review, blended by the generator's vertex weights (color attribute: R rubble, G dirt, B wear).
"""
import bpy, os, glob

GREY = {
    "wall": 0.62, "roof": 0.48, "timber": 0.12, "door": 0.16, "stone": 0.55, "interior": 0.025,
    "ground": 0.45, "pottery": 0.42, "basket": 0.32, "linen": 0.72, "bark": 0.2, "leaf": 0.18, "grass": 0.4, "reed": 0.45, "ashlar": 0.55, "land": 0.4, "sea": 0.05,
    "marble": 0.66, "paintred": 0.3, "paintochre": 0.46, "paintblue": 0.24, "band": 0.6, "tile": 0.4,
    "needle": 0.13, "broadleaf": 0.17,
    "herb": 0.3,
    "moss": 0.22,
    "flower": 0.7,
    "marble": 0.66, "paintred": 0.3, "paintochre": 0.46, "paintblue": 0.24, "band": 0.6, "tile": 0.4, "thatch": 0.34,
    "wonderstone": 0.4, "seamstone": 0.5, "wonderwater": 0.08, "salt": 0.8, "scorch": 0.1, "hushgreen": 0.3, "petal": 0.8,   # the wonders (wonder.py)
    "thatch": 0.34,
}

def _principled(name, value):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (value, value, value, 1)
    b.inputs["Roughness"].default_value = 0.9
    return m

def apply(objs, far, mode, paint=0.0):
    if mode == "grey":
        for o in objs:
            key = o.name.split(".")[0]
            o.data.materials.clear(); o.data.materials.append(_principled("grey_" + key, GREY.get(key, 0.5)))
        return
    import look
    look.apply(objs, far, paint)

def haze(scene, mode):
    """Aerial perspective: clear in the first 30 m, softening ridges by 2 km."""
    w = scene.world; nt = w.node_tree
    vol = nt.nodes.new("ShaderNodeVolumeScatter"); vol.inputs["Density"].default_value = 0.00012
    vol.inputs["Color"].default_value = (0.78, 0.84, 0.95, 1)
    nt.links.new(vol.outputs[0], nt.nodes["World Output"].inputs["Volume"])
