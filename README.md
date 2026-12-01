# Fish Sea Live

**Created by [rookdevstudio](https://github.com/rookdevstudio)**

A Unity livestream aquarium game with a separate browser host panel and YouTube chat integration through Streamer.bot.

![Fish Sea Live gameplay with fish and kingfishers](Docs/fish-sea-live-gameplay.jpg)

*Captured in Unity Play Mode with optional fish and kingfisher models. Created by rookdevstudio.*

[Host panel reference illustration](Docs/fish-sea-live-reference.png)

## How to use (English)

1. Clone the repository and open it in **Unity Hub** with **Unity 6000.6.7f1**. Open `Assets/Scenes/FishSeaLive.unity`, then click **Play**.
2. For a Windows build, choose **FISH SEA LIVE → 2 - Build Windows Player**. Once the build finishes, run `PLAY_GAME.bat`.
3. Install **Node.js 22 or later** and run `OPEN_HOST_PANEL.bat`. Use **Send test** to spawn a fish, **Fish size** and **Camera zoom** to frame the scene, and **Viewer name and level size** to adjust labels from 75% to 225% (default 150%). **Reset view** restores the defaults. Use **Level +1** on a viewer row to raise their fish level. **Launch kingfisher attack** removes the fish when the bird catches it.
4. For YouTube LIVE, connect your broadcaster account in **Streamer.bot**, enable its WebSocket server at `127.0.0.1:8080`, and monitor the broadcast. In OBS, use **Game Capture** for `FishSeaLive.exe`.

## பயன்படுத்துவது எப்படி (தமிழ்)

1. இந்த repo-வை clone செய்து **Unity Hub**-ல் **Unity 6000.6.7f1** மூலம் திறக்கவும். `Assets/Scenes/FishSeaLive.unity` scene-ஐ திறந்து **Play** அழுத்தவும்.
2. Windows build வேண்டுமெனில் **FISH SEA LIVE → 2 - Build Windows Player** தேர்வு செய்யவும். Build முடிந்ததும் `PLAY_GAME.bat` இயக்கவும்.
3. **Node.js 22 அல்லது அதற்கு மேல்** நிறுவி, `OPEN_HOST_PANEL.bat` இயக்கவும். **Send test** மூலம் மீனை உருவாக்கலாம். **Fish size**, **Camera zoom** மூலம் காட்சியை மாற்றலாம். **Viewer name and level size** மூலம் பெயர், level அளவை 75% முதல் 225% வரை மாற்றலாம் (இயல்புநிலை 150%). **Reset view** இயல்புநிலை அளவுகளை மீட்டமைக்கும். Viewer row-ல் **Level +1** அழுத்தி மீனின் level-ஐ உயர்த்தலாம். **Launch kingfisher attack** அழுத்தினால் kingfisher பிடிக்கும் மீன் tank-லிருந்து நீங்கும்.
4. YouTube LIVE chat-க்கு **Streamer.bot**-ல் broadcaster account-ஐ இணைத்து, `127.0.0.1:8080` WebSocket server-ஐ இயக்கி உங்கள் live stream-ஐ monitor செய்யவும். OBS-ல் **Game Capture** மூலம் `FishSeaLive.exe`-ஐ தேர்வு செய்யவும்.

## Credits

The game code, host panel, original audio, and reference illustration were created for **rookdevstudio**. The public project uses built-in fallback models where optional licensed art is absent.

**Blue powder tang** by [Major (majorgalah)](https://sketchfab.com/majorgalah) is included under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The supplied model is normalized and animated at runtime. [Original model](https://sketchfab.com/3d-models/blue-powder-tang-e5ce0c518ecf4631931d824b24b75e89) · [Asset credits](Docs/ASSET_CREDITS_AND_LICENSES.md) · [Technical overview](Docs/TECHNICAL_OVERVIEW.md)

