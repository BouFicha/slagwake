# Slagwake

Unity 6.5 URP first-person arena roguelite shooter, made for Steam. The plan, pillars and art direction are in `docs/PLAN.md`. Follow them.

- Identity: commit, push and open PRs as BouFicha (see global memory). No Claude attribution.
- Work happens in GitHub issues grouped by milestone (M0 to M6). One issue per branch: `<type>/<area>-<task>`.
- Code goes in `Assets/_Slagwake/Scripts/{Runtime,Editor,Tests}` with assembly definitions. Namespace `Slagwake`.
- Gameplay numbers go in ScriptableObjects. Pool anything spawned in combat.
- Blender sources go in `blender/` and FBX exports in `Assets/_Slagwake/Art/`. Binaries go through Git LFS (`.gitattributes`).
- Verify every C# change with `python tools/compile_check.py --tests`. It compiles against the installed editor's DLLs and runs the pure-logic EditMode tests without opening Unity. Unity's own compile and test run (`Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode`) stay the final word once the editor is licensed.
- Keep rules in plain C# classes (`HealthPool`, `MovementMotor`, ...) and MonoBehaviours thin, so the rules are testable outside Unity.
- Use the Unity and Blender MCP tools when the editors are open.
- Never commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`.
