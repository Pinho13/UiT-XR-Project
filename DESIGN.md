# Visual Design — UiT Escape Room

This is the art direction for the game. Anything new that goes into a scene (models, materials, lights, text, effects) should follow it, and anything already in the game that breaks it should be brought in line using the checklist at the end.

## 1. The style in one line

**Stylised low-poly, flat colour, lit for horror.**

Simple shapes and plain matte colours. The mood comes from darkness, fog and a few pools of warm light, not from detailed textures. Think *Firewatch* or *Superliminal*, but at night with the lights off.

### Why this style

| Reason | Explanation |
|---|---|
| It fits what we have | The map is built from simple shapes. In this style they look deliberate instead of unfinished. The PolyOne hands already match it. |
| Horror comes from light | Darkness, fog and contrast scare people; texture detail doesn't. |
| VR performance | Plain materials and baked light are cheap, which keeps the frame rate high and motion sickness low. |
| It's achievable | Photorealism needs every object to be high quality, and one cheap asset ruins the illusion. A consistent simple style is easier to hit with a small team. |

### Pillars

1. **Readable in the dark.** The player should always be able to tell walls, floor, doors and interactables apart, even with only the flashlight on.
2. **Warm means "touch this".** Interactive things are warm (amber); the building is cold (blue-grey). The player learns this without being told.
3. **Less, but deliberate.** Every prop, light and effect is placed for a reason. Empty dark space is part of the design.
4. **One world.** Everything looks like it was made by the same hand: same shapes, same palette, same materials.

## 2. Colour palette

Use these colours for everything. A new colour needs a reason.

### Building (cold)

| Name | Hex | Use |
|---|---|---|
| Wall Light | `#B8C2CC` | Main wall colour (classroom, hallway) |
| Wall Mid | `#8A96A3` | Lower walls, columns, doors |
| Floor | `#3A4450` | Linoleum and stone floors |
| Ceiling | `#9AA4AE` | Ceiling tiles, slightly darker than walls so they don't glow |
| Dark | `#1B2129` | Furniture metal, frames, skirting, monitor bodies |
| Void | `#090B0F` | Fog and camera background (matches the current fog colour) |

### Materials with warmth

| Name | Hex | Use |
|---|---|---|
| Wood | `#7A5A40` | Desks, tables, benches, doors in the entrance |
| Fabric | `#4B5563` | Chairs, sofas, curtains (muted, never saturated) |
| Plant | `#2F4A3A` | Plants and the Christmas tree (muted, never bright green) |
| Skin | PolyOne hand texture on `UiT/Stylized Skin` (`M_Player_Skin`) | Player hands only |
| Sleeve | `#4A5463`, same shader (`M_Player_Sleeve`) | Player arms only |

### Accents (light and meaning)

| Name | Hex | Meaning |
|---|---|---|
| Amber | `#FFB347` | Interactable or important. Hover highlights, keypad backlight, clue glow. |
| Warm Light | `#FFC98A` | Light from lamps, the flashlight, the start room. About 3200 K. |
| Moonlight | `#6F8FBF` | Cold light through windows. About 7500 K. |
| Screen | `#8FD8FF` | Monitor glow and terminal text. |
| Danger | `#D33A2C` | Jumpscare, error states, alarm. Use rarely, so it stays alarming. |
| Exit | `#3DDC84` | Exit signs only. |

### Colour rules

- No pure white (`#FFFFFF`) or pure black (`#000000`) on surfaces: pure white blooms in VR and pure black kills depth. Use Wall Light and Dark instead.
- Saturated colour is reserved for accents. Building surfaces stay desaturated.
- About 70 % of any view should be in the dark half of the palette.

## 3. Materials

- **Shader:** `Universal Render Pipeline/Lit` for everything solid, `Universal Render Pipeline/Particles/Unlit` for effects.
- **Surface:** matte. Smoothness 0.1–0.3. Metallic 0, except real metal (0.6–0.8, smoothness 0.4).
- **Textures:**
  - Flat base colour is the default.
  - At most a very faint grain or noise texture for large surfaces (normal strength ≤ 0.3, no visible pattern).
  - **No photo or scanned textures** (no ambientCG or Poly Haven photo materials, no photogrammetry).
- **Emission:** only for real light sources (lamps, screens, signs) and amber interactable hints. Emissive materials do not contribute to baked GI unless they are meant to light a room.
- **Naming:** `M_<Area>_<Name>`, e.g. `M_Wall_Light`, `M_Accent_Amber`. Shared palette materials live in `Assets/Materials/Palette/`.
- **Reuse:** a scene should use a small set of shared palette materials, not one material per object.
- **Palette tool:** `Tools/Visuals/Create Palette Materials` builds the shared materials in `Assets/Materials/Palette/` from the table in `Assets/Editor/PaletteTool.cs`. `Tools/Visuals/Apply Palette To Build Scenes And Prefabs` swaps old materials for palette ones by name. When a new asset brings its own material, add a line to the remap table and run it again.

## 4. Shapes and models

- **Low-poly with bevels.** Simple forms with a small chamfer on visible edges, so they catch light. No perfectly sharp cubes for objects the player gets close to.
- **Chunky proportions.** Slightly thicker than real life: door frames, desk tops, handles. This reads better in VR.
- **Trims make rooms.** Skirting boards, door frames, window frames and ceiling edges in Dark turn boxes into rooms. Add them before adding props.
- **Budget (guide):** small props < 1,000 triangles, furniture < 3,000, hero objects (headset, flashlight, hammer) < 6,000.
- **Store assets** must be recoloured to the palette and simplified if needed. If an asset can't be made to match, don't use it.
- **Self-made models** follow the same rules. The Python headset in `Tools/VRHeadset` is the reference for a hero object.

## 5. Lighting

Lighting carries the mood. Get it right before adding detail.

- **Baked first.** All scenery lights are baked. Realtime is allowed only for the flashlight and short effect flashes (sparks). At most two realtime lights visible at once.
- **Pools of warm in a cold dark.** Each room has a cold base (moonlight, ambient) and one to three warm pools that guide the player.
- **Fog:** exponential, colour Void, density 0.02–0.04. It hides the end of corridors and gives depth.
- **Ambient:** trilight, low. Sky `#1E2633`, equator `#141A22`, ground `#0B0F14`. Raise it only in the start room.
- **Windows:** dark glass with faint Moonlight, never bright panels. At night, a window is a source of cold light, not a lamp.
- **Flashlight:** Warm Light colour, spot angle about 50°, range about 20 m, soft shadows. It's the player's main tool; the level should be playable with it alone.
- **Post-processing (already set up in `Night_Volume`):**
  - Neutral tonemapping, subtle bloom (threshold 1), light film grain.
  - No vignette, depth of field, motion blur, chromatic aberration or lens distortion (they cause discomfort in VR).

## 6. Room moods

| Room | Mood | Base light | Warm pools | Signature detail |
|---|---|---|---|---|
| Start room | Safe, calm, the "before" | Warm, brighter than anywhere else | Desk lamp on the headset | The headset under the lamp |
| Classroom | Cold, quiet, abandoned | Moonlight through windows | Monitors (Screen), keypad (Amber) | Rows of dark screens that come alive one by one |
| Hallway | Uneasy, something is wrong | Almost dark | Working wall lamps | Broken lamps, one sparking; red glow at the office |
| Entrance | Big, exposed, the way out | Dark atrium, cold glass roof | Assembly table, exit area | Green exit sign, rain outside the door |

The start room is deliberately the only warm room, so leaving it feels like losing safety.

### Start room
- **A UiT study room at 23:57.** Classroom look (palette walls, ceiling grid, skirting, door frame), a window onto the polar night with a radiator under it, a desk lamp over the headset, books and a coffee mug. The clock ticks toward midnight but stops just short of it.
- **Before you start:** a checklist board on the front wall teaches each control once: press the light switch, turn on the flashlight, read the practice note, walk or turn. Steps tick off with a soft chime. When all are done (or after two minutes) the headset gets the Amber outline.
- **Settings panel** on the left wall, one poke button per option: turning (smooth or in steps), finding hints, camera shake, and seated or standing (seated raises the view 0.45 m). Choices are saved (`GameSettings`) and applied in every scene by `SettingsApplier` on the rig.
- **Lights out:** as the headset goes on, the lights flicker and die, the hum and wind stop, the clock jumps to twelve and the power-down sound plays before the fade.
- Quiet sound: a vent hum and wind at the window (`Assets/Audio/StartRoom`).
- Built by `UiT/Build Start Room` (`Assets/Editor/StartRoomTool.cs`). The push button is a copy of the keypad key (`Assets/Prefabs/Interactables/PushButton.prefab`).

### Ending
- **Outside:** past the revolving door is a snowy UiT campus under the polar night: snow falling, a warm lamp post, a "UiT - Campus Narvik" sign and the northern lights (`UiT/Aurora`) over the mountains. The escape counts a few steps past the canopy, so the player really walks out.
- **Last scare:** the lights in the sky brighten and music swells, then a door slams behind the player and Hans stands at the door for a moment, pale and flickering, on one leg and a crutch. His boot lies on the step.
- **Wake up:** the view fades to white and the player wakes at the desk in the start room at 07:00. There's a note from Ida ("Found you asleep at the desk AGAIN..."), a results sheet to pick up (time, score, story notes and Narvik facts found, whether hints were on, and a title such as "Night owl"), and the board says good morning.
- **Leaderboard:** the five fastest escapes on this machine, on the back wall of the start room, with the latest one marked.
- **Next player:** put the headset on again to replay, or press **New player** to reset the room to the night for the next person. **Quit** closes the game.
- Built by `UiT/Build Ending` (`Assets/Editor/EndingTool.cs`), which edits and saves both Map and StartRoom. Run it after `Build Start Room`.

## 7. Interactables

- **Warm material or accent.** Every interactable has a warm element: an Amber trim, a warm wood or a small emissive detail. Scenery never does.
- **Hover feedback:** a soft Amber highlight (XRI affordance colour) plus a short haptic pulse. Same look on every interactable.
- **Poke buttons:** Amber cap with a Dark label on a Dark base, hover light amber and pressed warm white (theme `Assets/Settings/Affordance/InteractionColor_Amber.asset`).
- **Grabbables:** sized and shaped to look holdable. A grab point should be obvious (handle, grip, edge).
- **Grips:** every grabbable the player holds has a `GripPose` and a "Grip Point" child at the centre of its handle (Z along the handle toward the thumb, Y the way the knuckles face). The grip point is also the grab attach transform. The hand moves onto it and closes to the pose's finger curls, so the same grip works for both hands. Tune the curls until the fingertips just touch the handle.

- **Find hints:** things the player has to find (the three hammer parts) have a `Findable`. When the flashlight beam lands on one, a thin Amber outline (`UiT/Find Outline`) fades in around it, and while the player is on the same floor within 7 m a soft chime plays from it, more often the closer they get. The hints stop while it's held and for good once it's used. `UiT/Set Up Find Hints` (`Assets/Editor/FindHintsTool.cs`) adds them; the outline meshes are made there with smoothed normals.
- **Readable papers** (`ReadablePaper`): picked up by the bottom edge, the sheet turns its written side to the eyes and brightens, so it can be read in the dark. Body text is a plain sans in the biggest size that fits; handwritten notes keep the marker font for their titles only. Papers get the outline too, until first picked up.

### Story
- **Why you're stuck:** you fell asleep studying in the classroom. It's the polar night, the lights have gone out and every door has locked. People say this is when Hans, the one-footed German soldier from Narvik's bunkers, walks the halls looking for his lost foot. The janitor bricked up the main door to keep him in until the sun comes back, and took the hammer apart so he couldn't use it.
- **Told in notes,** in the order the player finds them: a friend's note by where you wake up (with the door code hint), a student's ghost story project, a campus newsletter and a diary page in the cafeteria, and the janitor's warning in the entrance hall (with the hammer hint).
- **Narvik facts along the way:** five small fact cards ("Narvik fact 1/5"), one per stop: rock carvings in the classroom, the railway in the corridor, Rombaksbotn in the cafeteria, World War II on the stairwell landing, and the shipwrecks in the entrance hall.
- **Real history stays real:** the rock carvings, the 1902 railway, Rombaksbotn, the 1940 battles and the wrecks in the fjord are told as facts; Hans, Svarta Bjørn's death and the wedding creature as legends. Short sentences, one idea each.
- Built by `UiT/Build Story Papers` (`Assets/Editor/StoryPapersTool.cs`); the text lives there.

### Player hands and arms
- The hands use `UiT/Stylized Skin` (`Assets/Shaders/StylizedSkin.shader`): wrapped diffuse with a warm tint, a soft rim and a faint highlight, so they read as rounded in the dark without looking glossy.
- `PlayerArms` draws dark sleeved arms from estimated shoulders (below and behind the head, turning lazily with it) to the wrists. A short cuff stays in line with the hand so the wrist always disappears into the sleeve, and the arm stretches rather than coming apart if the hand reaches too far.
- The flashlight sits about 20 degrees up from the controller's aim, so the wrist doesn't have to bend as far to wrap it.
- **Clues** (monitor digits, the whiteboard hint) use Screen or Amber so they stand out from the cold room.

## 8. UI and text

- **Diegetic first.** Information lives in the world: whiteboards, monitors, signs, the keypad screen. Floating UI is the exception.
- **Fonts:** Don't use LiberationSans or Arial. Font licences are listed in `Assets/Fonts/FONTS.md`.
  - Inter for signs, labels and UI (`Inter-Regular SDF NoBackfaceCulling` for world-space text).
  - IBM Plex Mono on computer screens and the keypad keys, VT323 for the error screen and the keypad's LCD.
  - Permanent Marker for anything handwritten (whiteboard, sticky notes).
- **Lit text:** writing that belongs to a surface (whiteboard, posters, notes) uses `UiT/Lit Text`, so it darkens with the room and shows up in the flashlight like real ink. Only screens and signs glow.
- **Text colours:**
  - Off-white `#E8E6E1` on dark backgrounds.
  - Dark `#1B2129` on light backgrounds (whiteboard).
  - Screen `#8FD8FF` on monitors.
  - Danger red only for errors.
- **Readable in VR:** at least 2.5 cm cap height per metre of viewing distance. Short lines (under about 40 characters). High contrast.
- **Styles by surface:**
  - Whiteboard: blue marker, left-aligned, a slight rotation; the key line in red and underlined. The board shows faint ghosting from old writing.
  - Monitors: a believable desktop (dark-mode apps over an aurora wallpaper, taskbar, clock at 03:14), with the clue as the content of a notes app. One computer shows a blue error screen and one an empty inbox.
  - Signs: Inter caps, Dark on Wall Light, or engraved.
- **HUD messages** (score, hints) are small, off-white, fade in and out, and sit low in the view, never centred over the scene.
- **No template tooltips** in the game (the XRI "Grab / Turn / Move" callouts are for development only).

## 9. Effects and audio

- **Effects are rare and meaningful.** Rain at the exit, one sparking lamp, dust in the flashlight beam. No ambient particles everywhere.
- Effect materials use the palette (sparks in Warm Light, rain in Moonlight). Additive effects stay small so they don't bloom out.
- **Audio supports the light.** Every light event with a source (spark, flicker, monitor power-on) has a sound at that spot. Ambient sound is low, and silence is allowed.

### Hits and breaking
- **Every hammer hit answers.** The hammer sweeps its head each physics step, so fast swings never pass through. A landed hit gives a haptic pulse scaled to the swing, a small position-only camera shake (`CameraShake` on the rig's Camera Offset, never rotation), dust, and chips or splinters in the colour of what was hit.
- **Targets break where they are hit.** Anything the hammer can damage implements `IHammerTarget` and plays its own effects through `ImpactEffects` (`Hard`, `Wood`, `Brick`).
- **Pieces are never the same twice.** Debris uses `ChunkMeshes`: 14 rubble shapes, 6 chipped bricks and 10 splinters, each tinted and sized per piece. Debris doesn't collide with the player, and the oldest pieces shrink away past 170.
- **Impact sounds** live in `Assets/Audio/Impacts`: wood knocks and a snap, brick hits and a break, small debris clacks, a plain surface knock and the wall collapse rumble.

### Sound around the player
- **Locked doors:** every door with nothing behind it rattles its latch when grabbed and says "Door locked" (the elevator: "The elevator has no power").
- **Footsteps** on every 0.7 m walked, and **breathing** that is barely there when calm, and gets faster and louder after hammer swings and scares, then settles.
- **Hammer:** a rush of air on a fast swing.
- **The building:** a low drone under everything, and every 15-30 s a sound somewhere 6-13 m away: a creak, knocking pipes, a far door. Sometimes Hans's uneven steps (step, crutch, drag) pass behind the player. All quiet once outside.
- Set up by `UiT/Set Up Sounds` (`Assets/Editor/SoundTool.cs`); the sounds are generated in `Assets/Audio/Doors`, `Player` and `Ambience`.

## 10. Do and don't

| Do | Don't |
|---|---|
| Plain matte palette colours | Photo or scanned textures |
| A few warm pools in darkness | Evenly lit rooms |
| Trims and frames on every room | Bare boxes with props on top |
| Recolour store assets to the palette | Drop in assets as they come |
| Diegetic text in Inter | Floating red debug-style text |
| Amber for things you can use | Amber on random decoration |
| Dark windows with cold light | Bright emissive window panels |
| Empty dark space on purpose | Filling every corner with props |

## 11. Bringing the current game in line

What exists today and what to change, roughly in order of impact.

### High impact
- [x] **Windows:** make `M_Emissive_WindowLit` dark glass with faint Moonlight instead of bright amber panels (entrance and hallway).
- [x] **Wall and floor materials:** replace the photo textures on `Assets/Materials/Map/M_Wall_*`, `M_Floor_*`, `M_Ceiling_Tile`, `M_Concrete`, `M_Stone_Cobble` and `M_Wood_Beech` with flat palette colours (optionally a faint grain).
- [x] **Whiteboard hint:** replace the floating red text with dark marker-style text on the board.
- [x] **XRI callouts:** disable the Affordance Callouts (Grab, Turn, Move, and so on) on the rig in gameplay scenes.
- [x] **Re-bake** all scenes after material changes.

### Medium impact
- [x] **Furniture:** recolour `Lounge_Sofa`, `Coffee_Table`, `Storage_Cabinet` and `Drawer_Unit` to Fabric, Wood and Dark (the cabinet is currently too white).
- [x] **Floor colours:** map the mixed floors (`M_Floor_Green`, `M_Floor_Blue`, `M_Floor_Beige`, and the rest) onto one Floor tone per area.
- [x] **Trims:** add skirting boards and door and window frames in the classroom and hallway.
- [x] **Interactables:** give the keypad, monitors' power buttons and hammer pieces an Amber accent; set the XRI hover affordance to Amber.
- [x] **Fonts:** switch any LiberationSans text (HUD, end screen, keypad display) to Inter.

### Low impact / polish
- [x] The leaf strip outside the entrance uses a photo texture: replace it with a flat dark ground colour, or keep it only if it reads as flat at night.
- [x] Dust particles in the flashlight beam.
- [x] A flicker on one hallway lamp (`WallLamp_3`, realtime, with a buzz).
- [x] The CC0 props (school chair, wet floor sign, clock, and so on) look realistic: recolour or simplify them to match.

### Visual polish pass
- [x] Computer screens: `UiT/Monitor Screen` (glass when off; pixel grid, backlight falloff, refresh band and a switch-on animation when on).
- [x] Whiteboard in marker, with lit ink and ghosting.
- [x] Flashlight cookie, so the beam has a hotspot, reflector rings and a soft uneven edge.
- [x] Wall lamp glow toned down; keypad keys in steel with an LCD display; ceiling grid in soft grey.
- [x] Exit signs with the running-figure icon on both faces.
- [x] Windows look out onto a rainy night (`UiT/Night Window`): overcast sky, mountain ridges, town lights, rain on the glass.
- [x] A faint moonlight shaft through the classroom window (`UiT/Light Shaft`).
- [x] Posters in the corridor, a notice board in the classroom and a few dropped papers.
- [x] Fade in from black at the start and a short blink on each teleport.
- [x] The exit is boarded up: a hastily laid brick wall closes in the revolving door, with planks nailed across it on two posts. A faint green glow through a couple of missing bricks shows the way out. Built by `UiT/Build Exit Barricade` (`Assets/Editor/BarricadeTool.cs`); run it again after changing the tool.
  - **Planks** (`BreakablePlank`) splinter and wobble on each hit and snap at the hit point after two, the halves swinging from their nails.
  - **The wall** (`BrickWall`) cracks bricks and knocks out a hole where it's hit; bricks with nothing under them drop out whole. Once a quarter of the doorway is gone the middle caves in (about 12–15 hits). The exit opens when every plank is snapped and the wall is through.
- [ ] Props that are still basic blocks (desks, chairs, cafeteria tables, revolving door) could get bevelled low-poly models.

### Interactable models
- [x] Flashlight, hammer (and its three pieces), monitor, keypad, crate, plank and glass pane are generated by the stdlib Python scripts in `Tools/Interactables/` (same pipeline as `Tools/VRHeadset`). Each part is its own OBJ group, so Unity imports it as its own object.
- [x] `Tools/Visuals/Remap Model Materials To Palette` (`Assets/Editor/ModelPaletteTool.cs`) points their MTL materials at the palette. Add a line there when a generator adds a material.
- [ ] The VR headset still uses its own materials; recolour it when the start room gets its pass.

## 12. Technical notes

- **Target:** PC VR at a steady 90 fps.
- **Lighting setup:**
  - Baked GI with probes.
  - `Tools/Visuals/Prepare Scene For Bake (UVs + Static)` before every bake.
  - Lighting settings in `Assets/Settings/Lighting/`.
  - Small details (posters, papers, the ceiling grid) don't contribute to GI and are lit by the probes, so they never bake into black lightmap texels.
- **Generated content:** the `UiT` menu rebuilds what the editor tools own: `Build Computer Screens`, `Build Whiteboard`, `Build Flashlight Cookie`, `Build Exit Signs`, `Build Light Shafts` and `Build Story Details`. Change the tool and run it again rather than editing the result by hand.
- **Textures:** 1K maximum for props, 2K maximum for large shared surfaces.
- **Store packs:** the raw packs are gitignored because of GitHub's file size limit. Copy only what's used into `Assets/ThirdParty/` and credit it in `Assets/ThirdParty/CREDITS.md`.
