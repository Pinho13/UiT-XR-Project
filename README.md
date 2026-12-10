# UiT Escape Room

A short VR horror escape room set in the UiT campus in Narvik, Norway.

Made during the **Winter 2026 XR Class**, an Erasmus+ VR development programme (Unity, C#) in Norway, worth 5 ECTS.

## The story

You fell asleep studying at UiT Narvik. When you wake up it's midnight in the polar night. The lights are out and every door is locked.

People say this is when Hans walks the halls. He's a German soldier from the old bunkers, missing a foot. The janitor bricked up the main door to keep him in, and took the hammer apart so he couldn't use it.

Find a way out before morning.

## Gameplay

**Start room.** Read the welcome note and the "Before you start" board, then turn on the flashlight.

![Start room: welcome note and flashlight](images/gameplay/01-tutorial.gif)

**Classroom.** Wake up in the dark, then turn on the computers to find the digits of the door code.

![Classroom: turning on the computers](images/gameplay/02-classroom-computers.gif)

**Door code.** Enter the code on the keypad to unlock the classroom door.

![Entering the door code on the keypad](images/gameplay/03-door-code.gif)

**Hallway.** Search the dark corridor, pick up a Narvik fact card and survive a scare.

![Hallway: fact card and a scare](images/gameplay/04-hallway.gif)

**Down to the entrance.** Take the stairs down and find the janitor's note about the hammer.

![Stairs and the janitor's note](images/gameplay/05-stairs-and-note.gif)

**The hammer.** Collect the three parts and put them together on the table.

![Collecting and assembling the hammer](images/gameplay/06-hammer.gif)

**Escape.** Smash the planks and the brick wall, then step outside under the northern lights.

![Breaking through the wall and escaping](images/gameplay/07-escape.gif)

## How to play

1. **Start room.** Try the controls on the "Before you start" board and pick your settings on the wall panel. Then pick up the headset on the desk to begin.
2. **Classroom.** Turn on the computers and look around for the digits of the door code, then enter it on the keypad.
3. **Hallway and cafeteria.** Search the dark with your flashlight. Find the three parts of the hammer: the head, the handle and the grip.
4. **Entrance hall.** Put the hammer together, then smash the planks and the brick wall blocking the exit.
5. **Get out.** Step outside under the northern lights. You'll wake up back at the desk with your results.

Notes lying around tell the story, and five fact cards teach you a bit about Narvik: rock carvings, the railway, Rombaksbotn, World War II and the shipwrecks.

## Controls

| Action | Control |
|---|---|
| Walk | Left stick |
| Turn / teleport | Right stick (push forward to teleport) |
| Grab | Grip button |
| Flashlight | Left trigger |
| Press buttons | Poke them with your finger |

The settings panel can switch between smooth and step turning, turn the finding hints and camera shake on or off, and choose seated or standing play.

## Features

- Two scenes: the start room and the campus map, with a fade between them
- Grab and poke interactions: papers, hammer parts, keypad, buttons and the light switch
- Breakable planks and a brick wall, with particles, sound and haptics
- Finding hints: an outline when your flashlight finds an item, plus a chime that gets faster as you get closer
- Readable notes with the story and Narvik facts
- Score, escape time and a top-5 leaderboard
- Spatial audio: footsteps, breathing, creaks, Hans's steps and locked doors that rattle

## Running the project

- **Unity 6000.3.30f1** with URP, XR Interaction Toolkit 3.5.1 and OpenXR
- Open `Assets/Scenes/StartRoom.unity` and press Play, with a headset connected (e.g. Meta Quest through Link) or with the XR Device Simulator.
- Scene builders live under the **UiT** menu in the editor (start room, ending, story papers, sounds and others).

More on the look and the design choices is in [DESIGN.md](DESIGN.md).

## Credits

Third-party models and effects are listed in [Assets/ThirdParty/CREDITS.md](Assets/ThirdParty/CREDITS.md). Font licences are in [Assets/Fonts/FONTS.md](Assets/Fonts/FONTS.md). Many of the sound effects were generated for this project.
