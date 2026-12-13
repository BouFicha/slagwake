# Slagwake

A fast first-person arena roguelite shooter. You are a salvage frame waking inside Kiln-9, an orbital foundry that is burning down. Move fast, hit hard, and melt your way to the core.

**Status:** early development, heading to Steam.

- Engine: Unity 6.5 (URP)
- Art: Blender 5.3
- Plan: [docs/PLAN.md](docs/PLAN.md)

## Open the project

1. Install Git LFS, then clone: `git lfs install && git clone https://github.com/BouFicha/slagwake.git`
2. Open the folder in Unity Hub with editor `6000.5.3f1`.
3. Run **Slagwake > Build M1 Greybox** once. It generates the arena scene, player, Scrap Drone, effects, data and HUD from code.
4. Open `Assets/_Slagwake/Scenes/Arena_Greybox.unity` and press Play.

Controls: WASD move, mouse look, Left click fire, R reload, Space jump (twice in the air), Shift dash, Ctrl or C slide. Gamepad works too.

Check code without opening Unity: `python tools/compile_check.py --tests`.

## License

Copyright (c) 2026 BouFicha. All rights reserved. The source is public to read. It is not licensed for reuse or redistribution.
