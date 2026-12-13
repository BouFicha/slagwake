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
- [ ] B. Player: grounded movement (sprint, crouch, ADS), rifle + pistol from Poly Haven, weapon switching, real-looking arms
- [ ] C. Enemies: human soldier model + animations (Mecanim humanoid), NavMesh AI (patrol, engage, take cover-ish, shoot with spread), hit reactions, ragdoll-or-death animation
- [ ] D. Maps: 3 scenes built by code: Steelworks (night), Rail Depot (dusk), Hollow Ridge (dawn). PBR, HDRI, props, objectives
- [ ] E. Flow: intro (story crawl), main menu (campaign, settings, credits, quit), mission briefing, pause menu, mission complete / failed screens, save progress
- [ ] F. Audio: gunshots, reloads, footsteps, ambience, music sting
- [ ] G. Polish, tests, Windows build, gameplay video, preview page update

## Notes for the next session

- Art setup: `python tools/fetch_assets.py` (Poly Haven, Quaternius), then `python tools/bake_assets.py` (Blender 5.3: trees, arms, soldier; blued gun textures). Only `.meta` files under `Assets/_Slagwake/ThirdParty/` are committed.
