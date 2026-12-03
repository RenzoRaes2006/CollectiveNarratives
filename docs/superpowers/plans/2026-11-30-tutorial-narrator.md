# Tutorial Narrator and Front Door Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the box and the Begin button in the street tutorial with a narrated story. The narrator teaches looking, walking and GRIP, and the player starts the game by opening the front door and walking through it.

**Architecture:** A new `Narrator` component plays a clip from `Resources/TutorialVoice/` on a 2D `AudioSource` and shows the same line on a `TutorialSign`. `StreetTutorial` becomes one coroutine that follows the storyboard table: say a line, wait, then wait for the player's action. `TutorialSceneBuilder` builds a primitive front door with the existing `VRDoor` instead of the box station.

**Tech Stack:** Unity 6, URP, XRI 3.5.1 (Starter Assets rig), Input System, legacy UI `Text`.

**Spec:** `docs/superpowers/specs/2026-11-30-tutorial-narrator-design.md`

## Global Constraints

- In-game text and voice lines are English and copied verbatim from the spec's storyboard table. Code comments are Dutch, like the surrounding files.
- Clip names: `tut_01_intro` … `tut_12_merry`, loaded from `Assets/ApplicationConnection/Resources/TutorialVoice/<name>` (.ogg/.wav/.mp3).
- Line duration: clip length + 0.4 s. Without a clip: `1.5 + 0.06 × characters` seconds.
- Look threshold stays 70°. The door counts as open at `Mathf.Abs(OpenAngle) > 35f`.
- No new packages and no test framework. Checks are manual (editor + headset). Ask the user before every commit and before deleting files (user rule). Commit steps are proposals.
- Do not touch Unity while the user is building an APK. Start Task 1 only after they say the build is done.
- `ApplicationConnection.unity` and the base `Tutorial` keep working unchanged.

## Review Focus

1. **The player opens or walks into the door before step 4.** Expected: the door is locked (`VRDoor.Locked = true`) until `tut_07_door` starts, and the inside zone is only checked in step 6. Covered in Task 2, step 3.
2. **The session is lost mid-line.** Expected: `ResetTutorial()` stops the coroutine and the audio, clears both signs, swings the door shut and locks it, and moves the player to the start. Covered in Task 2, step 3.
3. **A clip is missing or the volume is off.** Expected: the subtitle stays for the fallback time and the tutorial continues. Covered in Task 1, step 2.
4. **The player is already in the door zone when step 3 starts** (walked ahead during the intro). Expected: `tut_06_lights` follows immediately after `tut_05_walk` and nothing hangs. Covered in Task 3, step 3.
5. **N pressed during a line.** Expected: the line stops and the next one starts. N never skips two waits in one press. Covered in Task 3, step 3.

---

### Task 1: Narrator component

**Files:**
- Create: `CN_VR/Assets/ApplicationConnection/Scripts/Narrator.cs`
- Create: `CN_VR/Assets/ApplicationConnection/Resources/TutorialVoice/` (empty folder + `.gitkeep`, clips come later)

**Interfaces:**
- Produces:
  - `public class Narrator : MonoBehaviour` (adds its own `AudioSource` in `Awake`: `spatialBlend = 0`, `playOnAwake = false`)
  - `public IEnumerator Say(string clip, string line, TutorialSign sign)`: shows `line` in the small field of `sign` (title and big field unchanged), plays the clip if found, and yields until the duration has passed or `Skip()` is called.
  - `public void Skip()`: ends the current `Say` early.
  - `public void Stop()`: stops the audio. Used on reset.
  - `public static float Duration(AudioClip clip, string line)`: clip ? `clip.length + 0.4f` : `1.5f + 0.06f * line.Length`.
- Consumes: `TutorialSign.Show(title, big, small)`. Add `public void SetSubtitle(string small)` to `TutorialSign`. It changes only the small text, so the viewer-count title stays.

- [ ] **Step 1:** Add `TutorialSign.SetSubtitle(string small)` in `TutorialSign.cs` (calls `Build()` if needed, then sets `small.text`).
- [ ] **Step 2:** Write `Narrator.cs` with the interface above. Clips come from `Resources.Load<AudioClip>("TutorialVoice/" + clip)`. Missing clips are cached as null and logged once with `Debug.LogWarning("[Narrator] clip ontbreekt: " + clip)`.
- [ ] **Step 3:** Ask the user to focus Unity. Wait for the recompile. Expected: Console has no errors.
- [ ] **Step 4:** Propose a commit: `feat(tutorial): add narrator with subtitles`.

### Task 2: StreetTutorial follows the storyboard

**Files:**
- Modify: `CN_VR/Assets/ApplicationConnection/Scripts/StreetTutorial.cs` (full rewrite of steps, `Go`, `Update`)
- Modify: `CN_VR/Assets/ApplicationConnection/Scripts/Editor/TutorialSceneBuilder.cs` (only the field assignments, so the project keeps compiling; the door itself comes in Task 3)

**Interfaces:**
- Consumes: `Narrator.Say/Skip/Stop` (Task 1), `VRDoor.Locked`, `VRDoor.OpenAngle`, `VRDoor.SwingTo(float, float)`, `GripHint.SetVisible(bool)`, `SessionClient.Viewers`, `StreetTutorial.LookedAround(...)` (unchanged).
- Produces (public fields that the builder sets in Task 3):
  - `public TutorialSign sign1, sign2;`
  - `public Narrator narrator;`
  - `public VRDoor frontDoor;`
  - `public Collider doorZone;`: in front of the door (old `walkZone`).
  - `public Collider insideZone;`: just behind the doorway.
  - `public GripHint[] gripHints;`
  - `public float lookThreshold = 70f;`
  - Removed: `station2`, `box`, `beginButton`, `walkZone`.
  - `public string StepName` keeps working for the debug overlay.

- [ ] **Step 1:** Replace the `Step` enum with `Idle, Intro, Look, Walk, Door, Audience, Inside, Done`.
- [ ] **Step 2:** Put the 12 lines in a `static readonly (string clip, string line)[] Lines`, in the order and with the text of the spec's storyboard table.
- [ ] **Step 3:** Write `Begin()` and `ResetTutorial()`, and a coroutine `IEnumerator Run()` that follows the storyboard rows:
  - Step 1–2 speak on `sign1`. From `Walk` on, speak on `sign2` and hide `sign1`.
  - In `Look`, keep the yaw tracking that is in `Update` now.
  - In `Door`: unlock and show the GRIP hints before `tut_07_door`.
  - When the door opens: hide the GRIP hints.
  - In `Audience` and `Inside`: every frame set `sign2` title to `"{n} viewer(s) have/has joined"`, the same wording as the current Begin step.
  - At the end: `IsDone = true`.
  - Waits use a helper `IEnumerator WaitUntilOrSkip(Func<bool> done)` that also ends on N.
  - `ResetTutorial()`:
    - `StopAllCoroutines()`
    - `narrator.Stop()`
    - clear both signs; `sign1` stays active, because the new code comes on it
    - `frontDoor.SwingTo(0f, 360f)` and `frontDoor.Locked = true`
    - hide the GRIP hints
    - `MovePlayerToStart()` if the tutorial had started
- [ ] **Step 4:** Keep `SkipStep()` public. It calls `narrator.Skip()` and ends the current wait. Keep the N key via `EditorNextPressed()`, read in `Update`.
- [ ] **Step 5:** In `TutorialSceneBuilder.BuildTutorial`, remove the box, the Begin button and `station2`. Keep `sign2` at the end of the street for now. Add a `Narrator` to the `Game` object and assign it.
- [ ] **Step 6:** Delete `ColorOnInteract.cs`? It has no users left. **Ask the user first.** If not, leave it.
- [ ] **Step 7:** Recompile in Unity. Expected: no errors.
- [ ] **Step 8:** Propose a commit: `feat(tutorial): narrated steps instead of box and Begin button`.

### Task 3: Front door in the builder and a scene rebuild

**Files:**
- Modify: `CN_VR/Assets/ApplicationConnection/Scripts/Editor/TutorialSceneBuilder.cs` (`BuildTutorial`, `BuildWalls`)
- Modify (by running the menu): `CN_VR/Assets/Scenes/tutorial_scene.unity`

**Interfaces:**
- Consumes: `VRDoor.SetHandles(IEnumerable<XRSimpleInteractable>)`, the fields from Task 2.
- Produces: the group `Voordeur` under `Tutorial (built)` at local `z = 13`, with these parts:
  - `Kozijn`: two posts and a lintel. Inner opening 1.0 × 2.1 m.
  - `Scharnier`: an empty object on the left post, holding `Deurblad` (a cube of 1.0 × 2.1 × 0.05 m, offset +0.5 m in x so the hinge sits on the edge).
    - `VRDoor` goes on `Scharnier`. `VRDoor` turns its own transform around the hinge, so its pivot must be the hinge.
    - `maxOpenAngle` = 100.
  - `Klink`: a child of `Deurblad`, 0.9 m from the hinge at a height of 1.0 m, with a `BoxCollider` of at least 0.12 m and an `XRSimpleInteractable`, passed to `SetHandles`.
  - `Deurzone`: a trigger of 4 × 3 × 2 m in front of the door → `doorZone`.
  - `Binnenzone`: a trigger of 1.2 × 3 × 1 m, 1 m behind the door → `insideZone`.
  - `Bord 2`: next to the door at local (1.5, 1.6, -0.3) → `sign2`.

- [ ] **Step 1:** Write `static VRDoor BuildFrontDoor(Transform root, StreetTutorial street)` with the parts above. Reuse `Cube(...)` for the primitives.
- [ ] **Step 2:** Change `BuildWalls`:
  - Split the front wall at `z = 13.3` into two parts, with a 1.2 m gap at x = 0 for the door.
  - Add a back wall at `z = 15.5` with side pieces, so the player who goes through the door only reaches `Binnenzone`.
- [ ] **Step 3:** After the APK build, the user runs **Collective Narratives > Build tutorial street here** in `tutorial_scene`, with the Scene view on the old start spot. Then Play with the XR simulator, without clips:
  - Subtitles appear on sign 1 and later on sign 2.
  - Look left/right → `tut_04_street`.
  - N moves exactly one wait further.
  - Walk ahead during the intro → `tut_06_lights` follows right after `tut_05_walk`.
  - The door won't open before `tut_07_door`, then opens with grip.
  - Walk through → `tut_12_merry` → `demo_city_night` loads.
- [ ] **Step 4:** Propose a commit: `feat(tutorial): front door replaces box station`.

### Task 4: Recording script and clips

**Files:**
- Create: `docs/tutorial-narration-script.md` (a table of clip name and line from the spec, plus delivery notes: dry, slow, a pause at "…")
- Add: `CN_VR/Assets/ApplicationConnection/Resources/TutorialVoice/tut_01_intro.ogg` … `tut_12_merry.ogg` (recorded by the team)

- [ ] **Step 1:** Write the script file from the spec table.
- [ ] **Step 2:** The user records the 12 clips and drops them into the folder.
- [ ] **Step 3:** Play in the editor. Expected:
  - Each clip plays once.
  - The next line starts 0.4 s after the clip ends.
  - The Console shows no `[Narrator] clip ontbreekt` warnings.
- [ ] **Step 4:** Propose a commit: `feat(tutorial): add narration clips`.

### Task 5: Headset check (user)

- [ ] **Step 1:** Build the APK (`Collective Narratives > Build APK`) and play with a paired big screen.
- [ ] **Step 2:** The user checks:
  - The voice is audible over the wind.
  - The GRIP hints sit on the grip.
  - The handle is easy to grab.
  - The door can't be pushed through before it is open.
  - The viewer count updates.
  - When the session is lost mid-tutorial, the player goes back to the start with the door shut.
