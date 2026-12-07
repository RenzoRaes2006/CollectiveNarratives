## Summary

Tutorial in `tutorial_scene` (day, city street). The 60 s lobby is gone: the audience joins while the player learns the controls, and the game starts when the player presses **Begin**.

```text
connect → code on sign 1 → big screen pairs (/screen)
  Look around   (head ≥70° left and right)
  Walk          (left stick, to sign 2)
  Point at box  (box turns blue)
  Press GRIP    (box turns green, yellow GRIP marker on both controllers)
  Begin         → StartGame() → load demo_city_night (session stays connected)
```

```diff
 webapp
-  StartTutorial(seconds) + lobby countdown + SkipLobby / LobbySkipped
+  StartTutorial()  — lobby stays open until StartGame
 screen.html
-  countdown bar + "Skip countdown"
+  "The player is learning the controls…"
 Unity (ApplicationConnection)
-  wait tutorial AND 60 s, then phone test vote
+  wait tutorial, StartGame, load nextScene (empty = phone test vote as before)
+  SessionClient + PlayerViewStreamer on a DontDestroyOnLoad "Session" object
```

New in `Assets/ApplicationConnection/Scripts/`: `StreetTutorial`, `TutorialSign`, `ColorOnInteract`, `GripHint`, editor menus *Build tutorial street here* and *Use local server* (local/live switch per PC, EditorPrefs).

## Evidence

- **Webapp tests** (docker `dotnet/sdk:10.0`): before: compile errors on `StartTutorial()`; after: 61/61 passed.
- **Editor play test via Unity MCP + XR simulator:** Look → Walk → Point → Grip → Begin → `demo_city_night`, same session code, big screen paired, player view streaming.
- **Session lost mid-tutorial** (server restart at step Point): before: new code written to a hidden sign, player stuck at 10.6 m; after: sign 1 visible with new code, player back at start.
- **Headset (Quest):** tested by us; grip marker position and Begin text size tuned from that.

## Merge Danger

**Door:** two-way

**Blast Radius:** deploy

Server and Quest build must ship together: an old client calling `StartTutorial(60)` on the new server (or the reverse) gets an invocation error. Merge also contains main + a fix for conflict markers that were committed on main in `OpenXRPackageSettings.asset` and `SampleScene.scenetemplate`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
