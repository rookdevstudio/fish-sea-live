using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishSeaLive
{
    public class FishSeaWorld : MonoBehaviour
    {
        private readonly List<Transform> kelp = new List<Transform>();
        private readonly List<Material> materials = new List<Material>();
        private FishSeaGame game;
        private Material ocean;
        private Mesh ribbon;
        private Camera sceneCamera;
        private float zoomVelocity;
        private FishSeaShoals shoals;

        public void Initialize(FishSeaGame owner, Camera camera)
        {
            game = owner;
            sceneCamera = camera;
            GameObject backdrop = CreatePrimitive("Animated sky and ocean", PrimitiveType.Quad, null,
                new Vector3(0f, 0f, 12f), new Vector3(220f, 130f, 1f));
            ocean = new Material(Resources.Load<Shader>("FishSeaOcean"));
            materials.Add(ocean);
            backdrop.GetComponent<Renderer>().sharedMaterial = ocean;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) ocean.EnableKeyword("FISHSEA_LINEAR");
            ocean.SetFloat("_Surface", game.surfaceY);
            ocean.SetFloat("_Bottom", game.bottomY);

            BuildReef();
            shoals = gameObject.AddComponent<FishSeaShoals>();
            shoals.Initialize(game);
            ResizeShoals(game.FishViewScale);
            if (game.kingfisherModel != null)
            {
                var bird = new GameObject("Distant kingfisher");
                bird.transform.SetParent(transform, false);
                bird.AddComponent<KingfisherAgent>().ConfigureScenic(game);
            }
            Material bubbleMaterial = CreateParticleMaterial(true);
            for (int i = 0; i < 6; i++) CreateBubblePlume(-14f + 5.55f*i, i, bubbleMaterial);
            CreateDrift();
            UpdateCamera(true);
        }

        internal void ResizeShoals(float scale)
        {
            if (shoals != null) shoals.SetSize(scale);
        }

        internal Material CreateParticleMaterial(bool bubbles)
        {
            Material material = new Material(Resources.Load<Shader>("FishSeaParticles"));
            material.SetFloat("_Ring", bubbles ? 1f : 0f);
            materials.Add(material);
            return material;
        }

        private void BuildReef()
        {
            var dark = ReefMaterial(new Color(.095f,.22f,.30f));
            var blue = ReefMaterial(new Color(.17f,.32f,.40f));
            var kelpDark = ReefMaterial(new Color(.08f,.35f,.28f));
            var kelpLight = ReefMaterial(new Color(.23f,.54f,.37f));
            var coral = ReefMaterial(new Color(.62f,.29f,.30f));
            var coralTips = ReefMaterial(new Color(.76f,.42f,.29f));
            var sand = ReefMaterial(new Color(.38f,.43f,.37f));
            ribbon = CreateFrondMesh();
            var random = new System.Random(706);
            for (int i = 0; i < 23; i++)
            {
                float x = -18f + 1.65f * i;
                float y = game.bottomY - .5f + .30f * Mathf.Sin(x*.22f + .8f);
                float size = .5f + (float)random.NextDouble() * .87f;
                GameObject stone = CreatePrimitive("Seabed stone", PrimitiveType.Sphere, i%3 == 0 ? sand : i%3 == 1 ? blue : dark,
                    new Vector3(x,y,6.3f + i%3*.24f), new Vector3(size*1.63f,size*.63f,size));
                stone.transform.localRotation = Quaternion.Euler(0, i*37, i%2 == 0 ? -13 : 17);
                if (i%3 == 0) CreateKelp(new Vector3(x,y+.04f,5.4f), size, kelpDark, kelpLight);
                if (i%4 == 1) CreateCoral(new Vector3(x-.29f,y+.07f,5.15f), size, i%8 == 1 ? coral : coralTips);
            }
        }

        private Material ReefMaterial(Color color)
        {
            Material material = new Material(Shader.Find("Standard")) { color = color };
            material.SetFloat("_Glossiness", .10f);
            materials.Add(material);
            return material;
        }

        private GameObject CreatePrimitive(string objectName, PrimitiveType type, Material material, Vector3 position, Vector3 scale)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = objectName;
            Destroy(item.GetComponent<Collider>());
            item.transform.SetParent(transform, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            if (material != null) item.GetComponent<Renderer>().sharedMaterial = material;
            return item;
        }

        private void CreateKelp(Vector3 position, float size, Material dark, Material light)
        {
            for (int i = 0; i < 4; i++)
            {
                var leaf = new GameObject("Kelp blade");
                leaf.transform.SetParent(transform, false);
                leaf.transform.localPosition = position + Vector3.right*(i-1.5f)*.19f;
                leaf.transform.localScale = new Vector3(size*(.85f+i*.15f), size*(1.34f-i*.1f), 1f);
                leaf.AddComponent<MeshFilter>().sharedMesh = ribbon;
                leaf.AddComponent<MeshRenderer>().sharedMaterial = i%2 == 0 ? dark : light;
                kelp.Add(leaf.transform);
            }
        }

        private void CreateCoral(Vector3 position, float size, Material coral)
        {
            for (int i = -2; i <= 2; i++)
            {
                float height = (.59f - Mathf.Abs(i)*.10f)*size;
                GameObject branch = CreatePrimitive("Coral branch", PrimitiveType.Capsule, coral,
                    position + new Vector3(i*.16f*size,height*.44f,0),new Vector3(.10f*size,height*.55f,.13f*size));
                branch.transform.localRotation = Quaternion.Euler(0,0,-i*23f);
            }
        }

        private static Mesh CreateFrondMesh()
        {
            const int steps = 11;
            Vector3[] vertices = new Vector3[steps*2];
            int[] triangles = new int[(steps-1)*12];
            for (int i = 0; i < steps; i++)
            {
                float h = i/(steps-1f);
                float center = Mathf.Sin(h*6f)*h*.17f;
                float halfWidth = Mathf.Sin(h*Mathf.PI)*(.09f+Mathf.Sin(h*22f)*.027f) + .005f;
                vertices[i*2] = new Vector3(center-halfWidth,h,0);
                vertices[i*2+1] = new Vector3(center+halfWidth,h,.027f*Mathf.Sin(h*8));
                if (i == steps-1) continue;
                int a = i*2;
                int j = i*12;
                triangles[j]=a; triangles[j+1]=a+2; triangles[j+2]=a+1;
                triangles[j+3]=a+1; triangles[j+4]=a+2; triangles[j+5]=a+3;
                triangles[j+6]=a+1; triangles[j+7]=a+2; triangles[j+8]=a;
                triangles[j+9]=a+3; triangles[j+10]=a+2; triangles[j+11]=a+1;
            }
            // Blade fronts are lit from the same direction as the fish.
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.back;
            return new Mesh { name = "Kelp blade", vertices = vertices, normals = normals, triangles = triangles };
        }

        private ParticleSystem CreateEmitter(string objectName, Vector3 at, Material material)
        {
            GameObject emitter = new GameObject(objectName);
            emitter.transform.SetParent(transform, false);
            emitter.transform.position = at;
            ParticleSystem particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;

            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .17f),
                    new GradientAlphaKey(.8f, .76f), new GradientAlphaKey(0, 1) });
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;
            return particles;
        }

        private void CreateBubblePlume(float x, int index, Material material)
        {
            ParticleSystem plume = CreateEmitter("Rising bubbles", new Vector3(x,game.bottomY-.13f,4.1f-index%2*4.8f),material);
            plume.transform.rotation = Quaternion.Euler(-90,0,0);
            var main = plume.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.8f,8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.62f,1.04f);
            main.startSize = new ParticleSystem.MinMaxCurve(.055f,.19f);
            main.startColor = new Color(.67f,.93f,1f,.74f);
            main.maxParticles = 32;
            var shape = plume.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.70f,.34f,.18f);
            var emission = plume.emission;
            emission.rateOverTime = 2.8f;
            var noise = plume.noise;
            noise.enabled = true;
            noise.strength = .32f;
            noise.frequency = .53f;
            plume.Simulate(8.5f, true, true);
            plume.Play();
        }

        private void CreateDrift()
        {
            ParticleSystem drift = CreateEmitter("Suspended plankton", new Vector3(0,(game.surfaceY+game.bottomY)*.5f,2.6f),CreateParticleMaterial(false));
            var main = drift.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f,14f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.025f,.097f);
            main.startColor = new Color(.56f,.86f,.89f,.29f);
            main.maxParticles = 110;
            var shape = drift.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f,game.surfaceY-game.bottomY-1.15f,3f);
            var emission = drift.emission;
            emission.rateOverTime = 9;
            var velocity = drift.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(.14f,.32f);
            velocity.y = new ParticleSystem.MinMaxCurve(-.06f,.085f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f,0f);
            drift.Simulate(14f,true,true);
            drift.Play();
        }

        private void Update()
        {
            if (game == null) return;
            float t = Time.time;
            ocean.SetFloat("_Clock",t);
            for (int i = 0; i < kelp.Count; i++)
                kelp[i].localRotation = Quaternion.Euler(0, 0, (i%4-1.5f)*8f + Mathf.Sin(t*1.15f + i*.37f)*8.5f);
            UpdateCamera();
        }

        private void UpdateCamera(bool immediate = false)
        {
            if (sceneCamera == null) return;
            float fit = Mathf.Max(9f,16f/Mathf.Max(.6f,sceneCamera.aspect));
            float target = fit*100f/game.CameraZoomPercent;
            sceneCamera.orthographicSize = immediate ? target :
                Mathf.SmoothDamp(sceneCamera.orthographicSize,target,ref zoomVelocity,.13f,
                    Mathf.Infinity,Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            foreach (Material material in materials) Destroy(material);
            if (ribbon != null) Destroy(ribbon);
        }
    }
}
