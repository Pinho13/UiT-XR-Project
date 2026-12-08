# Monitor and keypad model generators

Stdlib-only Python generators (same pipeline as `Tools/VRHeadset`) for the classroom PC monitor and the
door code keypad. Each writes a Wavefront OBJ + MTL: metres, Y up, one closed `o` object per part,
outward normals, CCW winding, triangles/quads only.

## Regenerate

```sh
python Tools/Interactables/generate_monitor.py          # -> Assets/Models/Monitor/Monitor.obj + .mtl
python Tools/Interactables/generate_keypad.py           # -> Assets/Models/Keypad/Keypad.obj + .mtl
python Tools/Interactables/validate_monitor_keypad.py   # closed shells, normals, bounds, budgets, clearances
python Tools/Interactables/render_monitor_keypad.py     # -> Tools/Interactables/previews/{monitor,keypad}_preview.png
```

Both generators take `--out-dir` and `--name`. All dimensions and colours are named constants at the
top of each script. Shared mesh helpers live in `monitor_keypad_common.py`.

## Monitor (`Assets/Models/Monitor/Monitor.obj`, 608 triangles)

Origin: desk surface under the stand. The screen faces **-Z**. Matches the placeholder transforms in
`Assets/Prefabs/Interactables/Monitor.prefab`.

| Part   | Material                   | Placement |
|--------|----------------------------|-----------|
| Base   | `M_Monitor_Base` #2A323C   | rounded foot, 0.24 x 0.015 x 0.18, centre (0, 0.0075, 0.04) |
| Neck   | `M_Monitor_Body` #1B2129   | 0.05 x 0.025 arm from y 0.01 to a hinge block at y ~0.22, leaning toward the display |
| Bezel  | `M_Monitor_Body` #1B2129   | 0.56 x 0.38, centre y 0.36; frame face z = 0.001, back z = 0.034, back bulge to z = 0.041 |
| Screen | `M_Monitor_Screen` #0B0F14 | 0.52 x 0.30, centre (0, 0.385), front surface exactly z = 0.002 |

* The screen sits 1 mm behind the bezel frame face, in a chamfered opening. Nothing is in front of
  the screen rectangle, so text at z = 0.001 is not blocked.
* The chin is flat. The power-button prefab sits at Unity (0.22, 0.2025), which is OBJ x = -0.22.

## Keypad (`Assets/Models/Keypad/Keypad.obj`, 2,464 triangles)

Origin: centre of the backplate. The front faces **-Z**, and the back face (z = +0.01) goes against
the wall. Matches `Keypad_ClassroomDoor` in `Map.unity`.

| Part         | Material                         | Placement |
|--------------|----------------------------------|-----------|
| Housing      | `M_Keypad_Housing` #2A323C metal | 0.26 x 0.38 x 0.02 chamfered box (z -0.01..+0.01), a raised display frame (front z = -0.0155) and 12 raised round key bezels (inner r 26.5 mm, outer r 31 mm, front z = -0.0128) |
| DisplayGlass | `M_Keypad_Glass` #0B0F14         | 0.21 x 0.06 at (0, 0.14), front z = -0.0145 |
| Accent       | `M_Accent_Amber` #FFB347 + Ke    | amber status strip 0.15 x 0.005 at y = 0.097, between the display and the keys |
| Screws       | `M_Keypad_Screw` #8A96A3         | 4 domed heads at (±0.118, ±0.177) |

* Key positions: columns x = -0.07, 0, +0.07; rows y = 0.06, -0.01, -0.08, -0.15 (taken from the
  scene's `Key_*` poke buttons at z = -0.01). The bezels are open in the middle, so there are no caps.
* Nothing goes past z = -0.0155 (the display text is drawn at z = -0.016).

## Unity X mirroring

Unity negates OBJ X on import. Both models are mirror-symmetric in X (the validator checks this),
so the mirror changes nothing. When you look at the front from -Z, OBJ -X is on the viewer's right,
the same as Unity +X. The preview renderer is right-handed, so its front views match what Unity shows.
If you add an asymmetric detail, model it at the negated X.
