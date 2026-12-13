# Slagwake

Unity 6.5 URP grounded single-player FPS (1951, invented country), made for Steam. The plan, pillars and art direction are in `docs/PLAN.md`, the story in `docs/STORY.md`. Follow them. Redesign progress and handoff: `docs/REDESIGN.md` (read it first after a context reset).

- Identity: commit, push and open PRs as BouFicha (see global memory). No Claude attribution.
- Work happens in GitHub issues (redesign epic #26, phases #27 to #33). One issue per branch: `<type>/<area>-<task>`.
- Code goes in `Assets/_Slagwake/Scripts/{Runtime,Editor,Tests}` with assembly definitions. Namespace `Slagwake`.
- Gameplay numbers go in ScriptableObjects. Pool anything spawned in combat.
- Third-party art is fetched (`tools/fetch_assets.py`, list in `tools/assets.json`) and our Blender scripts bake from it (`tools/bake_assets.py`) into `Assets/_Slagwake/ThirdParty/`. Only `.meta` files are committed there. CC0 only, or credited in CREDITS.md; never CC-BY-NC.
- Blender scripts go in `blender/scripts/`. Our own small binaries (fonts, UI art) go through Git LFS (`.gitattributes`).
- Verify every C# change with `python tools/compile_check.py --tests`. It compiles against the installed editor's DLLs and runs the pure-logic EditMode tests without opening Unity. Unity's own compile and test run (`Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode`) stay the final word once the editor is licensed.
- Keep rules in plain C# classes (`HealthPool`, `MovementMotor`, ...) and MonoBehaviours thin, so the rules are testable outside Unity.
- Use the Unity and Blender MCP tools when the editors are open.
- Never commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`.
