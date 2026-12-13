# Art previews

Every image here is rendered from a script in `blender/scripts/`, so it can be rebuilt after any change.

| Image | Script |
| ----- | ------ |
| `style-frame-01-smelter.png` | `style_frame_smelter.py`: zone 1, first-person, mid-fight |
| `rivet-driver.png` | `hero_rivet_driver.py`: starter weapon (also exports FBX) |
| `hud-mock-02.png` | `hud-mock.html` over the style frame, screenshotted at 1920x1080. The Unity HUD (`Assets/_Slagwake/UI/Hud.uss`) follows it. |

```
blender -b --python blender/scripts/style_frame_smelter.py -- docs/art/style-frame-01-smelter.png [--fast]
```

Colour rule from the plan: **molten orange = enemy and hazard, cyan = player.**
