# Slagwake plan

## Pitch

**Slagwake** is a fast first-person arena roguelite shooter. You are a salvage frame woken inside **Kiln-9**, an orbital foundry that is burning down. You fight through a chain of hand-built arenas in a random order, pick **alloys** that change how your weapon behaves, and try to reach the core before the station falls into the sun. When you die you keep **slag**, which unlocks new frames and weapons for the next run.

A run takes about 25 minutes. One session of play is one run.

**Who it's for:** players of fast FPS games and action roguelites who want a short, intense run they can finish in one sitting.

## Pillars

Every feature has to serve at least one of these. If it serves none, cut it.

1. **Movement is your defense.** Always-fast running, slide, dash and double jump. Standing still gets you killed. Enemies are built to punish campers, not players who move.
2. **Every shot lands hard.** Recoil, hit-stop, impact sparks, enemy flinch, weighty audio. A missed shot should still feel good to fire.
3. **Heat you can read.** The art uses dark brutalist metal with one hot accent. **Molten orange means danger** (enemy shots, hazards). **Cyan means you** (your shots, pickups, UI). You can read a fight in a screenshot.

## Art direction

- **Style:** stylized and low-to-mid poly with clean hard-surface shapes, modelled in Blender. No photoreal textures. Trim sheets and flat PBR materials with edge wear. This is a look a small team can make well and keep consistent.
- **Light:** dark spaces lit by molten metal, emissive panels and volumetric haze. Strong silhouettes.
- **Palette:** gunmetal `#1B1E23`, soot `#2C2F36`, steel `#6B7280`, molten `#FF6A1A`, ember `#FFB238`, coolant cyan `#35E0F0`.
- **UI:** a minimal diegetic-feel HUD with thin lines, monospaced numbers and cyan on dark. Menus share the same type system.
- **Reference first:** before the art pass (M3), collect a reference board in `docs/art/` and get it approved before modelling.

## Tech

| Area | Choice |
| ---- | ------ |
| Engine | Unity 6.5 (`6000.5.3f1`), URP |
| Input | Input System (keyboard and mouse, gamepad, Steam Deck) |
| UI | UI Toolkit for menus and HUD |
| AI | NavMesh (`com.unity.ai.navigation`) |
| Data | ScriptableObjects for weapons, enemies, alloys and arenas |
| Steam | Steamworks.NET (achievements, cloud saves, rich presence) |
| Art | Blender 5.3. Sources in `blender/` (LFS), FBX exports in `Assets/_Slagwake/Art/` |
| Tests | Unity Test Framework: EditMode tests for game logic, PlayMode tests for the smoke run |
| AI tooling | MCP for Unity and MCP for Blender, so Claude can drive both editors |

### Repo layout

```
Assets/_Slagwake/
  Art/          FBX, materials, textures, VFX
  Audio/
  Prefabs/
  Scenes/       Boot, MainMenu, Run, arenas
  Scripts/
    Runtime/    Slagwake.Runtime.asmdef
    Editor/     Slagwake.Editor.asmdef
    Tests/      EditMode and PlayMode
  Settings/     URP assets, volume profiles
  UI/           UXML, USS
blender/        .blend sources (LFS)
docs/           PLAN.md, art reference, store copy
```

Rules:
- Gameplay values live in ScriptableObjects, not in code, so tuning needs no recompile.
- Projectiles, VFX and enemies are pooled. Nothing is instantiated during combat.
- Target 120 fps at 1080p on a GTX 1660-class GPU, and 60 fps on Steam Deck.

## Milestones

### M0: Foundation
- Unity project on URP, product name and company set, Git LFS
- MCP for Unity and MCP for Blender linked to Claude Code
- Folder layout, assembly definitions, Boot scene, input actions for the FPS
- GitHub Actions: build and test with GameCI (needs a Unity license secret)

### M1: One good fight (vertical slice)
Acceptance: a build where you can play one fight that already feels good.
- FPS controller: always-fast run (no sprint key), jump, double jump, slide, dash (Shift), coyote time, FOV kick
- One weapon, the **Rivet Driver**, with full feel: recoil, hit-stop, muzzle flash, tracers, impact decals, camera shake, audio
- One enemy, the **Scrap Drone**: hovers, strafes and fires slow molten bolts
- One greybox arena with spawn waves
- Health, damage, death and restart
- HUD: health, ammo, crosshair with hit marker, damage direction

### M2: Core loop
- Run structure: arena, reward choice, next arena, boss
- 3 more enemies: **Crawler** (melee rusher), **Welder** (shielded, beam), **Mortar** (lobbed arcs)
- Alloy system with 12 alloys, for example ricochet, burn, chain arc and overpressure
- Main menu, pause, settings (sensitivity, FOV, key binds, audio, graphics, accessibility), saves

### M3: Art pass, zone 1 (the Smelter)
- Approved reference board
- Blender modular kit with trim sheets, props and the 2 frames' viewmodels
- Lighting, post-processing, VFX and audio pass
- Target: Steam-capsule-quality screenshots of zone 1

### M4: Content
- Zone 2 (**Cooling Vaults**) and zone 3 (**The Core**), 6 arenas per zone
- 3 bosses, 4 weapons, 8 enemies, 40 alloys
- Meta progression with slag: frames, weapons, alloy pool unlocks

### M5: Steam
- Steamworks.NET: achievements, cloud saves
- Gamepad polish and Steam Deck target
- Store page: capsules, screenshots, trailer, description
- Demo for a Steam Next Fest

### M6: Launch
- Playtests, balance, performance pass, localization (EN, FR, then others)
- Release

## Not in v1.0

Multiplayer, a level editor, a story campaign, console ports, procedural level geometry (arenas are hand-built and only their order is random).
