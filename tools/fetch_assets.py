"""Download the third-party art listed in tools/assets.json. Run it once after cloning, before opening Unity.

    python tools/fetch_assets.py

- Poly Haven models (glTF), textures and HDRIs go to Assets/_Slagwake/ThirdParty/PolyHaven/.
- Zips (Quaternius animation libraries) are kept in FetchCache/fetch/ for tools/bake_assets.py; Unity never sees them.
- Every file is checked against the hash the source publishes (md5 for Poly Haven, sha256 pinned in assets.json
  for zips). Files that are already there and match are skipped, so running it again is cheap.
- Poly Haven "arm" maps (R ambient occlusion, G roughness, B metal) are repacked for URP Lit as "_ms" maps:
  R metal, G occlusion, A smoothness. Needs Pillow and numpy.
- Foliage glTFs (assets.json "cutouts") ship their colour as JPG with the alpha in a separate map: both go into
  one PNG (with the dry colour where asked) and the glTF is pointed at it as a cutout (alphaMode MASK).

Only the .meta files of the downloaded assets are committed (see .gitignore), so GUIDs stay stable.
"""
import hashlib
import json
import os
import re
import sys
import time
import urllib.request
import zipfile
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEST = os.path.join(ROOT, "Assets", "_Slagwake", "ThirdParty")
CACHE = os.path.join(ROOT, "FetchCache", "fetch")
API = "https://api.polyhaven.com"
UA = {"User-Agent": "slagwake-fetch/1.0"}  # Poly Haven asks API users to send a distinct User-Agent


def http(url, tries=4):
    for attempt in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as r:
                return r.read()
        except OSError:  # DNS hiccups and dropped connections happen on long runs: back off and retry
            if attempt == tries - 1:
                raise
            time.sleep(2 ** attempt)


def digest(path, algo):
    h = hashlib.new(algo)
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def download(url, path, md5=None, sha256=None):
    """Fetch url to path unless an identical file is already there. Returns 'skip' or 'got'."""
    algo, want = ("md5", md5) if md5 else ("sha256", sha256)
    if os.path.exists(path) and (not want or digest(path, algo) == want):
        return "skip"
    data = http(url)
    if want and hashlib.new(algo, data).hexdigest() != want:
        raise ValueError(f"{algo} mismatch for {url}")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".part"
    with open(tmp, "wb") as f:
        f.write(data)
    os.replace(tmp, path)
    return "got"


def plan_polyhaven(ph):
    """Yield (url, dest path, md5) for every Poly Haven file, plus arm maps to pack and foliage to cut out."""
    jobs, packs, cutouts = [], [], []
    base = os.path.join(DEST, "PolyHaven")

    def files(asset_id):
        return json.loads(http(f"{API}/files/{asset_id}"))

    for asset_id, res in ph["models"].items():
        listing = files(asset_id)
        g = listing["gltf"][res]["gltf"]
        folder = os.path.join(base, "Models", asset_id)
        gltf_path = os.path.join(folder, os.path.basename(g["url"]))
        jobs.append((g["url"], gltf_path, g["md5"]))
        for rel, f in g["include"].items():
            jobs.append((f["url"], os.path.join(folder, *rel.split("/")), f["md5"]))
        if asset_id not in ph.get("cutouts", {}):
            continue
        for rel in g["include"]:
            m = re.fullmatch(rf"textures/{asset_id}_(.*)diff_{res}\.jpg", rel)
            alpha = m and next((k for k in listing if k.lower() == f"{m.group(1)}alpha"), None)
            if not alpha:
                continue
            a = listing[alpha][res]["png"]
            a_path = os.path.join(CACHE, "alpha", f"{asset_id}_{m.group(1)}alpha_{res}.png")
            jobs.append((a["url"], a_path, a["md5"]))
            colour = os.path.join(folder, *rel.split("/"))
            dry = f"{m.group(1)}dry_diff"
            if ph["cutouts"][asset_id] == "dry" and dry in listing:
                d = listing[dry][res]["jpg"]
                colour = os.path.join(CACHE, "alpha", f"{asset_id}_{dry}_{res}.jpg")
                jobs.append((d["url"], colour, d["md5"]))
            cutouts.append((colour, a_path, gltf_path, rel))

    for asset_id, res in ph["textures"].items():
        f = files(asset_id)
        folder = os.path.join(base, "Textures", asset_id)
        # a few fabrics ship colour variants (col_01, col_02...) instead of one Diffuse map: take the first
        diffuse = "Diffuse" if "Diffuse" in f else sorted(k for k in f if k.startswith("col_"))[0]
        for key, suffix in ((diffuse, "diff"), ("nor_gl", "nor_gl")):
            item = f[key][res]["jpg"]
            jobs.append((item["url"], os.path.join(folder, f"{asset_id}_{suffix}_{res}.jpg"), item["md5"]))
        arm = f["arm"][res]["jpg"]
        arm_path = os.path.join(CACHE, "arm", f"{asset_id}_arm_{res}.jpg")
        jobs.append((arm["url"], arm_path, arm["md5"]))
        packs.append((arm_path, os.path.join(folder, f"{asset_id}_ms_{res}.png")))

    for asset_id, spec in ph.get("model_textures", {}).items():
        if asset_id.startswith("_"):
            continue
        res = spec["res"]
        include = files(asset_id)["gltf"][res]["gltf"]["include"]
        for prefix in spec["maps"]:
            name = f"{asset_id}_{prefix}"
            folder = os.path.join(base, "Textures", name)
            for rel, f in include.items():
                fn = os.path.basename(rel)
                if not fn.startswith(name + "_"):
                    continue
                if f"_arm_{res}" in fn:
                    arm_path = os.path.join(CACHE, "arm", fn)
                    jobs.append((f["url"], arm_path, f["md5"]))
                    packs.append((arm_path, os.path.join(folder, f"{name}_ms_{res}.png")))
                else:
                    jobs.append((f["url"], os.path.join(folder, fn), f["md5"]))

    for asset_id, res in ph["hdris"].items():
        item = files(asset_id)["hdri"][res]["hdr"]
        jobs.append((item["url"], os.path.join(base, "HDRI", f"{asset_id}_{res}.hdr"), item["md5"]))
    return jobs, packs, cutouts


def cutout(colour, alpha, gltf_path, rel):
    """Colour and alpha in one PNG beside the JPG; the glTF's image becomes it and its materials cut out."""
    from PIL import Image
    png_rel = rel[:-len(".jpg")] + "a.png"
    out = os.path.join(os.path.dirname(gltf_path), *png_rel.split("/"))
    if not os.path.exists(out) or os.path.getmtime(out) < max(os.path.getmtime(colour), os.path.getmtime(alpha)):
        rgb = Image.open(colour).convert("RGB")
        rgb.putalpha(Image.open(alpha).convert("L").resize(rgb.size))
        rgb.save(out, optimize=True)
    g = json.load(open(gltf_path, encoding="utf-8"))
    images = [i for i, img in enumerate(g["images"]) if img.get("uri") == rel]
    if not images:
        return "skip"  # already pointed at the PNG
    for i in images:
        g["images"][i].update(uri=png_rel, mimeType="image/png")
    textures = {t for t, tex in enumerate(g["textures"]) if tex["source"] in images}
    for mat in g["materials"]:
        if mat.get("pbrMetallicRoughness", {}).get("baseColorTexture", {}).get("index") in textures:
            mat.update(alphaMode="MASK", alphaCutoff=0.5)
    with open(gltf_path, "w", encoding="utf-8") as f:
        json.dump(g, f)
    return "got"


def pack_ms(arm_path, out_path):
    """Poly Haven ARM (R ao, G rough, B metal) -> URP Lit metallic map (R metal, G ao, A smoothness)."""
    if os.path.exists(out_path) and os.path.getmtime(out_path) >= os.path.getmtime(arm_path):
        return "skip"
    import numpy as np
    from PIL import Image
    arm = np.asarray(Image.open(arm_path).convert("RGB"))
    ms = np.zeros(arm.shape[:2] + (4,), dtype=np.uint8)
    ms[..., 0] = arm[..., 2]
    ms[..., 1] = arm[..., 0]
    ms[..., 3] = 255 - arm[..., 1]
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    Image.fromarray(ms, "RGBA").save(out_path, optimize=True)
    return "got"


def write_credits(spec):
    """CREDITS.md from assets.json and each asset's authors on Poly Haven. Run with --credits after editing the list."""
    ph = spec["polyhaven"]
    ids = [("Models", k) for k in ph["models"]] + [("Textures", k) for k in ph["textures"]] + \
          [("Textures", k) for k in ph.get("model_textures", {}) if not k.startswith("_")] + \
          [("Skies (HDRI)", k) for k in ph["hdris"]]
    with ThreadPoolExecutor(8) as ex:
        infos = list(ex.map(lambda item: json.loads(http(f"{API}/info/{item[1]}")), ids))
    lines = ["# Credits", "",
             "Slagwake uses third-party art under CC0 (public domain). CC0 asks for no credit; we give it anyway.",
             "This file is generated by `python tools/fetch_assets.py --credits` from `tools/assets.json`.", "",
             "## Fonts (SIL Open Font License 1.1, licence files in Assets/_Slagwake/UI/Fonts)", "",
             "- Stardos Stencil by Vernon Adams", "- Barlow Condensed by Jeremy Tribby", "- Courier Prime by Alan Dague-Greene", "",
             "## Animation and rig (CC0)", ""]
    for z in spec["zips"].values():
        lines.append(f"- {z['author']}: [{z['page'].rsplit('/', 1)[-1].replace('.html', '')}]({z['page']})")
    section = None
    for (kind, asset_id), info in zip(ids, infos):
        if kind != section:
            section = kind
            lines += ["", f"## Poly Haven {kind.lower()} (CC0, https://polyhaven.com)", ""]
        authors = ", ".join(info.get("authors", {}).keys())
        lines.append(f"- {info['name']} (`{asset_id}`) by {authors}")
    open(os.path.join(ROOT, "CREDITS.md"), "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    print("wrote CREDITS.md")


def main():
    spec = json.load(open(os.path.join(ROOT, "tools", "assets.json"), encoding="utf-8"))
    if "--credits" in sys.argv:
        write_credits(spec)
        return
    print("Asking Poly Haven for the file list...")
    jobs, packs, cutouts = plan_polyhaven(spec["polyhaven"])
    zips = [(z["url"], os.path.join(CACHE, name + ".zip"), None, z.get("sha256"), name)
            for name, z in spec["zips"].items()]

    failed = []

    def run(job):
        url, path, md5 = job[:3]
        sha = job[3] if len(job) > 3 else None
        try:
            return download(url, path, md5=md5, sha256=sha)
        except Exception as e:  # report every failure at the end instead of stopping at the first
            failed.append(f"{url}: {e}")
            return "fail"

    print(f"{len(jobs)} Poly Haven files, {len(zips)} zips")
    with ThreadPoolExecutor(8) as ex:
        results = list(ex.map(run, jobs + [z[:4] for z in zips]))
    print(f"downloaded {results.count('got')}, already there {results.count('skip')}, failed {results.count('fail')}")

    for url, path, _, _, name in zips:
        if os.path.exists(path):
            out = os.path.join(CACHE, name)
            if not os.path.isdir(out):
                zipfile.ZipFile(path).extractall(out)

    packed = [pack_ms(a, o) for a, o in packs if os.path.exists(a)]
    print(f"packed {packed.count('got')} metallic maps ({packed.count('skip')} up to date)")
    cut = [cutout(*c) for c in cutouts if all(os.path.exists(p) for p in c[:3])]
    print(f"cut out {cut.count('got')} foliage textures ({cut.count('skip')} up to date)")

    if failed:
        print("FAILED:\n  " + "\n  ".join(failed))
        sys.exit(1)
    print("ok")


if __name__ == "__main__":
    main()
