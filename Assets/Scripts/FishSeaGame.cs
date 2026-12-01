using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FishSeaLive
{
    [Serializable]
    public class ViewerProgress
    {
        public string id;
        public string name;
        public int comments;
        public int hostLevels;
        public int health;
        public bool hasPet;
        public bool eliminated;
        public long lastCommentUnix;
        public int wins;
    }

    [Serializable]
    public class ViewerSaveFile
    {
        public List<ViewerProgress> players = new List<ViewerProgress>();
    }

    /// <summary>
    /// Unity-only simulation. Streamer.bot input arrives via FishSeaBridge.
    /// No paid events, Super Chat or monetization dependencies.
    /// </summary>
    public partial class FishSeaGame : MonoBehaviour
    {
        private GUIStyle studioWatermark;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (studioWatermark == null)
                studioWatermark = new GUIStyle(GUI.skin.label) {
                    alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(.87f,.97f,1f,.85f) }
                };
            studioWatermark.fontSize = Mathf.Clamp(Screen.height/54,13,26);
            GUI.Label(new Rect(Screen.width-230,Screen.height-42,214,30),
                "Created by rookdevstudio",studioWatermark);
        }

        public static FishSeaGame Instance { get; private set; }
        [Header("User-provided model assets")]
        public GameObject[] fishModels;
        public Texture2D[] fishTextures;
        public RuntimeAnimatorController[] fishAnimators;
        public GameObject kingfisherModel;
        public RuntimeAnimatorController kingfisherAnimator;
        [Header("Original audio")]
        public AudioClip oceanMusic;
        public AudioClip eatSound;
        public AudioClip fightSound;
        public AudioClip catchSound;
        public AudioClip evolveSound;
        [Header("Game settings")]
        public bool enableStreamerBotBridge = true;
        public bool enableKeyboardTesting = true;
        public int minimumWildFish = 10;
        public int maximumViewerFish = 90;
        public float inactivitySeconds = 180f;
        public float fightCooldownSeconds = 15f;
        public float surfaceY = 4.1f;
        public float leftEdge = -15.5f, rightEdge = 15.5f;
        public float bottomY = -7.3f;

        private readonly Dictionary<string, ViewerProgress> progress = new Dictionary<string, ViewerProgress>();
        private readonly Dictionary<string, FishAgent> active = new Dictionary<string, FishAgent>();
        private readonly Dictionary<string, float> lastFight = new Dictionary<string, float>();
        private readonly List<FishAgent> wildlife = new List<FishAgent>();
        private readonly List<KingfisherAgent> birds = new List<KingfisherAgent>();
        private float saveTimer;
        private int nextWildIndex;
        private bool saveDirty;
        private FishSeaWorld environment;
        private Material pelletMaterial;
        private Camera viewCamera;
        private readonly HashSet<FoodPellet> pellets = new HashSet<FoodPellet>();
        private readonly List<GameObject> effects = new List<GameObject>();
        private string saveFile;

        private long UtcNow { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }
        public ICollection<FishAgent> ActiveViewerFish { get { return active.Values; } }
        public int FishCount => active.Count + wildlife.Count;
        public int StarterCount => wildlife.Count;
        public int BirdCount => birds.Count;
        public float MinFishY(float margin) => bottomY + Mathf.Min(1.45f, margin);
        public float MaxFishY(float margin) => surfaceY - .32f - margin;

        internal Vector3 KeepInWater(Vector3 position, float margin)
        {
            position.x = Mathf.Clamp(position.x,leftEdge+margin,rightEdge-margin);
            position.y = Mathf.Clamp(position.y,MinFishY(margin),MaxFishY(margin));
            return position;
        }

        internal Vector3 RandomSwimPosition(float margin, float nearDepth, float farDepth)
        {
            return new Vector3(UnityEngine.Random.Range(leftEdge+margin,rightEdge-margin),
                UnityEngine.Random.Range(MinFishY(margin),MaxFishY(margin)),
                UnityEngine.Random.Range(nearDepth,farDepth));
        }

        private void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            saveFile = Path.Combine(Application.persistentDataPath, "fish_sea_viewers_v1.json");
            LoadProgress();
        }

        private void Start()
        {
            GameObject world = new GameObject("WORLD - Animated Ocean");
            world.transform.SetParent(transform, false);
            viewCamera = Camera.main;
            if (viewCamera == null) viewCamera = FindAnyObjectByType<Camera>();
            environment = world.AddComponent<FishSeaWorld>();
            environment.Initialize(this,viewCamera);
            pelletMaterial = ModelTools.ColorMaterial(new Color(1,.76f,.21f));
            SetupFeedback();
            EnsureWildFish();
            EnsureBirds();
            if (enableStreamerBotBridge) gameObject.AddComponent<FishSeaBridge>().Initialize(this);
            Debug.Log("FISH SEA LIVE: Game running. First comment spawns a fish; every valid comment gives food; fight triggers battle.");
        }

        private void Update()
        {
            UpdateMusic();
            saveTimer += Time.deltaTime;
            if (saveTimer > 18f) { saveTimer = 0; SaveProgress(); }
            if (enableKeyboardTesting && Application.isEditor && !paused) KeyboardDemo();
        }

        public void OnChat(string userId, string viewerName, string message)
        {
            string cleanName = Sanitize(viewerName, 24);
            string id = Sanitize(userId, 90);
            if (string.IsNullOrEmpty(id)) id = "name:" + cleanName.ToLowerInvariant();
            if (cleanName.Length == 0) cleanName = "VIEWER";
            if (message == null) message = "";
            ViewerProgress state;
            if (!progress.TryGetValue(id, out state))
            {
                state = new ViewerProgress { id = id, name = cleanName, comments = 0, health = 0, lastCommentUnix = UtcNow };
                progress.Add(id, state);
            }
            state.name = cleanName;
            state.comments = Mathf.Min(1000000, state.comments + 1);
            state.lastCommentUnix = UtcNow;
            state.health = Mathf.Clamp(state.health + 1, 1, Mathf.Max(100, state.comments));
            state.eliminated = false;
            saveDirty = true;

            FishAgent fish;
            if (!active.TryGetValue(id, out fish) || fish == null)
                fish = SpawnViewer(state);
            else
                fish.UpdateProgress(state);

            if (fish != null)
            {
                fish.Eat();
                if (state.comments == 50 || state.comments == 100) fish.Evolve();
                if (fightsEnabled && string.Equals(message.Trim(), "fight", StringComparison.OrdinalIgnoreCase))
                    TryFight(fish, false);

            }
        }

        public void OnNewPublicSubscriber(string userId, string viewerName)
        {
            string name = Sanitize(viewerName, 24);
            string id = Sanitize(userId, 90);
            if (id.Length == 0) id = "name:" + name.ToLowerInvariant();
            ViewerProgress state;
            if (!progress.TryGetValue(id, out state))
            {
                state = new ViewerProgress { id = id, name = name, comments = 0, health = 0, hasPet = true, lastCommentUnix = UtcNow };
                progress[id] = state;
            }
            state.hasPet = true;
            saveDirty = true;
            FishAgent fish;
            if (active.TryGetValue(id, out fish) && fish != null) fish.UpdateProgress(state);
            SaveProgress();
        }

        private FishAgent SpawnViewer(ViewerProgress state)
        {
            if (active.Count >= Mathf.Clamp(maximumViewerFish,1,120) && !CullOldFish()) return null;
            GameObject go = new GameObject("VIEWER FISH - " + state.name);
            go.transform.SetParent(transform);
            go.transform.position = RandomSwimPosition(1.5f,-2.2f,.55f);
            FishAgent agent = go.AddComponent<FishAgent>();
            agent.Configure(this, state, false, ChooseModel(state.id));
            active[state.id] = agent;
            EnsureBirds();
            return agent;
        }

        private int ChooseModel(string id)
        {
            if (fishModels == null || fishModels.Length == 0) return -1;
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in id) { hash ^= c; hash *= 16777619; }
                return (int)(hash % (uint)fishModels.Length);
            }
        }

        private void EnsureWildFish()
        {
            int needed = Mathf.Clamp(minimumWildFish - active.Count, 0, 30);
            while (wildlife.Count < needed)
            {
                int index = wildlife.Count;
                GameObject go = new GameObject("STARTER FISH");
                go.transform.SetParent(transform);
                float x = Mathf.Lerp(leftEdge+2f,rightEdge-2f,(index+.5f)/needed);
                float y = Mathf.Lerp(bottomY+1.6f,surfaceY-1.45f,Mathf.Repeat(.19f + index*.618f,1f));
                go.transform.position = new Vector3(x,y,UnityEngine.Random.Range(-.7f,2.1f));
                FishAgent fish = go.AddComponent<FishAgent>();
                fish.Configure(this,null,true,(nextWildIndex++)%Mathf.Max(1,fishModels?.Length ?? 0));
                wildlife.Add(fish);
            }
        }

        private void EnsureBirds()
        {
            int total = Mathf.Max(minimumWildFish,active.Count);
            int desired = total < 20 ? 1 : total < 40 ? 2 : total < 70 ? 3 : 4;
            while (birds.Count < desired)
            {
                GameObject go = new GameObject("KINGFISHER - AI " + (birds.Count + 1));
                go.transform.SetParent(transform);
                KingfisherAgent bird = go.AddComponent<KingfisherAgent>();
                bird.Configure(this, kingfisherModel, kingfisherAnimator, birds.Count);
                birds.Add(bird);
            }
            while (birds.Count > desired)
            {
                int i = birds.Count - 1;
                KingfisherAgent bird = birds[i];
                if (bird.IsHunting) break;
                birds.RemoveAt(i);
                if (bird != null) Destroy(bird.gameObject);
            }
        }

        internal FishAgent GetReplacementTarget(Vector3 origin)
        {
            int needed = Mathf.Max(0,minimumWildFish-active.Count);
            int reserved = 0;
            foreach (FishAgent fish in wildlife)
                if (fish.IsBirdPrey) reserved++;
            if (wildlife.Count-reserved <= needed) return null;

            FishAgent closest = null;
            float best = float.PositiveInfinity;
            foreach (FishAgent fish in wildlife)
            {
                if (fish.IsBusy || fish.IsEliminated) continue;
                float cost = Mathf.Abs(fish.transform.position.x-origin.x)*.48f + surfaceY-fish.transform.position.y;
                if (cost < best) { best = cost; closest = fish; }
            }
            return closest;
        }

        internal FishAgent GetIdleTarget()
        {
            if (!idleHuntsEnabled) return null;
            FishAgent oldest = null;
            long now = UtcNow;
            long longest = 0;
            foreach (FishAgent fish in active.Values)
            {
                if (fish.IsBusy || fish.IsEliminated) continue;
                long age = now - fish.LastCommentUnix;
                if (age >= inactivitySeconds && age > longest) { longest = age; oldest = fish; }
            }
            return oldest;
        }

        internal bool CanBirdCatch(FishAgent fish)
        {
            if (fish == null || fish.IsEliminated) return false;
            if (fish.IsWild) return wildlife.Count > Mathf.Max(0,minimumWildFish-active.Count);
            return idleHuntsEnabled && UtcNow-fish.LastCommentUnix >= inactivitySeconds;
        }

        internal void BirdCaught(FishAgent fish, Vector3 waterline)
        {
            DiveFeedback(waterline,fish.transform.position);
            RemoveFish(fish,false,0);
        }

        private bool TryFight(FishAgent fish, bool fromHost)
        {
            if (fish == null || fish.IsBusy || fish.IsEliminated) return false;
            if (!fromHost && lastFight.TryGetValue(fish.UserId,out float until) && Time.time < until) return false;
            FishAgent target = NearestTarget(fish);
            if (target == null) return false;
            if (!fromHost) lastFight[fish.UserId] = Time.time + fightCooldownSeconds;
            StartCoroutine(Fight(fish,target));
            return true;
        }

        private IEnumerator Fight(FishAgent initiator, FishAgent target)
        {
            initiator.IsBusy = true;
            target.IsBusy = true;
            Vector3 a = initiator.transform.position, b = target.transform.position;
            Vector3 center = KeepInWater((a+b)*.5f,Mathf.Max(1.9f,Mathf.Max(initiator.SwimMargin,target.SwimMargin)));
            center.z = -2.15f;
            Vector3 axis = a.x <= b.x ? Vector3.right : Vector3.left;
            Vector3 stanceA = center-axis*1.1f, stanceB = center+axis*1.1f;
            initiator.TurnTo(axis);
            target.TurnTo(-axis);
            yield return FightMove(initiator,target,a,b,stanceA,stanceB,.65f);

            for (int pass = 0; pass < 2 && BothInFight(initiator,target); pass++)
            {
                if (pass == 0) ShowCallout(center+Vector3.up*.75f,"CLASH",new Color(.69f,.98f,1),.67f);
                Vector3 hitA = center-axis*.28f+Vector3.up*.13f;
                Vector3 hitB = center+axis*.28f-Vector3.up*.11f;
                yield return FightMove(initiator,target,stanceA,stanceB,hitA,hitB,.27f);
                if (!BothInFight(initiator,target)) break;
                ClashFeedback(center,pass > 0);
                yield return FightMove(initiator,target,hitA,hitB,stanceA,stanceB,.28f);
            }
            if (!BothInFight(initiator,target))
            {
                if (initiator != null && !initiator.IsEliminated) initiator.IsBusy = false;
                if (target != null && !target.IsEliminated) target.IsBusy = false;
                yield break;
            }

            FishAgent winner = initiator.Health >= target.Health ? initiator : target;
            FishAgent loser = winner == initiator ? target : initiator;
            int winnerHp = Mathf.Max(1,Mathf.Abs(initiator.Health-target.Health)-2);
            winner.SetHealth(winnerHp);
            if (!winner.IsWild && progress.TryGetValue(winner.UserId,out ViewerProgress state))
            {
                state.health = winnerHp;
                state.wins++;
                saveDirty = true;
            }
            winner.IsBusy = false;
            ShowCallout(center+Vector3.up*1.12f,winner.DisplayName+" WINS",new Color(1,.88f,.48f),1.15f);
            RemoveFish(loser,true,.42f);
            SaveProgress();
        }

        private static bool BothInFight(FishAgent a, FishAgent b)
            => a != null && b != null && !a.IsEliminated && !b.IsEliminated;

        private static IEnumerator FightMove(FishAgent a,FishAgent b,Vector3 fromA,Vector3 fromB,
            Vector3 toA,Vector3 toB,float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration && BothInFight(a,b))
            {
                elapsed += Time.deltaTime;
                float amount = Mathf.SmoothStep(0,1,elapsed/duration);
                a.MoveTo(Vector3.Lerp(fromA,toA,amount));
                b.MoveTo(Vector3.Lerp(fromB,toB,amount));
                yield return null;
            }
        }

        private void RemoveFish(FishAgent fish, bool loseHealth, float seconds)
        {
            if (fish == null || fish.IsEliminated) return;
            if (fish.IsWild) wildlife.Remove(fish);
            else
            {
                active.Remove(fish.UserId);
                lastFight.Remove(fish.UserId);
                if (progress.TryGetValue(fish.UserId,out ViewerProgress state))
                {
                    state.eliminated = true;
                    if (loseHealth) state.health = 0;
                    saveDirty = true;
                }
            }
            fish.MarkEliminated(seconds);
            if (seconds <= 0) fish.gameObject.SetActive(false);
            else TrackEffect(fish.gameObject);
            Destroy(fish.gameObject,seconds);
            EnsureWildFish();
            EnsureBirds();
        }

        private FishAgent NearestTarget(FishAgent source)
        {
            FishAgent closest = null;
            float best = float.PositiveInfinity;
            foreach (FishAgent f in active.Values)
            {
                if (f == source || f == null || f.IsBusy || f.IsEliminated) continue;
                float d = (f.transform.position - source.transform.position).sqrMagnitude;
                if (d < best) { best = d; closest = f; }
            }
            foreach (FishAgent f in wildlife)
            {
                if (f == source || f == null || f.IsBusy || f.IsEliminated) continue;
                float d = (f.transform.position - source.transform.position).sqrMagnitude;
                if (d < best) { best = d; closest = f; }
            }
            return closest;
        }

        private bool CullOldFish()
        {
            FishAgent oldest = null;
            long oldestTime = long.MaxValue;
            foreach (FishAgent fish in active.Values)
            {
                if (fish != null && !fish.IsBusy && fish.LastCommentUnix < oldestTime)
                { oldestTime = fish.LastCommentUnix; oldest = fish; }
            }
            if (oldest == null) return false;
            active.Remove(oldest.UserId);
            lastFight.Remove(oldest.UserId);
            oldest.gameObject.SetActive(false);
            Destroy(oldest.gameObject);
            return true;
        }

        public GameObject GetFishModel(int index)
        {
            if (fishModels == null || fishModels.Length == 0 || index < 0) return null;
            return fishModels[index % fishModels.Length];
        }
        public Texture2D GetFishTexture(int index)
        {
            if (fishTextures == null || index < 0 || index >= fishTextures.Length) return null;
            return fishTextures[index];
        }
        public RuntimeAnimatorController GetFishAnimator(int index)
        {
            if (fishAnimators == null || index < 0 || index >= fishAnimators.Length) return null;
            return fishAnimators[index];
        }
        public void DropFood(FishAgent fish)
        {
            if (fish == null || fish.IsEliminated || pellets.Count >= 45) return;
            GameObject food = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            food.name = "Chat food";
            food.transform.SetParent(transform,false);
            Destroy(food.GetComponent<Collider>());
            food.GetComponent<Renderer>().sharedMaterial = pelletMaterial;
            FoodPellet pellet = food.AddComponent<FoodPellet>();
            pellets.Add(pellet);
            pellet.Setup(this,fish);
            Destroy(food,2.5f);
        }

        internal void ReleasePellet(FoodPellet pellet) => pellets.Remove(pellet);

        private void TrackEffect(GameObject effect)
        {
            effects.RemoveAll(item => item == null);
            if (effects.Count >= 32)
            {
                effects[0].SetActive(false);
                Destroy(effects[0]);
                effects.RemoveAt(0);
            }
            effects.Add(effect);
        }

        private void ShowCallout(Vector3 position, string text, Color tint, float seconds)
        {
            TextMesh title = ModelTools.CreateText("Fight result",transform,tint);
            title.transform.position = KeepInWater(position,.6f)+Vector3.back*3f;
            title.text = text;
            TrackEffect(title.gameObject);
            Destroy(title.gameObject,seconds);
            StartCoroutine(AnimateCallout(title,tint,seconds));
        }

        private static IEnumerator AnimateCallout(TextMesh title, Color tint, float seconds)
        {
            Vector3 at = title.transform.position;
            float elapsed = 0;
            while (elapsed < seconds && title != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed/seconds);
                title.transform.position = at + Vector3.up*(t*.29f);
                title.transform.localScale = Vector3.one*Mathf.Lerp(.73f,1.06f,Mathf.Clamp01(t*4));
                tint.a = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1f,t));
                title.color = tint;
                yield return null;
            }
        }

        private void KeyboardDemo()
        {
            #if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1)) OnChat("demo:arun", "Arun", "hello");
            if (Input.GetKeyDown(KeyCode.Alpha2)) OnChat("demo:priya", "Priya", "hello");
            if (Input.GetKeyDown(KeyCode.Alpha3)) OnChat("demo:kavin", "Kavin", "hello");
            if (Input.GetKeyDown(KeyCode.F)) OnChat("demo:arun", "Arun", "fight");
            if (Input.GetKeyDown(KeyCode.S)) OnNewPublicSubscriber("demo:arun", "Arun");
            if (Input.GetKeyDown(KeyCode.G)) DemoGold();
#endif
        }
        private void DemoGold()
        {
            const string id = "demo:arun";
            ViewerProgress p;
            if (!progress.TryGetValue(id, out p))
            {
                OnChat(id, "Arun", "demo");
                p = progress[id];
            }
            saveDirty = true;
            p.comments = 100; p.health = Mathf.Max(100, p.health); p.lastCommentUnix = UtcNow;
            FishAgent fish;
            if (!active.TryGetValue(id, out fish) || fish == null) fish = SpawnViewer(p);
            if (fish != null) { fish.UpdateProgress(p); fish.Evolve(); }
        }
        private void LoadProgress()
        {
            try
            {
                if (!File.Exists(saveFile)) return;
                ViewerSaveFile result = JsonUtility.FromJson<ViewerSaveFile>(File.ReadAllText(saveFile));
                if (result == null || result.players == null) return;
                foreach (ViewerProgress p in result.players)
                    if (p != null && !string.IsNullOrEmpty(p.id)) progress[p.id] = p;
                Debug.Log("FISH SEA LIVE: Loaded " + progress.Count + " saved viewers.");
            }
            catch (Exception e) { Debug.LogWarning("Fish Sea save read failed: " + e.Message); }
        }
        private void SaveProgress()
        {
            if (!saveDirty) return;
            try
            {
                ViewerSaveFile payload = new ViewerSaveFile();
                payload.players.AddRange(progress.Values);
                string temporary = saveFile + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(payload));
                if (File.Exists(saveFile)) File.Replace(temporary,saveFile,null);
                else File.Move(temporary,saveFile);
                saveDirty = false;
            }
            catch (Exception e) { Debug.LogWarning("Fish Sea save write failed: " + e.Message); }
        }
        private static string Sanitize(string s, int max)
        {
            if (s == null) return "";
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (b.Length >= max) break;
                if (!char.IsControl(c) && c != '<' && c != '>') b.Append(c);
            }
            return b.ToString().Trim();
        }
        private void OnApplicationQuit() { SaveProgress(); }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SaveProgress();
            Time.timeScale = 1;
            Instance = null;

        }
    }
}


