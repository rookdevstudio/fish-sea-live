using System.Collections.Generic;
using UnityEngine;

namespace FishSeaLive
{
    public class FishAgent : MonoBehaviour
    {
        public FishSeaGame Game { get; private set; }
        public string UserId { get; private set; }
        public bool IsWild { get; private set; }
        public bool IsBusy { get; set; }
        public bool IsBirdPrey { get; private set; }
        public bool IsEliminated { get; private set; }
        public long LastCommentUnix { get; private set; }
        public int Health { get; private set; }
        public int Comments { get; private set; }
        private int hostLevels;
        public int Level => 1 + Comments / 10 + hostLevels;
        public string DisplayName => IsWild ? "Wild fish" : viewerName;
        private float DisplayScale => growthScale*Game.FishViewScale;
        public float SwimMargin => .43f + DisplayScale*.79f;
        internal Vector3 MouthPosition => transform.position + modelHolder.right*(.48f*modelHolder.localScale.x) +
            modelHolder.up*.045f;

        private string viewerName;
        private Transform modelHolder, pet, labelRoot, healthFill, crown;
        private TextMesh nameLabel, statsLabel, nameShadow;
        private Animator swimAnimator;
        private AnimationState swimClip;
        private Renderer[] modelRenderers;
        private Transform tail;
        private Quaternion tailRest;
        private Vector3 destination, direction;
        private float speed, travelSpeed, seed, swimPhase, bank, growthScale = 1f;
        private float feedTime, defeatTime, defeatLength;
        private bool gold;

        public void Configure(FishSeaGame game, ViewerProgress state, bool wild, int modelIndex)
        {
            Game = game;
            IsWild = wild;
            seed = Random.value * 999f;
            speed = Random.Range(1.15f,2.35f);
            travelSpeed = speed*.72f;
            swimPhase = Random.value*2f*Mathf.PI;
            if (wild)
            {
                Comments = Random.Range(4,28);
                Health = Comments;
            }
            else
            {
                UserId = state.id;
                viewerName = state.name;
                Comments = state.comments;
                hostLevels = Mathf.Clamp(state.hostLevels,0,100000);
                Health = Mathf.Max(1,state.health);
                LastCommentUnix = state.lastCommentUnix;
                gold = state.comments >= 100;
            }

            modelHolder = new GameObject("Swimming model").transform;
            modelHolder.SetParent(transform,false);
            BuildModel(modelIndex);
            UpdateGrowth();
            modelHolder.localScale = Vector3.one*DisplayScale;
            MoveTo(transform.position);
            ChooseDestination();
            direction = (destination-transform.position).normalized;
            modelHolder.localRotation = ModelTools.MotionRotation(direction);
            if (!wild)
            {
                CreateLabel();
                if (state.hasPet) SpawnPet();
            }
            if (gold) TintGold();
        }

        private void BuildModel(int modelIndex)
        {
            GameObject source = Game.GetFishModel(modelIndex);
            if (source == null)
            {
                tail = ModelTools.CreateFallbackFish(modelHolder,IsWild ? new Color(.22f,.77f,.69f) : new Color(.98f,.47f,.22f));
                tailRest = tail.localRotation;
                return;
            }

            GameObject model = Instantiate(source,modelHolder);
            model.name = "Imported fish";
            Transform[] rig = model.GetComponentsInChildren<Transform>(true);
            // The clownfish's textured snout is on Bone.010's side of the rig.
            Transform head = ModelTools.FindPart(rig,"Bone.010");
            Transform rear = ModelTools.FindPart(rig,"Bone.002");
            if (head == null || rear == null)
            {
                head = ModelTools.FindPart(rig,"Head_18");
                rear = ModelTools.FindPart(rig,"Root_41");
            }
            Transform staticTail = ModelTools.FindPart(rig,"Sphere.030");
            Vector3 nose = head != null && rear != null ? head.position-rear.position :
                staticTail != null ? staticTail.parent.TransformDirection(Vector3.forward) : Vector3.zero;
            ModelTools.Normalize(model.transform,1.56f,nose);
            modelRenderers = model.GetComponentsInChildren<Renderer>();
            Texture2D texture = Game.GetFishTexture(modelIndex);
            if (texture != null)
            {
                var properties = new MaterialPropertyBlock();
                foreach (Renderer renderer in modelRenderers)
                {
                    Material material = renderer.sharedMaterial;
                    if (material == null || material.mainTexture != null) continue;
                    properties.SetTexture("_MainTex",texture);
                    properties.SetTexture("_BaseMap",texture);
                    renderer.SetPropertyBlock(properties);
                }
            }

            swimAnimator = model.GetComponentInChildren<Animator>();
            RuntimeAnimatorController controller = Game.GetFishAnimator(modelIndex);
            if (controller != null)
            {
                if (swimAnimator == null) swimAnimator = model.AddComponent<Animator>();
                swimAnimator.runtimeAnimatorController = controller;
                swimAnimator.applyRootMotion = false;
            }

            var legacySwim = model.GetComponentInChildren<Animation>();
            if (legacySwim != null && controller == null)
            {
                legacySwim.wrapMode = WrapMode.Loop;
                foreach (AnimationState clip in legacySwim)
                {
                    clip.wrapMode = WrapMode.Loop;
                    legacySwim.Play(clip.name);
                    clip.normalizedTime = Mathf.Repeat(seed,.99f);
                    swimClip = clip;
                    break;
                }
            }
            if (staticTail != null && swimClip == null && controller == null &&
                staticTail.TryGetComponent<Renderer>(out var fin))
            {
                tail = new GameObject("Tail hinge").transform;
                tail.SetParent(modelHolder,false);
                tail.position = fin.bounds.center + Vector3.right*(fin.bounds.extents.x*.76f);
                staticTail.SetParent(tail,true);
                tailRest = tail.localRotation;
            }
        }

        public void UpdateProgress(ViewerProgress state)
        {
            viewerName = state.name;
            LastCommentUnix = state.lastCommentUnix;
            Comments = state.comments;
            hostLevels = Mathf.Clamp(state.hostLevels,0,100000);
            Health = Mathf.Max(1,state.health);
            UpdateGrowth();
            if (!gold && Comments >= 100) TintGold();
            if (state.hasPet && pet == null) SpawnPet();
            RefreshLabel();
        }

        public void SetHealth(int value)
        {
            Health = Mathf.Max(0,value);
            RefreshLabel();
        }

        public void Eat()
        {
            feedTime = .65f;
            Game.DropFood(this);
        }

        public void Evolve()
        {
            Game.EvolutionFeedback(transform.position,Comments >= 100);
            if (Comments >= 100) TintGold();
        }

        private void UpdateGrowth()
        {
            float c = Mathf.Clamp(Comments,1,250);
            growthScale = IsWild ? Mathf.Lerp(.69f,1.03f,c/30f) :
                Mathf.Clamp(.77f+Mathf.Sqrt(c)*.073f+(c >= 50 ? .19f : 0)+(c >= 100 ? .29f : 0),.77f,2.18f);
        }

        private void TintGold()
        {
            if (crown != null) return;
            gold = true;
            crown = new GameObject("Golden evolution").transform;
            crown.SetParent(modelHolder,false);
            crown.localPosition = new Vector3(0f,.41f,-.10f);
            Material goldMat = ModelTools.ColorMaterial(new Color(1f,.71f,.12f));
            for (int i = -2; i <= 2; i++)
            {
                GameObject gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                gem.name = "Crown point";
                Destroy(gem.GetComponent<Collider>());
                gem.transform.SetParent(crown,false);
                gem.transform.localPosition = new Vector3(i*.071f,.08f-Mathf.Abs(i)*.016f,0);
                gem.transform.localScale = new Vector3(.10f,.14f,.075f);
                gem.GetComponent<Renderer>().sharedMaterial = goldMat;
            }
            if (modelRenderers == null) return;

            var properties = new MaterialPropertyBlock();
            Color tint = new Color(1f,.76f,.30f);
            foreach (Renderer renderer in modelRenderers)
            {
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_Color",tint);
                properties.SetColor("_BaseColor",tint);
                renderer.SetPropertyBlock(properties);
            }
        }

        private void ChooseDestination()
        {
            destination = Game.RandomSwimPosition(SwimMargin+.25f,IsWild ? -.55f : -2.4f,IsWild ? 2.7f : .65f);
            float from = transform.position.x;
            if (Mathf.Abs(destination.x-from) < 4.2f)
                destination.x = from > 0f ? from - 5f : from + 5f;
        }

        internal void TurnTo(Vector3 toward)
        {
            if (toward.sqrMagnitude > .001f) direction = toward.normalized;
        }

        internal void MoveTo(Vector3 position) => transform.position = Game.KeepInWater(position,SwimMargin);

        internal void ReserveForBird(bool reserved)
        {
            IsBirdPrey = reserved;
            IsBusy = reserved;
            if (reserved) travelSpeed = 0f;
            if (!reserved) ChooseDestination();
        }

        public void MarkEliminated(float seconds)
        {
            IsEliminated = true;
            IsBusy = true;
            defeatLength = seconds;
            defeatTime = 0;
            if (labelRoot != null) labelRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Game == null || Time.deltaTime <= 0f) return;
            float dt = Time.deltaTime;
            if (IsEliminated)
            {
                defeatTime += dt;
                float dissolve = Mathf.Clamp01(defeatTime / Mathf.Max(.01f,defeatLength));
                modelHolder.localScale = Vector3.one * (DisplayScale*(1f-Mathf.SmoothStep(0f,1f,dissolve)));
                modelHolder.Rotate(0,dt*145f,dt*115f,Space.Self);
                MoveTo(transform.position + Vector3.down*dt*.78f);
                return;
            }
            if (!IsBusy) Swim(dt);
            AnimateBody(dt);
        }

        private void Swim(float dt)
        {
            Vector3 position = transform.position;
            Vector3 toward = destination-position;
            if (toward.sqrMagnitude < 2.1f)
            {
                ChooseDestination();
                toward = destination-position;
            }
            float slope = Mathf.Max(.4f,Mathf.Sqrt(toward.x*toward.x+toward.z*toward.z)*.63f);
            toward.y = Mathf.Clamp(toward.y + Mathf.Sin(Time.time*1.12f+seed)*.28f,-slope,slope);
            Vector3 desired = toward.normalized;
            Vector3 previous = direction;
            direction = Vector3.RotateTowards(direction,desired,dt*2.25f,0f);
            float alignment = Mathf.Clamp01(Vector3.Dot(direction,desired));
            float targetSpeed = speed*(.70f+alignment*.30f + feedTime*.40f + Mathf.Sin(swimPhase)*.065f);
            travelSpeed = Mathf.Lerp(travelSpeed,targetSpeed,1f-Mathf.Exp(-3.1f*dt));
            MoveTo(position+direction*(travelSpeed*dt));
            Vector3 travelled = transform.position-position;
            if (travelled.sqrMagnitude > .0000001f) direction = travelled.normalized;
            float turn = Vector3.Cross(previous,direction).y;
            bank = Mathf.Lerp(bank,Mathf.Clamp(-turn*165f,-17f,17f),1f-Mathf.Exp(-7f*dt));
        }

        private void AnimateBody(float dt)
        {
            float effort = IsBusy ? 1.30f : Mathf.Clamp(travelSpeed*.65f,.6f,1.52f);
            swimPhase = Mathf.Repeat(swimPhase+dt*(5.5f+effort*3.4f),2f*Mathf.PI);
            float beat = Mathf.Sin(swimPhase);
            if (IsBusy) bank = Mathf.MoveTowards(bank,0f,dt*50f);
            Quaternion pose = ModelTools.MotionRotation(direction,bank) *
                Quaternion.Euler(beat*2f,beat*(tail != null ? 5f : 2.4f),beat*1.1f);
            float smoothing = 1f-Mathf.Exp(-10f*dt);
            modelHolder.localRotation = IsBusy ? Quaternion.RotateTowards(modelHolder.localRotation,pose,dt*325f) : pose;
            modelHolder.localScale = Vector3.Lerp(modelHolder.localScale,Vector3.one*(DisplayScale*(1f+feedTime*.08f)),smoothing);
            if (tail != null) tail.localRotation = Quaternion.Euler(0,beat*(17f+effort*7f),0)*tailRest;
            if (swimAnimator != null && swimAnimator.isActiveAndEnabled) swimAnimator.speed = effort;
            if (swimClip != null) swimClip.speed = effort;
            if (pet != null)
            {
                Vector3 follow = (-direction*.69f + new Vector3(0,-.32f+beat*.08f,.18f))*Game.FishViewScale;
                pet.localPosition = Vector3.Lerp(pet.localPosition,follow,1f-Mathf.Exp(-4f*dt));
                pet.localRotation = ModelTools.MotionRotation(direction)*Quaternion.Euler(0,-beat*10f,0);
            }
            feedTime = Mathf.Max(0,feedTime-dt);
            PositionLabel();
        }

        internal void ApplyViewScale()
        {
            modelHolder.localScale = Vector3.one*(DisplayScale*(1f+feedTime*.08f));
            if (pet != null) pet.localScale = Vector3.one*(.29f*Game.FishViewScale);
            MoveTo(transform.position);
            if (!IsBusy) destination = Game.KeepInWater(destination,SwimMargin+.25f);
            PositionLabel();
        }

        private void PositionLabel()
        {
            if (labelRoot == null) return;
            float scale = Game.LabelSizePercent*.01f;
            labelRoot.localScale = Vector3.one*scale;
            float above = Mathf.Min(.34f+DisplayScale*.31f+.25f*scale,Game.surfaceY-.59f-transform.position.y);
            float padding = Mathf.Min(2.2f*scale,(Game.rightEdge-Game.leftEdge)*.5f);
            float x = Mathf.Clamp(transform.position.x,Game.leftEdge+padding,Game.rightEdge-padding)-transform.position.x;
            labelRoot.localPosition = new Vector3(x,above,-1.66f);
        }

        private void LateUpdate()
        {
            if (Game == null || modelRenderers == null || IsEliminated) return;
            // Imported clips can move their skinned bounds independently of the fish root.
            if (transform.position.y < Game.surfaceY - SwimMargin - 1.15f) return;
            float top = float.NegativeInfinity;
            foreach (Renderer renderer in modelRenderers) top = Mathf.Max(top,renderer.bounds.max.y);
            float excess = top - (Game.surfaceY-.30f);
            if (excess > 0f) MoveTo(transform.position + Vector3.down*excess);
        }

        private void CreateLabel()
        {
            labelRoot = new GameObject("Viewer name and level").transform;
            labelRoot.SetParent(transform,false);
            labelRoot.localPosition = new Vector3(0,.78f,-1.66f);
            nameShadow = ModelTools.CreateText("Name shadow",labelRoot,new Color(.015f,.055f,.09f));
            nameShadow.transform.localPosition = new Vector3(.018f,-.024f,.018f);
            nameLabel = ModelTools.CreateText("Viewer name",labelRoot,Color.white);
            statsLabel = ModelTools.CreateText("Viewer level and HP",labelRoot,new Color(.62f,.93f,.95f));
            nameShadow.characterSize = nameLabel.characterSize = .026f;
            statsLabel.characterSize = .020f;
            statsLabel.transform.localPosition = Vector3.down*.30f;
            Transform back = LabelBar("Health track",labelRoot,new Color(.045f,.16f,.21f));
            back.localPosition = new Vector3(0,-.50f,.07f);
            back.localScale = new Vector3(.92f,.045f,1);
            healthFill = LabelBar("Health fill",back,new Color(.34f,.91f,.69f));
            RefreshLabel();
        }

        private static Transform LabelBar(string label, Transform parent, Color color)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bar.name = label;
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(parent,false);
            bar.GetComponent<Renderer>().sharedMaterial = ModelTools.ColorMaterial(color);
            return bar.transform;
        }

        private void RefreshLabel()
        {
            if (nameLabel == null) return;
            nameLabel.text = viewerName;
            nameShadow.text = viewerName;
            nameLabel.color = Comments >= 100 ? new Color(1,.86f,.42f) : Color.white;
            statsLabel.text = "LV " + Level + "  ·  " + Health + " HP";
            float ratio = Mathf.Clamp01((float)Health / Mathf.Max(1,Comments));
            healthFill.localScale = new Vector3(ratio,.68f,1);
            healthFill.localPosition = new Vector3((ratio-1)*.5f,0,-.01f);
        }

        private void SpawnPet()
        {
            pet = new GameObject("Companion fish").transform;
            pet.SetParent(transform,false);
            pet.localPosition = new Vector3(-.65f,-.35f,.18f);
            pet.localScale = Vector3.one*(.29f*Game.FishViewScale);
            ModelTools.CreateFallbackFish(pet,new Color(.46f,.86f,1));
            Game.SpawnSplash(transform.position,new Color(.48f,.94f,1),16);
        }
    }

    public static class ModelTools
    {
        private static readonly Dictionary<Color,Material> ColorMaterials = new Dictionary<Color,Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearMaterials()
        {
            foreach (Material material in ColorMaterials.Values)
                if (material != null) Object.Destroy(material);
            ColorMaterials.Clear();
        }

        internal static Transform FindPart(Transform[] rig, string name)
        {
            foreach (Transform bone in rig)
                if (bone.name.StartsWith(name,System.StringComparison.Ordinal)) return bone;
            return null;
        }

        internal static Quaternion MotionRotation(Vector3 heading, float bank = 0f)
        {
            float yaw = Mathf.Atan2(-heading.z,heading.x)*Mathf.Rad2Deg;
            float horizontal = Mathf.Sqrt(heading.x*heading.x+heading.z*heading.z);
            float pitch = Mathf.Clamp(Mathf.Atan2(heading.y,horizontal)*Mathf.Rad2Deg,-76f,76f);
            return Quaternion.Euler(0,yaw,0)*Quaternion.Euler(0,0,pitch)*
                Quaternion.Euler(bank,0,0);
        }

        public static void Normalize(Transform model, float targetSize, Vector3 nose = default)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (!GetBounds(renderers,out Bounds bounds)) return;
            if (nose.sqrMagnitude > .000001f)
            {
                Vector3 local = model.parent.InverseTransformDirection(nose);
                model.localRotation = Quaternion.Euler(0,Mathf.Atan2(local.z,local.x)*Mathf.Rad2Deg,0)*model.localRotation;
                GetBounds(renderers,out bounds);
            }
            else if (bounds.size.z > bounds.size.x*1.25f)
            {
                model.localRotation = Quaternion.Euler(0,90,0)*model.localRotation;
                GetBounds(renderers,out bounds);
            }
            float largest = Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));
            if (largest < .001f || float.IsNaN(largest)) return;
            model.localScale *= targetSize/largest;
            if (GetBounds(renderers,out bounds))
                model.position += model.parent.position-bounds.center;
        }

        private static bool GetBounds(Renderer[] renderers,out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled) continue;
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
            }
            return found;
        }

        public static Material ColorMaterial(Color color)
        {
            if (ColorMaterials.TryGetValue(color,out Material material) && material != null) return material;
            Shader shader = Resources.Load<Shader>("FishSeaColor");
            material = new Material(shader) { color = color };
            ColorMaterials[color] = material;
            return material;
        }

        public static TextMesh CreateText(string name,Transform parent,Color color)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(parent,false);
            TextMesh text = item.AddComponent<TextMesh>();
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = .018f;
            text.richText = false;
            text.color = color;
            return text;
        }

        public static Transform CreateFallbackFish(Transform root,Color color)
        {
            GameObject body = FishPrimitive(root,"Fish body",PrimitiveType.Sphere,Vector3.zero,new Vector3(1.15f,.58f,.44f),color);
            GameObject tail = FishPrimitive(root,"Tail fin",PrimitiveType.Cube,new Vector3(-.62f,0,0),new Vector3(.37f,.37f,.08f),color);
            tail.transform.localRotation = Quaternion.Euler(0,0,45);
            FishPrimitive(body.transform,"Eye",PrimitiveType.Sphere,new Vector3(.32f,.23f,-.41f),Vector3.one*.23f,new Color(.04f,.08f,.13f));
            FishPrimitive(body.transform,"Eye",PrimitiveType.Sphere,new Vector3(.32f,.23f,.41f),Vector3.one*.23f,new Color(.04f,.08f,.13f));
            return tail.transform;
        }

        private static GameObject FishPrimitive(Transform root,string name,PrimitiveType type,Vector3 at,Vector3 scale,Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(root,false);
            shape.transform.localPosition = at;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = ColorMaterial(color);
            return shape;
        }
    }
}
