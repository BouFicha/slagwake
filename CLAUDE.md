# Slagwake

Unity 6.5 URP first-person arena roguelite shooter, made for Steam. The plan, pillars and art direction are in `docs/PLAN.md`. Follow them.

- Identity: commit, push and open PRs as BouFicha (see global memory). No Claude attribution.
- Work happens in GitHub issues grouped by milestone (M0 to M6). One issue per branch: `<type>/<area>-<task>`.
- Code goes in `Assets/_Slagwake/Scripts/{Runtime,Editor,Tests}` with assembly definitions. Namespace `Slagwake`.
- Gameplay numbers go in ScriptableObjects. Pool anything spawned in combat.
- Blender sources go in `blender/` and FBX exports in `Assets/_Slagwake/Art/`. Binaries go through Git LFS (`.gitattributes`).
- Use the Unity and Blender MCP tools when the editors are open. Otherwise use batchmode: `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode`.
- Never commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`.
