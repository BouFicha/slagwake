# Slagwake

A grounded single-player first-person shooter. Winter 1951, the invented mountain republic of Varnhal: you are Sergeant Elias Ward, the last man of a recon section, with three missions to stop the Ash Legion before its poison shells reach the capital.

**Status:** early development, heading to Steam. The redesign is under way (epic #26).

- Engine: Unity 6.5 (URP)
- Art: CC0 models, textures and skies (Poly Haven, Quaternius) plus our own Blender scripts
- Plan: [docs/PLAN.md](docs/PLAN.md) · Story: [docs/STORY.md](docs/STORY.md) · Credits: [CREDITS.md](CREDITS.md)

## Open the project

1. Clone: `git lfs install && git clone https://github.com/BouFicha/slagwake.git`
2. Fetch the third-party art (about 500 MB, not in git): `python tools/fetch_assets.py`. Needs Python 3 with Pillow and numpy.
3. Bake our art from it (soldier, arms, trees): `python tools/bake_assets.py`. Needs Blender 5.3.
4. Make the sounds and music: `python tools/make_audio.py`. Needs numpy and scipy.
5. Open the folder in Unity Hub with editor `6000.5.3f1`. Do steps 2 to 4 first: Unity deletes `.meta` files whose assets are missing.
6. Build the prefabs, the menu and the three missions: `python tools/unity_batch.py BuildMaps` (or the `Slagwake` menu in the editor). Scenes, prefabs and generated meshes are rebuilt from code, not committed.

Controls: WASD move, mouse look, left click fire, right click aim, R reload, Shift sprint, C or Ctrl crouch, Space jump, hold E to use, 1 and 2 or the wheel switch weapons, Esc pause. Gamepad works too.

Check code without opening Unity: `python tools/compile_check.py --tests`.

## License

Copyright (c) 2026 BouFicha. All rights reserved. The source is public to read. It is not licensed for reuse or redistribution. Third-party art keeps its own licence (see CREDITS.md).
