# Fish Sea Live

Fish Sea Live is a Unity aquarium game for livestreams. YouTube comments can add and feed viewer fish through a local Streamer.bot bridge. A separate browser host panel controls fish size, camera zoom, audio, and tank actions.

## Run from source

1. Open this folder in Unity Hub with **Unity 6000.6.7f1**.
2. Open `Assets/Scenes/FishSeaLive.unity` and enter Play Mode. For a Windows player, select **FISH SEA LIVE → 2 - Build Windows Player**.
3. On Windows with Node.js 22 or later, run `OPEN_HOST_PANEL.bat`. The panel opens at [127.0.0.1:8778/host](http://127.0.0.1:8778/host).
4. Use **Send test** in the panel to spawn a fish. To receive YouTube chat, configure the local Streamer.bot YouTube broadcaster and WebSocket server as described in the [technical overview](Docs/TECHNICAL_OVERVIEW.md).

The public project uses the built-in fallback models where optional art is absent. You can assign your own licensed models to the scene's game component in Unity. The source includes the original music and audio effects.

## Asset credits

**blue powder tang** by [Major (majorgalah)](https://sketchfab.com/majorgalah) is included under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The asset is retained as supplied and normalized and animated at runtime. See the [original model](https://sketchfab.com/3d-models/blue-powder-tang-e5ce0c518ecf4631931d824b24b75e89) and [asset credits](Docs/ASSET_CREDITS_AND_LICENSES.md) for details.
