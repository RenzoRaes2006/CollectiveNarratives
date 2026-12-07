# Home Together

A Christmas story for one player in VR and a room full of people. The player is Kevin, home alone on Christmas Eve. The audience decides what he does by voting on their phones, and everyone watches it live on a big screen.

![The living room on Christmas Eve](docs/images/living-room.jpg)

## How it works

The player wears a Meta Quest headset and walks around freely as Kevin. He doesn't see the votes or any buttons, only what happens in the house because of them.

The audience joins on their phones with a 6-digit code. When Kevin has to make a choice, every phone gets a vote, and Kevin does whatever most people pick.

The big screen is a browser on the projector laptop. It shows what Kevin sees, the code and QR code to join, the votes as they come in and the ending.

A show goes like this:

1. The game starts in the headset and shows a 6-digit code.
2. Someone opens the big screen on the projector laptop and types that code.
3. The big screen shows a QR code. The audience scans it and joins.
4. The host presses **Start**. Kevin plays a short tutorial on the street: look around, walk, open the front door.
5. Kevin walks into the house and the story begins. The audience votes four times:

   | Moment | Options |
   |---|---|
   | The phone is ringing | Answer it / Let it ring |
   | Scratching at the back door: it's Marley's dog | Let the dog in / Leave it outside |
   | The power goes out | Go to the basement / Find a flashlight |
   | The back door opens | Hide in the closet / Escape through the window |

6. The votes lead to one of three endings: *Hero of the neighbourhood*, *Out just in time* or *The present is gone*.

| Phone | Big screen |
|---|---|
| ![Joining on a phone](docs/images/phone-join.png) | ![Pairing the big screen](docs/images/big-screen-pair.png) |

| The neighbourhood | Kevin's front door |
|---|---|
| ![The snowy city at night](docs/images/city.jpg) | ![The front door with a Christmas wreath](docs/images/front-door.jpg) |

## Links

| What | Link |
|---|---|
| Join as audience | https://collective-narratives.app |
| Big screen (projector laptop) | https://collective-narratives.app/screen |
| Vote page (the QR code opens this) | `https://collective-narratives.app/poll/<code>` |
| Fake game, to test the website without a headset | https://collective-narratives.app/host |
| Health check | https://collective-narratives.app/healthz |
| Source code | https://github.com/RenzoRaes2006/CollectiveNarratives |

On the home page there is also a link to the big screen, at the bottom.

## What's in this repository

| Folder | Contents |
|---|---|
| `CN_VR/` | The Unity project (Unity 6000.3.6f1, OpenXR, Meta Quest). |
| `webapp/` | The website and the SignalR hub that connects the game, the phones and the big screen (ASP.NET Core, .NET 10). |
| `deploy/` | Docker Compose and Cloudflare Tunnel setup for the server. |
| `docs/` | Plans and screenshots. |
| `Trailer/` | Blender script that puts the trailer together. |

## Running it

### The website

This needs Docker. The .NET SDK is optional.

```powershell
cd webapp
docker compose up --build
```

Then open:

- http://localhost:5000 for the phone page
- http://localhost:5000/screen for the big screen
- http://localhost:5000/host for the fake game, which plays the role of the headset

To test with real phones on the same Wi-Fi, start it with the laptop's Wi-Fi address so the QR code points to it:

```powershell
$env:PUBLIC_URL = "http://192.168.1.10:5000"; docker compose up --build
```

With the .NET 10 SDK you can also run it without Docker:

```powershell
dotnet run --project webapp/src/CollectiveNarratives.Web
```

Run the tests:

```powershell
dotnet test webapp/CollectiveNarratives.slnx
```

### The game

1. Open `CN_VR` in Unity **6000.3.6f1** (via Unity Hub).
2. Choose the server: menu **Home Together > Use local server** to use the website on your own laptop. Leave it off to use the online server. That one needs the game key in `CN_VR/Assets/ApplicationConnection/Resources/GameKey.txt`, which is not in git: ask a teammate for it.
3. Press **Play**. By default, Play starts in `tutorial_scene`. To start in the scene that is open instead, turn off **Tools > Home Together > Play start bij de tutorial**.

No headset? The game switches to keyboard and mouse:

| Key | Action |
|---|---|
| WASD + mouse | Walk and look |
| E or left click | Pick up |
| F | Open or close a door |
| V | Walk through walls |
| H | Show or hide the help |
| 1 / 2 | Pick option A or B during a vote (no phones needed) |
| J | The audience completed a shared action |
| N | Skip the step Kevin is waiting on |

Without a server, Kevin decides every choice himself.

### Building for the Quest

Switch the platform to Android in **File > Build Profiles** and build. The first build compiles a lot of shaders and can take over an hour. An APK always uses the online server.

## Deployment

Every push to `main` runs the GitHub Actions workflow in `.github/workflows/web.yml`. It runs the tests, builds a Docker image, pushes it to the GitHub Container Registry and deploys it to the server. A Cloudflare Tunnel makes it public at https://collective-narratives.app. `main` is protected, so changes go in through a pull request.

Server setup is described in [`deploy/README.md`](deploy/README.md) and [`deploy/EIGENAAR.md`](deploy/EIGENAAR.md). The contract between the game and the website is in [`webapp/UNITY-KOPPELING.md`](webapp/UNITY-KOPPELING.md). These documents are in Dutch.

## Team

- Renzo Raes
- Gerben Arnalsteen
- Ryan Wyters
- Viktor Van Deun
- Louis Boulez
