# Slagwake plan

The first plan (a neon orbital-foundry arena roguelite) was dropped on 2026-12-13. This is the redesign. Progress and handoff notes are in `docs/REDESIGN.md`. The story is in `docs/STORY.md`.

## Pitch

**Slagwake** is a grounded single-player first-person shooter set in winter 1951 in Varnhal, an invented mountain country. You are Sergeant Elias Ward, the last man of a recon section, and you have three missions to stop the Ash Legion before its poison shells reach the capital: a steelworks at night, a rail depot at dusk and a mountain battery at dawn.

Each mission takes 10 to 15 minutes. The whole campaign fits in one evening.

**Who it's for:** players who like classic single-player war campaigns and want a short, well-made one with real weight and real places.

## Pillars

Every feature has to serve at least one of these. If it serves none, cut it.

1. **Real weight.** Grounded movement (walk, sprint, crouch, jump), aiming down sights, a bolt-action rifle that rewards a careful shot, recoil and loud, punchy guns. Enemies die fast and so do you.
2. **Places that feel real.** Real-world scale, PBR materials, HDRI skies, fog and light from real sources: moonlight, sodium lamps, floodlights, furnaces and a low sun. Every map is a place with a history, not an arena.
3. **Short and clear.** Every mission has 3 or 4 objectives, a radio voice that tells you what matters, and no padding.

## References

We study the genre; we copy nothing (no names, maps, characters, art or music from other games).

- **Classic WWII-era campaign shooters:** bolt-action rhythm, iron and scoped sights, short radio lines, objective markers on a compass.
- **Modern grounded shooters:** minimal HUD, a compass strip, red-edge damage vignette, health that recovers when you stay in cover.
- **Industrial night photography:** sodium-orange lamps against blue moonlight, steam, wet concrete, searchlight beams in fog.

## Art direction

- **Realistic PBR.** Models, textures and skies come from CC0 libraries (Poly Haven, ambientCG, Quaternius) and from our own Blender scripts. Real scale: a door is 2.1 m, a rail gauge is 1.435 m.
- **Palette:** muted and cold, with warm light sources. Steel grey, wet concrete, pine green, snow white, rust and sodium orange. No neon.
- **Light per mission:** night (moonlight, sodium lamps, searchlights, the furnace glow), dusk (low orange sun, long shadows, haze), dawn (cold blue fog, pink sky, the sun breaking over the ridge).
- **Post:** ACES tone mapping, a little bloom, vignette and film grain. Colour grading per mission.
- **The Ash Legion:** grey wool coats, rubber gas masks, steel helmets with a crest. Readable at 50 m.
- **Type:** Stardos Stencil for titles (military crate stencil), Barlow Condensed for the interface, Courier Prime for briefings, radio and the intro crawl. All OFL.
- **HUD:** small and quiet. Compass strip with the objective marker at the top, objective line under it, ammo count bottom right, health shown only as a red vignette, hit marker, damage direction.

## Gameplay

- **Movement:** walk 4.2 m/s, sprint 6.8 m/s (no shooting while sprinting), crouch 2.2 m/s with a lower eye line, a modest jump. No double jump, no dash.
- **Weapons:** the **M38 rifle** (bolt action, 5 rounds, scoped, one or two hits), the **P9 service pistol** (semi-auto, 8 rounds). Switch with 1 and 2 or the mouse wheel. Right mouse button aims down sights.
- **Health:** 100. It starts to come back after 5 seconds without damage.
- **Enemies:** Legion riflemen with machine carbines. They patrol, react to sight and gunfire, move to firing positions, shoot in bursts with spread, flinch when hit, and die. Tuning lives in ScriptableObjects.
- **Objectives:** reach a place, use something (hold E), clear an area, hold a position for a time.

## Tech

| Area | Choice |
| ---- | ------ |
| Engine | Unity 6.5 (`6000.5.3f1`), URP |
| Input | Input System (keyboard and mouse, gamepad) |
| UI | UI Toolkit for menus and HUD |
| AI | NavMesh (`com.unity.ai.navigation`) |
| Data | ScriptableObjects for weapons, enemies and missions |
| Models | glTF from Poly Haven (imported with glTFast), FBX from our Blender scripts |
| Art | Blender 5.3, run headless from scripts in `blender/scripts/` |
| Tests | Unity Test Framework: EditMode tests for rules, PlayMode smoke tests per mission |
| AI tooling | MCP for Unity and MCP for Blender |

### Assets: fetched, not committed

GitHub's LFS quota is too small for third-party art, so it is downloaded instead of committed:

1. `python tools/fetch_assets.py` downloads every asset listed in `tools/assets.json` into `Assets/_Slagwake/ThirdParty/` and checks each file's hash.
2. `python tools/bake_assets.py` runs our Blender scripts on them: the dressed soldier, the first-person arms, the machine carbine.
3. Unity imports them. Their `.meta` files **are** committed so GUIDs stay stable and scenes keep their references.

Every source must be CC0, or credited in `CREDITS.md` with a licence that allows commercial use. Never CC-BY-NC.

### Repo layout

```
Assets/_Slagwake/
  Audio/
  Data/         ScriptableObjects
  Prefabs/
  Scenes/       Boot, MainMenu, M1_Steelworks, M2_RailDepot, M3_HollowRidge
  Scripts/      Runtime, Editor, Tests (assembly definitions)
  ThirdParty/   fetched and baked art (only .meta committed)
  UI/           UXML, USS, fonts
blender/scripts/  headless Blender scripts
tools/          fetch, bake, compile check
docs/           plan, story, redesign log, art
```

Rules:
- Gameplay values live in ScriptableObjects, not in code.
- Scenes, prefabs and data are generated by editor builders (`Slagwake > Build ...`), so a rebuild always gives the same result.
- Projectiles, effects and enemies are pooled. Nothing is instantiated during combat.
- Target 60 fps at 1080p on a GTX 1660-class GPU.

## Milestones

- **R1: Redesign** (epic #26). Phases A to G: docs and assets, player, enemies, maps, menus, audio, polish and build.
- **R2: Steam.** Steamworks.NET achievements and cloud saves, store page, capsules, trailer, a demo of mission 1.
- **R3: Launch.** Playtests, balance, performance, localization (EN, FR), release.

## Not in v1.0

Multiplayer, vehicles, an open world, a level editor, console ports.
