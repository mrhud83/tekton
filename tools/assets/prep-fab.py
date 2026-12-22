"""Prepare downloaded Fab (Megascans) packs for look-dev. Run with Blender's Python:

    blender -b --python tools/assets/prep-fab.py -- <fab dir> <out dir> [--pylib <dir with Pillow>]

<fab dir> holds one unzipped folder per listing, as downloaded by the owner under the Fab Standard
License. Those files and everything this writes stay in private/ (never in git: the licence does not
allow redistribution of source files).

Surfaces (a Textures/ folder with *_B, *_N, *_ORM): written as 4K JPG base colour, normal, and
roughness and AO split from ORM, plus the scan size in metres.
3D scans (*.fbx with *_BaseColor/_Normal/_Roughness/_AO): every mesh (a pack may hold many
variants) is centred in plan, its base put on z=0, decimated to up to three levels (40k, 8k, 1.5k
triangles) keeping UVs, and saved as .glb without textures; the textures are written beside it as 4K JPG.
A manifest.json lists every item with kind, size in metres, mean base colour (linear) and files.
"""
import bpy, sys, os, glob, json

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
if "--pylib" in argv: sys.path.insert(0, argv[argv.index("--pylib") + 1])
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
RES = 4096
os.makedirs(OUT, exist_ok=True)


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def mean_linear(im, mask_black=False):
    px = list(im.convert("RGB").resize((128, 128)).getdata())
    if mask_black: px = [p for p in px if sum(p) > 24] or px
    return [round(sum(lin(p[i]) for p in px) / len(px), 4) for i in range(3)]


def save(im, path, size=RES):
    if max(im.size) > size: im = im.resize((size, size), Image.LANCZOS)
    im.convert("RGB").save(path, quality=92)


def meta(folder):
    out = {}
    for f in glob.glob(os.path.join(folder, "*.json")):
        j = json.load(open(f))
        for m in j.get("meta", []) if isinstance(j.get("meta"), list) else []:
            if m.get("key") in ("scanArea", "height", "length", "width"): out[m["key"]] = m.get("value")
        out["id"] = j.get("id", os.path.basename(f)[:-5])
    return out


def metres(text, default):
    try: return float(str(text).lower().replace("m", "").strip())
    except ValueError: return default


manifest = []
for folder in sorted(glob.glob(os.path.join(SRC, "*"))):
    if not os.path.isdir(folder) or os.path.basename(folder) == "zips": continue
    # "cob_wall_tkokecnya_8k_ue_raw" -> "cob_wall": drop the pack suffix, then the listing's id token
    name = "_".join(os.path.basename(folder).split("_8k")[0].replace("_raw", "").split("_")[:-1])
    # two listings can share a title: keep them apart by the id token
    if any(x["name"] == name for x in manifest): name += "_" + os.path.basename(folder).split("_8k")[0].replace("_raw", "").split("_")[-1]
    dst = os.path.join(OUT, name); os.makedirs(dst, exist_ok=True)
    done = os.path.join(dst, "item.json")
    if os.path.exists(done):      # prepared on an earlier run
        manifest.append(json.load(open(done))); continue
    m = meta(folder); item = {"name": name, "id": m.get("id"), "source": os.path.basename(folder), "licence": "Fab Standard License (private, not redistributable)"}
    tex = os.path.join(folder, "Textures")
    if os.path.isdir(tex):
        b = glob.glob(os.path.join(tex, "*_B.*"))[0]; n = glob.glob(os.path.join(tex, "*_N.*"))[0]; orm = glob.glob(os.path.join(tex, "*_ORM.*"))[0]
        base = Image.open(b); save(base, os.path.join(dst, "base.jpg")); save(Image.open(n), os.path.join(dst, "normal.jpg"))
        ao, rough, _ = Image.open(orm).convert("RGB").split()
        save(ao.convert("RGB"), os.path.join(dst, "ao.jpg")); save(rough.convert("RGB"), os.path.join(dst, "rough.jpg"))
        side = metres(str(m.get("scanArea", "2x2")).lower().split("x")[0], 2.0)
        item.update(kind="surface", size_m=side, relief_m=metres(m.get("height"), 0.02), mean_linear=mean_linear(base),
                    files={"base": "base.jpg", "normal": "normal.jpg", "rough": "rough.jpg", "ao": "ao.jpg"})
    else:
        fbx = glob.glob(os.path.join(folder, "*.fbx"))
        if not fbx: print("skipped (no surface textures or FBX)", name); continue
        files = {}
        for key, out in (("BaseColor", "base.jpg"), ("Normal", "normal.jpg"), ("Roughness", "rough.jpg"), ("AO", "ao.jpg"), ("Opacity", "opacity.jpg"), ("Translucency", "translucency.jpg")):
            src = [f for f in glob.glob(os.path.join(folder, f"*_{key}.*")) if "Billboard" not in f]
            if src:
                im = Image.open(src[0]); save(im, os.path.join(dst, out)); files[key.lower()] = out
                if key == "BaseColor": item["mean_linear"] = mean_linear(im, mask_black=True)
        # packs with several meshes (plant variations, scatter stones): every mesh of every FBX is a variant
        variants = {}; size = None
        for path_fbx in sorted(fbx):
            if "_LOD" in path_fbx and "_LOD0" not in path_fbx: continue      # keep the pack's own top level only
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=path_fbx)
            meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
            for k, obj in enumerate(meshes):
                bpy.ops.object.select_all(action="DESELECT")
                bpy.context.view_layer.objects.active = obj; obj.select_set(True)
                bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
                vs = [v.co for v in obj.data.vertices]
                if not vs: continue
                # some packs are authored in centimetres: nothing here is 50 m across
                if max(max(v[i] for v in vs) - min(v[i] for v in vs) for i in range(3)) > 50:
                    for v in obj.data.vertices: v.co *= 0.01
                lo = [min(v[i] for v in vs) for i in range(3)]; hi = [max(v[i] for v in vs) for i in range(3)]
                off = ((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2])
                for v in obj.data.vertices: v.co.x -= off[0]; v.co.y -= off[1]; v.co.z -= off[2]
                obj.data.materials.clear()
                tris = sum(len(p.vertices) - 2 for p in obj.data.polygons); lods = {}
                vname = f"v{len(variants):02d}"
                for label, target in (("lod0", 40000), ("lod1", 8000), ("lod2", 1500)):
                    if tris > target:
                        mod = obj.modifiers.new("dec", "DECIMATE"); mod.ratio = target / tris
                        bpy.ops.object.modifier_apply(modifier=mod.name)
                        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
                    elif lods: continue
                    out_file = f"{vname}_{label}.glb"
                    bpy.ops.export_scene.gltf(filepath=os.path.join(dst, out_file), use_selection=True, export_materials="NONE", export_yup=True)
                    lods[label] = {"file": out_file, "triangles": tris}
                variants[vname] = {"size_m": [round(hi[i] - lo[i], 3) for i in range(3)], "lods": lods}
                size = size or variants[vname]["size_m"]
        item.update(kind="scan", size_m=size, variants=variants, files=files)
    json.dump(item, open(os.path.join(dst, "item.json"), "w"), indent=1)
    manifest.append(item); print("prepared", name, item.get("kind"), item.get("size_m"))
json.dump(manifest, open(os.path.join(OUT, "manifest.json"), "w"), indent=1)
print("wrote", len(manifest), "items to", OUT)
