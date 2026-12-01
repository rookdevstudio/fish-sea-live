using System;
using UnityEngine;

namespace FishSeaLive
{
    [Serializable]
    internal class HostFish
    {
        public string id, name;
        public int level, health, comments, wins;
        public bool busy;
    }

    [Serializable]
    internal class HostSnapshot
    {
        public string gameId, bridgeSessionId, lastAction;
        public int lastHostSequence, starters, birds, starterLimit;
        public int liveComments, lastLiveChatSequence;
        public int fishSizePercent, cameraZoomPercent, labelSizePercent;
        public float idleSeconds, fightCooldown;
        public bool paused, chatEnabled, fightsEnabled, idleHuntsEnabled, musicMuted, effectsMuted;
        public HostFish[] viewers;
    }

    public partial class FishSeaGame
    {
        private bool paused, musicMuted, effectsMuted;
        private bool chatEnabled = true, fightsEnabled = true, idleHuntsEnabled = true;
        private string lastAction = "Ready";
        private string bridgeSessionId;
        private int lastHostSequence, liveComments, lastLiveChatSequence;
        private int fishSizePercent = 100;
        internal float FishViewScale => fishSizePercent*.01f;
        internal int LabelSizePercent { get; private set; } = 150;
        internal int CameraZoomPercent { get; private set; } = 100;

        internal void BeginBridgeSession(string session)
        {
            bridgeSessionId = session;
            lastHostSequence = 0;
            lastLiveChatSequence = 0;
            lastAction = "Ready";
        }

        internal void ReceiveBridgeEvent(ChatBridgeEvent evt)
        {
            if (evt.kind == "host")
            {
                lastHostSequence = evt.seq;
                lastAction = ApplyHostCommand(evt);
                return;
            }
            if (!chatEnabled && evt.source == "youtube") return;
            if (evt.kind == "comment")
            {
                OnChat(evt.userId,evt.name,evt.message);
                if (evt.source == "youtube")
                {
                    liveComments++;
                    lastLiveChatSequence = evt.seq;
                }
            }
            if (evt.kind == "subscriber") OnNewPublicSubscriber(evt.userId,evt.name);
        }

        private string ApplyHostCommand(ChatBridgeEvent evt)
        {
            active.TryGetValue(evt.userId ?? "",out FishAgent fish);
            switch (evt.command)
            {
                case "pause":
                    paused = evt.value > .5f;
                    Time.timeScale = paused ? 0f : 1f;
                    if (paused) SilenceEffects();
                    return paused ? "Game paused" : "Game resumed";
                case "music":
                    musicMuted = evt.value > .5f;
                    return musicMuted ? "Ocean audio muted" : "Ocean audio on";
                case "effects":
                    effectsMuted = evt.value > .5f;
                    if (effectsMuted) SilenceEffects();
                    return effectsMuted ? "Sound effects muted" : "Sound effects on";
                case "chat":
                    chatEnabled = evt.value > .5f;
                    return chatEnabled ? "Live chat enabled" : "Live chat ignored";
                case "fights":
                    fightsEnabled = evt.value > .5f;
                    return fightsEnabled ? "Chat fights enabled" : "Chat fights disabled";
                case "idleHunts":
                    idleHuntsEnabled = evt.value > .5f;
                    return idleHuntsEnabled ? "Idle viewer hunts enabled" : "Idle viewer hunts disabled";
                case "idleSeconds":
                    inactivitySeconds = Mathf.Clamp(evt.value,30,3600);
                    return "Idle timeout updated";
                case "fightCooldown":
                    fightCooldownSeconds = Mathf.Clamp(evt.value,0,120);
                    lastFight.Clear();
                    return "Fight cooldown updated";
                case "starterCount":
                    minimumWildFish = Mathf.Clamp(Mathf.RoundToInt(evt.value),0,30);
                    EnsureWildFish();
                    EnsureBirds();
                    return "Starter population updated";
                case "fishSize":
                    SetFishSize(Mathf.Clamp(Mathf.RoundToInt(evt.value),50,180));
                    return "Fish size set to "+fishSizePercent+"%";
                case "cameraZoom":
                    CameraZoomPercent = Mathf.Clamp(Mathf.RoundToInt(evt.value),60,180);
                    return "Camera zoom set to "+CameraZoomPercent+"%";
                case "labelSize":
                    LabelSizePercent = Mathf.Clamp(Mathf.RoundToInt(evt.value),75,225);
                    return "Label size set to "+LabelSizePercent+"%";
                case "resetView":
                    SetFishSize(100);
                    CameraZoomPercent = 100;
                    LabelSizePercent = 150;
                    return "View reset to defaults";
                case "demo":
                    if (string.IsNullOrWhiteSpace(evt.name)) return "Enter a test viewer name";
                    OnChat("test:"+evt.name.ToLowerInvariant(),evt.name,evt.message);
                    return "Test comment processed";
                case "kingfisherAttack":
                    if (paused) return "Resume the game to start an attack";
                    foreach (KingfisherAgent bird in birds)
                    {
                        if (bird.IsHunting) continue;
                        foreach (FishAgent target in active.Values)
                            if (bird.TryHostAttack(target)) return "Kingfisher diving for "+target.DisplayName;
                        foreach (FishAgent target in wildlife)
                            if (bird.TryHostAttack(target)) return "Kingfisher diving for a starter fish";
                    }
                    return "Attack needs a free kingfisher and an available fish";
                case "levelUp":
                    if (fish == null || !progress.TryGetValue(fish.UserId,out ViewerProgress state))
                        return "Viewer fish has left";
                    if (state.hostLevels >= 100000) return "Host level limit reached";
                    state.hostLevels = Mathf.Max(0,state.hostLevels) + 1;
                    fish.UpdateProgress(state);
                    saveDirty = true;
                    SaveProgress();
                    return fish.DisplayName+" reached level "+fish.Level;
                case "feed":
                    if (fish == null) return "Viewer fish has left";
                    fish.Eat();
                    return "Fed "+fish.DisplayName;
                case "fight":
                    return TryFight(fish,true) ? "Fight started" : "No available fighters";
                case "remove":
                    if (fish == null) return "Viewer fish has already left";
                    RemoveFish(fish,false,.32f);
                    return "Removed "+fish.DisplayName;
                case "reset":
                    ResetTank();
                    return "Tank reset. Viewer progress saved.";
                default: return "Unknown command";
            }
        }

        private void SetFishSize(int percent)
        {
            if (fishSizePercent == percent) return;
            fishSizePercent = percent;
            foreach (FishAgent fish in wildlife)
                if (fish != null) fish.ApplyViewScale();
            foreach (FishAgent fish in active.Values)
                if (fish != null) fish.ApplyViewScale();
            if (environment != null) environment.ResizeShoals(FishViewScale);
        }

        private void ResetTank()
        {
            StopAllCoroutines();
            SilenceEffects();
            foreach (KingfisherAgent bird in birds) bird.CancelDive();
            foreach (FishAgent fish in active.Values) ClearFromTank(fish.gameObject);
            foreach (FishAgent fish in wildlife) ClearFromTank(fish.gameObject);
            foreach (FoodPellet pellet in pellets) ClearFromTank(pellet.gameObject);
            foreach (GameObject effect in effects) ClearFromTank(effect);
            active.Clear();
            wildlife.Clear();
            pellets.Clear();
            effects.Clear();
            lastFight.Clear();
            EnsureWildFish();
            EnsureBirds();
            SaveProgress();
        }

        private static void ClearFromTank(GameObject item)
        {
            if (item == null) return;
            item.SetActive(false);
            Destroy(item);
        }

        internal HostSnapshot MakeSnapshot(string gameId)
        {
            var snapshot = new HostSnapshot
            {
                gameId = gameId, bridgeSessionId = bridgeSessionId, paused = paused,
                chatEnabled = chatEnabled, fightsEnabled = fightsEnabled,
                idleHuntsEnabled = idleHuntsEnabled, musicMuted = musicMuted, effectsMuted = effectsMuted,
                idleSeconds = inactivitySeconds, fightCooldown = fightCooldownSeconds, starterLimit = minimumWildFish,
                starters = wildlife.Count, birds = birds.Count, viewers = new HostFish[active.Count],
                lastAction = lastAction, lastHostSequence = lastHostSequence,
                liveComments = liveComments, lastLiveChatSequence = lastLiveChatSequence,
                fishSizePercent = fishSizePercent, cameraZoomPercent = CameraZoomPercent, labelSizePercent = LabelSizePercent
            };
            int i = 0;
            foreach (FishAgent fish in active.Values)
                snapshot.viewers[i++] = new HostFish { id = fish.UserId, name = fish.DisplayName, level = fish.Level,
                    health = fish.Health, comments = fish.Comments, wins = progress[fish.UserId].wins, busy = fish.IsBusy };
            return snapshot;
        }
    }
}
