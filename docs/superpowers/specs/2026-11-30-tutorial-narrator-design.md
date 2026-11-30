# Tutorial with narrator and front door — design

Date: 2026-11-30. Replaces the box and Begin button of `2026-11-16-vr-tutorial-design.md`.

## Intent

The street tutorial in `tutorial_scene` must be clearer and must tell the player the setting. A single narrator, in the style of a dry, slightly mocking storyteller who talks straight to the player, mixes the story with the instructions. The player learns the controls while hearing the story. The box is replaced by opening a front door. Walking through that door starts the game.

The narrator only speaks in the tutorial. Inside the house (`demo_city_night`) the game keeps its own rule: Kevin never sees text and nobody narrates.

## Goals

- The player knows: it is Christmas Eve, they are Kevin, nobody is home, and an audience decides what happens.
- The player learns: look around, walk with the left stick, grab with GRIP.
- Every instruction addresses the player directly ("Squeeze GRIP … and pull the door open").
- No Begin button: walking through the open front door starts the game.

## Non-goals

- No narration in the game scene.
- No nagging reminders when the player is slow (explicitly dropped).
- No speech synthesis at runtime. Lines are audio clips (recorded or generated with TTS by the team) named after the storyboard.
- The narrator does not spoil the fridge note ("lock all doors"). He only hints that something is off.

## Constraints

- All in-game text and voice lines are English. Code comments follow the existing files (Dutch).
- Unity 6, URP, XRI 3.5.1 Starter Assets rig, legacy UI `Text`. No new packages.
- The Unity project has no test framework. Checks are manual: the editor (N skips a step) and the headset.
- `ApplicationConnection.unity` must keep working (base `Tutorial` stays as is).
- A missing audio clip must never block the tutorial: the subtitle stays up for an estimated time.

## Approaches

1. **Narrator component + steps in `StreetTutorial` (chosen).** A small `Narrator` plays a clip from `Resources/TutorialVoice/` and puts the same line as a subtitle on a sign. `StreetTutorial` runs the storyboard as one coroutine: say a line, wait for it, wait for the action. Smallest change, and it reuses `TutorialSign`, `GripHint` and `VRDoor`.
2. **Unity Timeline.** Good for fixed cutscenes, but the tutorial waits on player actions. Timeline needs signal hacks for that.
3. **ScriptableObject list of lines.** Editable in the Inspector, but there are only 12 fixed lines. It adds an asset type nobody asked for.

## Storyboard (approved 2026-11-30)

| # | Trigger | Clip | Line |
|---|---------|------|------|
| 0 | Pairing the big screen (unchanged) | — | (silent, code on sign 1) |
| 1 | Tutorial starts | `tut_01_intro` | This is Kevin. Kevin is standing in the snow on Christmas Eve, which is already a questionable decision. |
| 1 | after 01 | `tut_02_you` | Oh, and Kevin is you. Congratulations. |
| 2 | after 02 | `tut_03_look` | Have a look around, Kevin. Turn your head to the left… and to the right. |
| 2 | looked left and right (70°) | `tut_04_street` | Lovely street. Lights on every house. Every house except one. That dark one is yours. |
| 3 | after 04 | `tut_05_walk` | Kevin decides to go home. Kevin does this by pushing the left stick forward. Go on. Push it. |
| 3 | head in the zone before the front door | `tut_06_lights` | Strange. The lights are off. Mum always leaves the lights on. |
| 4 | after 06; GRIP hints on, door unlocked | `tut_07_door` | Reach for the door handle. Squeeze GRIP, the button under your middle finger, and pull the door open. |
| 4 | door open more than 35° | `tut_08_creak` | The door creaks open. Nobody shouts hello. |
| 5 | after 08 | `tut_09_audience` | One more thing, Kevin. You are not alone tonight. A room full of people is watching you, and they will decide what happens next. |
| 5 | after 09 | `tut_10_wisely` | They don't always choose wisely. |
| 5 | after 10 | `tut_11_inside` | Step inside when you're ready. |
| 6 | head in the zone behind the door | `tut_12_merry` | Merry Christmas, Kevin. |
| 6 | after 12 | — | `IsDone = true`, the game scene loads |

## Decisions

- **Subtitles:** each line is also shown on the nearest sign, in the small text field. Sign 1 (start) is used up to and including `tut_05_walk` (the player is still there); sign 2 (next to the door) from `tut_06_lights` on.
- **Viewer count:** in steps 5–6 the title of sign 2 shows "N viewers have joined". The player decides when to walk in. There is no minimum.
- **Door:** the hand-placed door already in `tutorial_scene` (`Bord 2 (deur)/Tutorial-deur`, a `VRDoor` with a wall and doorway, handle with `ColorOnInteract`). The builder does not build a door. The door is locked until step 4, so it cannot be opened early. Walking through is detected when the head is 0.4 m past the door centre, measured away from the street start.
- **Timing:** a line lasts its clip length + 0.4 s. Without a clip it lasts `1.5 + 0.06 s × characters`.
- **Narrator audio:** 2D (`spatialBlend = 0`), so the voice is "in your head" and not tied to a spot.
- **Session lost mid-tutorial:** same as now. Stop narration, close and lock the door, and move the player back to the start.
- **Lighting (changed 2026-11-30, user):** night, same settings as `demo_city_night` (NightSky skybox, flat ambient, moonlight 0.5, all street and house lights on). Kevin's house (`House2`) stays dark: its lights are off and its windows use `M_Glass_Dark`.
- **Kevin's house:** `House2`'s real front door (`Exterior_Door`, closed, `VRDoor` + handle) is the tutorial door. Walking in fades to black (1.5 s) and then the game scene loads. A glowing arrow (`HomeArrow`) bobs above the house from `tut_04_street` until the door opens.
- **Subtitles (changed):** no signs. Film-style captions: white italic text without a board, low in view, lazily following the gaze, fading in and out. They come closer when a wall is in front. Sign 1 only shows the pairing code.
- **No walking while the narrator speaks:** the move providers are off during every line (looking and turning still work), so nobody walks inside before the story is told.
- **No audience mention (changed 2026-11-30, user):** `tut_09_audience`, `tut_10_wisely` and the viewer count are removed; talking about voters breaks immersion. After `tut_08_creak` comes `tut_11_inside`.
- **Extra line:** `tut_13_luck` ("Good luck, Kevin. I hear there have been burglars in the neighbourhood.") plays inside, before `tut_12_merry`.
- **Editor key N:** skips the current wait (line or action), as before.

## Left to the builder

- Exact sizes and colours of the door primitives.
- The wall layout around the door, as long as the player can only leave the street through the door.

## Open (user)

- **Who makes the 12 clips:** the team generates them with TTS.
