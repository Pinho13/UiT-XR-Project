# Third-party asset credits

All assets below are licensed **CC0 1.0 (public domain)**. No attribution is legally required, but we credit them anyway.
Model metallic maps ("_MetallicSmoothnessAO.png") were repacked by us from the source ARM maps (R = metal, G = AO, A = 1 - roughness).

The photo textures (ambientCG, Poly Haven) used before the stylised pass were removed: surfaces now use the flat palette materials in `Assets/Materials/Palette` (see DESIGN.md). The props below keep their meshes but are recoloured to the palette.

## Models (Assets/ThirdParty/Models, prefabs in Assets/ThirdParty/Prefabs)

| Folder | Asset | Source | Author | Licence | Used for |
|---|---|---|---|---|---|
| SchoolChair | School Chair 01 | https://polyhaven.com/a/SchoolChair_01 | Ethan Place | CC0 | Classroom / hallway prop |
| WetFloorSign | Wet Floor Sign 01 | https://polyhaven.com/a/WetFloorSign_01 | Fran Calvente | CC0 | Hallway / cafeteria prop |
| WallClock | Wall Clock | https://polyhaven.com/a/wall_clock | PierreB3D | CC0 | Classroom / cafeteria wall prop |
| FireAlarm | Fire Alarm | https://polyhaven.com/a/fire_alarm | Slinc | CC0 | Wall-mounted call point (hallway, stairwell) |
| PottedPlant | Potted Plant 04 | https://polyhaven.com/a/potted_plant_04 | James Ray Cock | CC0 | Small desk / windowsill plant |
| SecurityCamera | Security Camera 02 | https://polyhaven.com/a/security_camera_02 | Garrison Gager, Yann Kervran | CC0 | Wall-mounted camera (atrium, hallway) |
| TrashBag | Trash Bag | https://polyhaven.com/a/trashbag | Benny Weimer | CC0 | Left-behind trash (cafeteria, hallway) |

## Unity Asset Store packs

Only the pieces the game uses are kept in this repo. The full packs are gitignored: re-import them from the Asset Store to get the rest.

| Pack | Publisher | Licence | Copied to | Used for |
|---|---|---|---|---|
| Free Pack - VR Hands | PolyOne Studio | Standard Unity Asset Store EULA | Assets/PolyOne (kept whole, small) | Player hands on both controllers |
| Furniture Mega Pack - Free | dlgames | Standard Unity Asset Store EULA | Assets/ThirdParty/FurnitureMegaPack (meshes, recoloured to the palette) | Lounge sofa and coffee table (atrium), storage cabinet (classroom), drawer unit (office) |
| Free Quick Effects Vol 1 | Gabriel Aguiar Prod | Standard Unity Asset Store EULA | Assets/ThirdParty/Effects | Rain outside the entrance, sparks from a broken hallway lamp (URP particle materials rebuilt) |
