# Interactable model generators

Stdlib-only Python generators (same pipeline as `Tools/VRHeadset`) that write Wavefront OBJ + MTL
into `Assets/Models/<Name>/`. Metres, Y up, one closed `o` object per named part, outward normals,
CCW winding, triangles and quads only. Unity negates OBJ X on import.

## Flashlight and hammer

Files: `generate_flashlight.py`, `generate_hammer.py`, the shared helpers in `fh_meshkit.py`,
`validate_flashlight_hammer.py` and `render_flashlight_hammer.py`.

```sh
python Tools/Interactables/generate_flashlight.py       # Assets/Models/Flashlight/Flashlight.obj + .mtl
python Tools/Interactables/generate_hammer.py           # Assets/Models/Hammer/*.obj + Hammer.mtl
python Tools/Interactables/validate_flashlight_hammer.py
python Tools/Interactables/render_flashlight_hammer.py  # previews/flashlight.png, previews/hammer*.png
```

All dimensions, segment counts and palette colours are named constants at the top of each generator.
The previews show the models as Unity sees them (X mirrored).

### Flashlight (`Flashlight.obj`, 2,424 triangles)

- Origin at the grip, beam along +Z. Tail cap at z = -0.098, lens face at z = +0.137.
- Parts: `Body` (Ø 0.035, z ±0.09, with a raised switch housing), `Grip` (Ø 0.038 rubber sleeve with
  rings, z -0.07..0.03), `Head` (flares to Ø 0.05, z 0.085..0.135), `Lens` (Ø 0.044, emissive, its
  own part so the game can swap its material), `Switch` (Amber, on top at z 0.04 on the centreline),
  `TailCap` (Ø 0.037).

### Hammer (`Hammer.obj` 2,160 triangles, plus three loose pieces)

- `Hammer.obj`: origin at the middle of the handle, handle along +Y. Parts `Handle` (wood, oval
  0.035 x 0.029), `Grip` (Amber rubber sleeve, Ø 0.042, y -0.18..-0.08) and `Head` (steel, centred at
  y 0.20, 0.14 x 0.05 x 0.05, octagonal striking face with a darker face material, claw, eye).
- The handle runs from y -0.176 up through the head's eye and ends flush with the top of the head
  (y 0.2235) instead of stopping at y 0.18, so no empty hole shows. Overall bounds are unchanged.
- The head is written with the striking face at OBJ -X so that it lands at **+X in Unity** (claw at
  -X). Set `FACE_AT_UNITY_PLUS_X = False` in `generate_hammer.py` to keep it at OBJ +X.
- Loose pieces, each centred on its own origin, same orientation as in the assembled hammer:
  `HammerPiece_Head.obj` (800 tris, eye open along Y), `HammerPiece_Handle.obj` (320 tris,
  y -0.15..+0.15), `HammerPiece_Grip.obj` (1,040 tris, y -0.05..+0.05, open bore on top).
- All four OBJs share `Hammer.mtl`. The `Head` part uses two materials (`M_Hammer_Steel`,
  `M_Hammer_Face`), so it imports as two submeshes.
