# Breakable prop models (crate, plank, glass pane)

`generate_breakables.py` builds the three props the player smashes with the hammer as Wavefront
OBJ + MTL in `Assets/Models/Breakables/`. Standard library only, same conventions as
`Tools/VRHeadset` (Y up, one closed `o` object per part, outward normals, CCW winding,
tris/quads only, flat shaded).

| File | Real size (m) | Parts | Materials | Triangles |
|---|---|---|---|---|
| `Crate.obj` | 0.5 x 0.5 x 0.5 | `Frame` (posts, rails, diagonal braces), `Panels` (slats + dark core) | `M_Prop_Wood` #7A5A40, `M_Prop_WoodDark` #5E4532 | 980 |
| `Plank.obj` | 1.1 x 0.15 x 0.04 | `Board`, `Nails` (4 heads on the -Z front face) | `M_Prop_Wood`, `M_Prop_NailDark` #1B2129 | 284 |
| `GlassPane.obj` | 0.9 x 1.2 x 0.015 | `Glass` (one chamfered slab) | `M_Prop_GlassMoonlight` #6F8FBF, `d 0.35` | 44 |

## Regenerate

```sh
python Tools/Interactables/generate_breakables.py          # writes Assets/Models/Breakables/*.obj/.mtl
python Tools/Interactables/validate_breakables.py          # closed, outward, bounds, budgets, thickness
python Tools/Interactables/render_breakables_preview.py    # writes Tools/Interactables/previews/<Name>.png
```

All dimensions, chamfers, slat counts, the plank outline and nail positions are constants at
the top of `generate_breakables.py`.

## Unit-cube convention

The breakable prefabs are a unit cube scaled on the root (crate `0.5,0.5,0.5`, plank
`1.1,0.15,0.04`, glass `0.9,1.2,0.015`), and the `BoxCollider` and `Breakable` (which spawns
fragments from the mesh bounds) are sized to that cube. So each OBJ fits **exactly** in
-0.5..+0.5 on every axis and touches all six faces.

The generator models everything in real metres, then divides by the prefab root scale
(`ROOT_SCALE`) when writing. Once Unity applies the root scale, chamfers and thicknesses come
out at their real size (e.g. the plank's 5 mm bevel). Normals are written for the
stretched geometry, so they come out right after the non-uniform scale. Keep the prefab
root scale as above and drop the mesh in place of the cube; the collider stays as it is.

## Notes

- The plank's front (nails) is **-Z**. Nail heads stand 3 mm proud and their tops are the -Z
  bound, so the board itself is 37 mm thick.
- Unity mirrors OBJ X on import. Only the plank's rough end cuts swap sides, which doesn't matter.
- The glass MTL has `d 0.35`. In URP, use a transparent Lit material in Moonlight (or the
  existing glass material) on the imported mesh.
- `Breakable` uses the renderer's first material for fragments, so the crate fragments take the
  material in slot 0 (`M_Prop_Wood` on `Frame`) unless `Fragment Material` is set.
- Each OBJ part imports as a child GameObject, but `Breakable` reads the root's `MeshFilter`.
  Two ways to wire it up: (a) keep the root's unit-cube `MeshFilter` with its renderer turned off
  and put the imported model under the root at identity transform (bounds stay exactly the
  unit cube, and the fragment material comes from the root renderer or `Fragment Material`); or
  (b) give the root the main part's mesh (`Frame` / `Board` / `Glass`). Its bounds also fill
  the unit cube, except the plank's `Board`, which is 37 mm instead of 40 mm deep.
