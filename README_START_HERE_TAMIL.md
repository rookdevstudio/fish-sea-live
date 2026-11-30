# FISH SEA LIVE

## Windows-ல் விளையாட

1. ZIP முழுவதையும் extract செய்யவும். **PLAY_GAME.bat** அல்லது `Builds\Windows\FishSeaLive.exe` திறக்கவும். EXE மற்றும் அதனுடன் வரும் Data folder, DLL files ஒரே இடத்தில் இருக்க வேண்டும்.
2. Game ஆரம்பிக்கும்போது 10 starter fish நீந்தும். புதிய viewer முதலில் comment செய்தால் பெயர், level, HP உடன் fish உருவாகும். அதன்பின் kingfisher ஓர் starter fish-ஐப் பிடிக்கும். ஒரே viewer-ன் அடுத்த comments உணவு, growth, HP கொடுக்கும்.
3. ஒவ்வொரு 10 comments-க்கும் ஒரு level. 50 comments-ல் evolution. 100 comments-ல் golden fish மற்றும் crown. `fight` comment அருகிலுள்ள available fish-ஐ challenge செய்யும்.
4. OBS-ல் **Game Capture → Capture specific window → FishSeaLive.exe** தேர்வு செய்யவும்.

## Host panel மற்றும் YouTube

1. **PLAY_GAME.bat** திறந்து game-ஐ start பண்ணுங்க.
2. Node.js 22 அல்லது அதற்கு மேல் இருந்தால் **OPEN_HOST_PANEL.bat** திறங்க. Bridge தானாக start ஆகும். [Host panel](http://127.0.0.1:8778/host) browser-ல் தனியாகத் திறக்கும்.
3. Streamer.bot-ல் **Platforms → YouTube → Accounts** சென்று broadcaster account-ஐ connect பண்ணுங்க. YouTube LIVE-ஐ Streamer.bot monitor செய்ய வேண்டும். **Servers/Clients → WebSocket Server**-ல் `127.0.0.1:8080`-ல் server-ஐ start பண்ணுங்க. Authentication பயன்படுத்தினால், bridge start செய்யும் முன் `STREAMERBOT_PASSWORD` environment variable-ல் WebSocket password-ஐ set பண்ணலாம்.
4. Panel-ல் **YouTube linked** வந்த பிறகு LIVE chat-ல் `hello` அனுப்பிப் பாருங்க. **Received** மற்றும் **Applied to game** counts உயரும்போது viewer fish தோன்றும். **Test a chat message** மூலம் local-ஆகவும் test பண்ணலாம்.
5. Host panel-ல் Pause/Resume, audio mute, live chat, fights, kingfisher hunt மற்றும் viewer fish actions இருக்கும். **Reset tank** தற்போதைய fish-ஐ clear செய்யும். Viewer progress save ஆகும்.

OBS-ல் **Game Capture → FishSeaLive.exe** தேர்வு செய்யுங்க. Host controls browser-ல் இருக்கும்.

## Unity source

- Unity Hub-ல் இந்த project folder-ஐச் சேர்த்து **Unity 6000.6.7f1**-ல் திறக்கவும்.
- `Assets/Scenes/FishSeaLive.unity` திறந்து Play அழுத்தவும். Editor test keys 1, 2, 3, F, S, G.
- Windows build மீண்டும் உருவாக்க **FISH SEA LIVE → 2 - Build Windows Player**. Output `Builds\Windows\FishSeaLive.exe`.
- `Docs/ASSET_CREDITS_AND_LICENSES.md`-ல் model asset credits மற்றும் license விவரங்கள் உள்ளன.

