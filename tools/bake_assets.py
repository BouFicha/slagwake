"""Run our Blender scripts on the fetched art: trees, first-person arms, the Ash Legion soldier; blue the gun steel.

    python tools/bake_assets.py            # everything
    python tools/bake_assets.py arms       # one bake: trees, arms, soldier or guns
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
BLUING = (0.42, 0.45, 0.5)  # albedo multiplier on metal: dark, slightly blue oxide instead of bare steel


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
            metal = np.asarray(Image.open(arm).convert("RGB"), np.float32)[..., 2:3] / 255
            c *= 1 - metal * (1 - np.array(BLUING, np.float32))
            name = diff.split("_diff_")[0] + "_blued.png"
            Image.fromarray((c * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, name))
            done.append(name)
    assert done, "no gun textures found"
    return done


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")] or [*BAKES, "guns"]
    preview = "--preview" in sys.argv
    if not os.path.isdir(UAL) or not os.path.isdir(PH):
        sys.exit("fail: run python tools/fetch_assets.py first")
    for name in names:
        if name == "guns":
            print("ok: guns: " + ", ".join(blue_guns()))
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
