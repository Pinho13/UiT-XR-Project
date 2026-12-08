# VR headset model generator

`generate_headset.py` builds a low-poly VR headset (about 5,800 triangles, 17 named parts) as
`Assets/Models/VRHeadset/VRHeadset.obj` + `.mtl`. It uses only the Python standard library.

The model uses metres with Y up. The origin is at the wearer's eyes, in the centre of the face
opening. The visor front faces +Z, and the lenses and cushion face -Z. The wearer's left is +X.

## Regenerate

```sh
python Tools/VRHeadset/generate_headset.py              # writes into Assets/Models/VRHeadset/
python Tools/VRHeadset/generate_headset.py --out-dir X --name Y
python Tools/VRHeadset/validate_headset.py              # checks indices, size, closed meshes, normals
python Tools/VRHeadset/render_preview.py                # writes Tools/VRHeadset/preview.png
```

All the dimensions, segment counts and material colours are named constants at the top of `generate_headset.py`.

## Blender

Go to File > Import > Wavefront (.obj) and use **Forward: -Z** and **Up: Y** (Blender's defaults).
Each part comes in as its own object with its own material.
To do it headless and save a `.blend`:
`blender --background --factory-startup --python Tools/VRHeadset/blender_import.py`.
To send an edited model back to Unity, export it as FBX, or as OBJ with the same axis settings.

## Unity

Unity imports the `.obj` automatically because it lives under `Assets/`. Keep Scale Factor at 1, since the
units are already metres. Each part becomes a child GameObject. Unity mirrors OBJ X on import, so the
left parts land at -X, which is still the wearer's left. If you want URP materials, set the import's
Materials > Location to "Use External Materials" or remap them. The LED's `Ke` colour can be used
as the emission colour.
