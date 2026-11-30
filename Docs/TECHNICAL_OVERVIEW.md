# Fish Sea Live technical overview

## Runtime

FishSeaGame owns the fish population, viewer progress, combat, audio and host settings. The game starts with ten starter fish. Each new viewer fish lowers the starter population target by one. A kingfisher reserves and catches surplus starter fish. When a viewer leaves and the population falls below the target, a starter fish fills the vacancy. Inactivity hunts are separately configurable.

FishAgent steers between points across the tank in three dimensions. Its position is constrained by the water, floor and tank edges. Imported model animation, body swimming motions, feeding and combat all use those bounds. Viewer stats display above fish. The third fish uses a lower-poly mesh derived from the supplied model. The original source is in Assets/Art/Imported.

FishSeaWorld renders procedural sky, waterline, underwater light, caustics and seabed lighting in one background shader. Kelp, particles and reef geometry add animation and depth. Continuous bubble and plankton particle counts are capped. Food and combat effects have their own limits.

## Live input and operator controls

`Bridge/server.js` serves the host panel and subscribes to Streamer.bot YouTube events over WebSocket. It listens on loopback port 8778 and queues comments, public subscriber events and operator commands. The Unity bridge uses HTTP polling and sends a regular heartbeat with the current game state. Operator commands target the current game instance. The player runs independently when the bridge or Streamer.bot is offline.

On Windows, `OPEN_HOST_PANEL.bat` starts the bridge if needed and opens a separate browser window or tab at `/host`. The panel shows YouTube comments received by the bridge and applied by the game, and offers reconnect, test input, stream controls and individual fish actions. OBS Game Capture can target `FishSeaLive.exe` to capture the game scene. Reset clears the active simulation and retains saved viewer progress. The player uses the existing save format in `Application.persistentDataPath/fish_sea_viewers_v1.json`.

Streamer.bot needs a connected YouTube Broadcaster Account and an active monitored broadcast for real comments. Start its WebSocket server at `127.0.0.1:8080` using the default endpoint `/`. For an authenticated server, start the bridge with the WebSocket password in the `STREAMERBOT_PASSWORD` environment variable. Use `STREAMERBOT_WS` if the WebSocket runs at a different permitted local address.

