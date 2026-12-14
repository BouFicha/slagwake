"""Run our Blender scripts on the fetched art: trees, first-person arms, the Ash Legion soldier; blue the gun steel.

    python tools/bake_assets.py            # everything
    python tools/bake_assets.py arms       # one bake: trees, arms, soldier, guns or grass
    python tools/bake_assets.py --preview  # also write check renders to FetchCache/bake_preview/

Run tools/fetch_assets.py first. Outputs go to Assets/_Slagwake/ThirdParty/Baked/ (only .meta files committed).
Blender: set BLENDER to its executable, or it uses the default Windows install of 5.3.
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLENDER = os.environ.get("BLENDER", r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe")
PH = os.path.join(ROOT, "Assets", "_Slagwake", "ThirdParty", "PolyHaven")
BAKED = os.path.join(ROOT, "Assets", "_Slagwake", "ThirdParty", "Baked")
UAL = os.path.join(ROOT, "FetchCache", "fetch", "quaternius_ual1")
PREVIEW = os.path.join(ROOT, "FetchCache", "bake_preview")

BAKES = {
    "trees": ("bake_trees.py", [os.path.join(PH, "Textures", "pine_tree_01_bark"), os.path.join(BAKED, "Trees")]),
    "arms": ("bake_arms.py", [UAL, PH, os.path.join(BAKED, "Arms")]),
    "soldier": ("bake_soldier.py", [UAL, PH, os.path.join(BAKED, "Soldier")]),
}


GUNS = ["bolt_action_rifle_7_62", "service_pistol"]
BLUING = (0.25, 0.27, 0.32)  # albedo multiplier on metal: near-black blue oxide; lighter reads as chrome in low sun
METAL_ROUGH = 0.6  # least roughness on steel: the scans' 0.3 mirrors bright snow and sky
METAL_AO = 0.45  # occlusion on steel: URP scales reflections by it, and a held gun is seen at grazing angles, where they peak


def blue_guns():
    """The Poly Haven guns' steel albedo is bright bare metal and reads as chrome in game. Darken it where the
    ARM map's metal channel (B) says steel; wood and grips stay as they are."""
    import numpy as np
    from PIL import Image
    out = os.path.join(BAKED, "Guns")
    os.makedirs(out, exist_ok=True)
    done = []
    for model in GUNS:
        tex = os.path.join(PH, "Models", model, "textures")
        for diff in sorted(f for f in os.listdir(tex) if "_diff_" in f and not f.endswith(".meta")):
            arm = os.path.join(tex, diff.replace("_diff_", "_arm_"))
            if not os.path.exists(arm):
                continue
            c = np.asarray(Image.open(os.path.join(tex, diff)).convert("RGB"), np.float32) / 255
            a = np.asarray(Image.open(arm).convert("RGB"), np.float32) / 255
            metal = a[..., 2:3]
            c *= 1 - metal * (1 - np.array(BLUING, np.float32))
            a[..., 0:1] *= 1 - metal * (1 - METAL_AO)  # glTF packing: R occlusion, G roughness, B metal
            a[..., 1:2] += metal * np.maximum(METAL_ROUGH - a[..., 1:2], 0)
            stem = diff.split("_diff_")[0]
            for name, img in ((stem + "_blued.png", c), (stem + "_arm_blued.png", a)):  # "_arm_" makes the import linear
                Image.fromarray((img * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, name))
                done.append(name)
    assert done, "no gun textures found"
    return done


# the five dry clumps drawn at the foot of grass_medium_01's atlas (left, top, right, bottom in the 1k map)
GRASS_CARDS = [(195, 755, 512, 902), (595, 765, 835, 888), (25, 885, 205, 1012), (245, 895, 510, 1012), (590, 880, 800, 1012)]


def grass_cards():
    """Terrain grass cards: each clump of the atlas cut to its own alpha. Needs fetch_assets' cutout PNG."""
    from PIL import Image
    src = Image.open(os.path.join(PH, "Models", "grass_medium_01", "textures", "grass_medium_01_diff_1ka.png")).convert("RGBA")
    out = os.path.join(BAKED, "Grass")
    os.makedirs(out, exist_ok=True)
    done = []
    for i, box in enumerate(GRASS_CARDS):
        card = src.crop(box)
        card = card.crop(card.getchannel("A").point(lambda v: 255 if v > 64 else 0).getbbox())
        name = f"grass_card_{i}.png"
        card.save(os.path.join(out, name))
        done.append(name)
    return done


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")] or [*BAKES, "guns", "grass"]
    preview = "--preview" in sys.argv
    if not os.path.isdir(UAL) or not os.path.isdir(PH):
        sys.exit("fail: run python tools/fetch_assets.py first")
    for name in names:
        if name == "guns":
            print("ok: guns: " + ", ".join(blue_guns()))
            continue
        if name == "grass":
            print("ok: grass: " + ", ".join(grass_cards()))
            continue
        script, args = BAKES[name]
        if preview and name != "trees":
            args = args + [PREVIEW]
        cmd = [BLENDER, "-b", "--factory-startup", "-P", os.path.join(ROOT, "blender", "scripts", script), "--", *args]
        r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        report = [l for l in r.stdout.splitlines() if l.startswith(("tree ", "arms ", "soldier:"))]
        errors = [l for l in (r.stdout + r.stderr).splitlines() if "Error" in l or "Traceback" in l]
        if r.returncode or errors or not report:
            print(f"fail: {name}\n" + "\n".join((errors or r.stderr.splitlines())[-15:]))
            sys.exit(1)
        print(f"ok: {name}: " + "; ".join(report))


if __name__ == "__main__":
    main()
