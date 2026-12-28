# SILENT OPS : GHOST

A first-person stealth game for PC, made in Unity. Mission 1: **Cold Wire**.

You are Aanya. Slip into a missile base in the mountains, hack the cameras, turn the sentry guns against their owners, steal the launch codes, and leave before anybody knows your name.

- [What you need](#what-you-need)
- [Step 1: Install Unity](#step-1-install-unity)
- [Step 2: Download the project](#step-2-download-the-project)
- [Step 3: Open and play](#step-3-open-and-play)
- [Make your own exe](#make-your-own-exe)
- [Controls](#controls)
- [If something goes wrong](#if-something-goes-wrong)

## What you need

- A Windows 10 or 11 PC (64-bit) with a graphics card. The game is developed on a Ryzen 5 5600H with an RTX 3050 laptop GPU.
- About 25 GB of free disk space: Unity itself, the project, and the files Unity makes from it.
- A free Unity account.

## Step 1: Install Unity

The project uses Unity **6000.7.1f1**. Please install exactly this version. Another version may ask to convert the project and can break things.

1. Download and install **Unity Hub** from <https://unity.com/download>.
2. Open Unity Hub and sign in, or create a free account.
3. If Unity Hub asks for a licence, choose the free **Unity Personal** licence. You can also find it under **Preferences > Licenses > Add**.
4. In the left menu open **Installs**, then click **Install Editor**.
5. Look for **6000.7.1f1**. If it is not in the list, open the **Archive** tab and search for it there. It is also on the [download archive page](https://unity.com/releases/editor/archive).
6. Click **Install**. On the page with extra modules you do not need to tick anything to play the game in Unity.
7. Wait until the download and the installation are finished.

## Step 2: Download the project

**The easy way, without Git**

1. On this page click the green **Code** button, then **Download ZIP**.
2. Unpack the ZIP into a folder with a short path, for example `C:\Games\Project-Stealth`.

**With Git**

```
git clone https://github.com/sabyasachirakshit/Project-Stealth.git
```

Git LFS is not needed.

## Step 3: Open and play

1. In Unity Hub open **Projects**, click **Add**, then **Add project from disk**.
2. Choose the folder that has `Assets`, `Packages` and `ProjectSettings` inside it.
3. Click the project to open it. **The first time takes long**, maybe 10 to 30 minutes, because Unity prepares every texture, model and sound. Later it opens much faster.
4. In Unity's top menu choose **Project Stealth > Open Mission 01**. You can also double-click `Assets/Stealth/Scenes/Mission01.unity`.
5. Press the **Play** button at the top, in the middle.
6. Click once into the game picture so that it gets your mouse and keyboard. `Esc` pauses the game and gives the mouse back.
7. Press **Play** again to stop.

For a bigger picture, set **Play Maximized** in the bar above the game picture.

## Make your own exe

1. Stop the game if it is running.
2. In Unity's top menu choose **Project Stealth > Build the game (exe)**.
3. The finished game is in `Build/Silent Ops Ghost`. To share it, send the whole folder, not only the `.exe`.

## Controls

| Key | What it does |
| --- | --- |
| `W` `A` `S` `D` | Walk |
| `Shift` | Run. Press again to walk |
| `C` | Crouch. While running: slide |
| Hold `C` | Lie flat and crawl |
| `Space` | Jump |
| Right mouse | Aim |
| Left mouse | Fire. Hold it after a sniper shot to fly with the bullet |
| `R` | Reload. Hold it to look at your weapon |
| `1` to `6` | Choose a weapon |
| Hold `F` | Silencer on or off |
| `X` | Laser on or off. Next to a body: drag it |
| `Caps Lock` | Focus: slow motion |
| `F` | Knife takedown |
| `V` | Knock out a guard from behind, or night vision |
| `E` | Use, open, climb, pick up, tie hands |
| `G` | Grenade. Hold it to see where it lands |
| Middle mouse | Put the grenade pin back in |
| `T` | Throw a stone |
| `Q` | Whistle |
| `Left Ctrl` | Injection: heals you |
| `Left Alt` | Phone: your hacked cameras and sentry guns |
| `F` on the phone | Change between cameras and sentry guns |
| `A` / `D` on the phone | Next camera or gun |
| `B` | Binoculars. `T` for thermal view |
| `M` | Map |
| `Tab` | Hide or show the objectives |
| `Esc` | Pause and settings |

The game is in English, Hindi and Bengali.

## If something goes wrong

- **Unity Hub says the editor version is missing.** Install 6000.7.1f1 as in step 1.
- **Unity shows an empty scene.** Choose **Project Stealth > Open Mission 01**.
- **The menu "Project Stealth" is not there.** Unity is still preparing the project, or there is a red error in the **Console** window. Wait until the bar at the bottom right is finished.
- **Everything is pink, or things are missing.** Close Unity, delete the `Library` folder inside the project, and open the project again. Unity makes it new, so this takes as long as the first time.
- **The scene looks broken.** Choose **Project Stealth > Rebuild Mission 01**. It builds the whole mission again. Changes you made by hand in the scene are lost.
- **It runs slowly.** Close other programs and choose a lower **Graphics** setting in the game's pause menu (`Esc`).

## What is where

| Folder | What |
| --- | --- |
| `Assets/Stealth/Scripts` | The game |
| `Assets/Stealth/Editor` | Builds the mission, the characters and the materials |
| `Assets/Stealth/Shaders` | Skin, weather, plants, fog, night vision |
| `Assets/Stealth/Resources` | Sounds, and the Hindi and Bengali translations |
| `Assets/Stealth/CREDITS.txt` | Where the art and sounds come from, with their licences |
