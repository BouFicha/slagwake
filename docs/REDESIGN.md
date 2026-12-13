# Redesign (started 2026-12-13): handoff and progress

The owner rejected the stylized neon-foundry look. New brief, in their words: "redesign the whole game, multiple maps, an intro menu, a story, the soldier, arms and everything else real; inspire from online resources and similar games." This file is the handoff: read it first after any context reset, then continue at the first unchecked item.

## Direction

- **Grounded, realistic military FPS** in an original setting (no recreation of any existing game).
- Setting and weapons follow what realistic, commercially usable (CC0) assets exist: Poly Haven has a bolt-action rifle, a service pistol, a stick grenade, military crates, gas masks, jerrycans, factory facades, fences, barriers, floodlights, rocks and pines. So: **1951, a fictional mountain-industrial country**.
- Movement becomes grounded: walk, sprint, crouch, jump, aim down sights. No double jump or dash.
- Look: PBR materials, HDRI skies, real-world scale, ACES-style grading, muted palette. No neon.
- HUD: minimal and diegetic-leaning (ammo count, compass, damage vignette, objective line).

## Story (summary; full text in docs/STORY.md)

Operation **Slagwake**, 1951. The Ash Legion, a gas-masked militia, has seized the Kessel valley's steelworks and rail line in the Republic of Varnhal. Sergeant Elias Ward leads what's left of a recon squad through three missions: Kessel Steelworks (night), Brandt Rail Depot (dusk), Hollow Ridge (dawn).

## Asset rules

- CC0 only, unless a credit is recorded in `CREDITS.md`. Never CC-BY-NC.
- Third-party binaries are **not committed** (GitHub LFS quota). `tools/fetch_assets.py` downloads them into `Assets/_Slagwake/ThirdParty/`, and their `.meta` files ARE committed so GUIDs stay stable.
- Sources: Poly Haven (models, textures, HDRIs, API), ambientCG (textures), Quaternius Universal Animation Library (CC0 humanoid animations), MakeHuman/MPFB (CC0 humans).

## Phases

- [x] A. Docs: STORY.md, PLAN.md rewrite, CREDITS.md; fetch_assets.py with the asset list
- [x] B. Player: grounded movement (sprint, crouch, ADS), rifle + pistol from Poly Haven, weapon switching, real-looking arms
- [x] C. Enemies: human soldier model + animations (Mecanim humanoid), NavMesh AI (patrol, engage, take cover-ish, shoot with spread), hit reactions, ragdoll-or-death animation
- [x] D. Maps: 3 scenes built by code: Steelworks (night), Rail Depot (dusk), Hollow Ridge (dawn). PBR, HDRI, props, objectives
- [x] E. Flow: intro (story crawl), main menu (campaign, settings, credits, quit), mission briefing, pause menu, mission complete / failed screens, save progress
- [x] F. Audio: gunshots, reloads, footsteps, ambience, menu march. Synthesised by `tools/make_audio.py` (no third-party sound)
- [x] G. Polish, tests, Windows build, gameplay video, preview page update

## Known gaps (next session)

- Play each mission by hand: soldier accuracy, the Rail Depot hold-out timing, objective pacing. Only the autopilot has played them.
- M2 Rail Depot hills read brown under the dusk sun; the snow layer needs more coverage or a cooler tint.
- The rifle's scope and parts of the receiver read light grey in daylight: their ARM map does not mark them as metal, so the bluing bake skips them.
- The pistol aim pose (sight line turned through the eyes) is new; check it in play.
- Searchlight beams still show faint bands between their shells.

## Notes for the next session

- Setup on a fresh clone: README steps (fetch, bake, make_audio, then `python tools/unity_batch.py BuildMaps`). Scenes, prefabs, data, generated meshes and sounds are rebuilt from code and are gitignored.
- `python tools/unity_batch.py BuildMaps [-sw-maps MENU,M1,M2,M3] [-sw-content-shots 1] [-sw-skyprobe 1]` builds the content, the menu and the missions, sets the build scene list (menu first) and renders every camera under each map's `Shots` to `FetchCache/shots/`. Look at the shots after any visual change.
- Player build: `Unity.exe -batchmode -projectPath . -executeMethod Slagwake.Editor.BuildPlayer.Windows`.
- Record video: `Builds/Windows/Slagwake.exe -sw-mission <1-3> -sw-autopilot -sw-capture <dir> -sw-seconds N`, then ffmpeg. `-sw-mission 4` rolls the ending. Watch a capture before calling a map playable: check shots and smoke tests once passed while the player fell through the terrain.
- Tests: EditMode via `tools/compile_check.py --tests` and `tools/unity_batch.py --tests EditMode`; PlayMode (each built scene loads and runs clean) via `--tests PlayMode`.
- Sky direction: each HDRI's sun sits at azimuth 35.7 (kloppenheim_02), 35.9 (industrial_sunset_02), 34.7 (qwantani_dawn) with rotation 0, and the skybox shows it at `azimuth - _Rotation` (measured by `Shots.SkyProbe`). So `rotation = a0 - wanted azimuth`. Reflections come from `SkyReflection` (rotated to match, sun clamped), not from the raw HDRI.
- Terrain sun: in M3 the side walls shade the battery from an eastern sun; light from the south-east (up the valley) clears them.
