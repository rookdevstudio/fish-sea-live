using UnityEngine;
using UnityEngine.Rendering;

namespace FishSeaLive
{
    internal sealed class FishSeaShoals : MonoBehaviour
    {
        private sealed class School
        {
            internal Transform[] fish;
            internal Material material;
            internal float phase, pace, height, depth, size;
        }

        private readonly School[] schools = new School[3];
        private static readonly int SwimClock = Shader.PropertyToID("_SwimClock");
        private Mesh mesh;
        private float center, width, clock;

        internal void Initialize(FishSeaGame game)
        {
            center = (game.leftEdge + game.rightEdge)*.5f;
            width = (game.rightEdge - game.leftEdge)*.43f;
            mesh = CreateFishMesh();
            CreateSchool(0, 7, -.63f, .145f, Mathf.Lerp(game.bottomY, game.surfaceY, .77f), 5.6f, .77f,
                new Color(.035f,.26f,.36f,.75f));
            CreateSchool(1, 6, 2.72f, .112f, Mathf.Lerp(game.bottomY, game.surfaceY, .49f), 7.55f, .86f,
                new Color(.10f,.48f,.55f,.66f));
            CreateSchool(2, 5, 4.04f, .126f, Mathf.Lerp(game.bottomY, game.surfaceY, .24f), 6.45f, .72f,
                new Color(.20f,.49f,.57f,.64f));
            UpdateSchools();
        }

        private void CreateSchool(int index, int count, float phase, float pace, float height, float depth,
            float size, Color tint)
        {
            var material = new Material(Resources.Load<Shader>("FishSeaShoal"))
            {
                color = tint,
                enableInstancing = true
            };
            var school = new School
            {
                fish = new Transform[count], material = material,
                phase = phase, pace = pace, height = height, depth = depth, size = size
            };
            schools[index] = school;

            for (int i = 0; i < count; i++)
            {
                var fish = new GameObject("Background fish");
                fish.transform.SetParent(transform, false);
                fish.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = fish.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                school.fish[i] = fish.transform;
            }
        }

        internal void SetSize(float scale)
        {
            foreach (School school in schools)
                for (int i = 0; i < school.fish.Length; i++)
                    school.fish[i].localScale = Vector3.one*(school.size*(.83f+i%4*.10f)*scale);
        }

        private void Update()
        {
            if (mesh == null || schools[0] == null || Time.deltaTime <= 0f) return;
            clock += Time.deltaTime;
            UpdateSchools();
        }

        private void UpdateSchools()
        {
            foreach (School school in schools)
            {
                school.material.SetFloat(SwimClock, clock);
                for (int i = 0; i < school.fish.Length; i++)
                {
                    // Each fish follows a slightly different path around the same horizontal loop.
                    float phase = clock*school.pace + school.phase + (i-(school.fish.Length-1)*.5f)*.067f;
                    float across = Mathf.Sin(phase);
                    float direction = Mathf.Cos(phase);
                    float ripple = phase*3f + i*.69f;
                    float row = (i%3-1)*.37f + i*.035f;
                    float x = center + (width + i%3*.31f)*across;
                    float y = school.height + row + Mathf.Sin(ripple)*.30f;
                    float z = school.depth - direction*1.38f + i%3*.21f;
                    var forward = new Vector3(direction*(width+i%3*.31f),Mathf.Cos(ripple)*.90f,across*1.38f);
                    float bank = 15f*across*across;
                    school.fish[i].SetLocalPositionAndRotation(new Vector3(x,y,z),
                        ModelTools.MotionRotation(forward,bank));
                }
            }
        }

        private static Mesh CreateFishMesh()
        {
            var mesh = new Mesh
            {
                name = "Background fish",
                vertices = new[]
                {
                    new Vector3(.05f, .015f, 0), new Vector3(.49f, -.015f, 0),
                    new Vector3(.31f, .15f, 0), new Vector3(.06f, .18f, 0),
                    new Vector3(-.17f, .12f, 0), new Vector3(-.36f, .045f, 0),
                    new Vector3(-.36f, -.045f, 0), new Vector3(-.15f, -.125f, 0),
                    new Vector3(.13f, -.145f, 0), new Vector3(.35f, -.095f, 0),
                    new Vector3(-.62f, .19f, 0), new Vector3(-.54f, 0, 0),
                    new Vector3(-.63f, -.175f, 0), new Vector3(-.12f, .27f, 0),
                    new Vector3(-.18f, -.22f, 0)
                },
                triangles = new[]
                {
                    0,1,2, 0,2,3, 0,3,4, 0,4,5, 0,5,6, 0,6,7, 0,7,8, 0,8,9, 0,9,1,
                    5,10,11, 5,11,6, 6,11,12, 3,13,4, 7,14,8
                }
            };
            float[] tones = { 1.08f,.94f,.82f,.76f,.75f,.87f,.95f,1.02f,1.13f,1.09f,.73f,.90f,.86f,.65f,.85f };
            var colors = new Color[tones.Length];
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(tones[i],tones[i],tones[i],1);
            mesh.colors = colors;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1.4f,.64f,.55f));
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (School school in schools)
                if (school != null) Destroy(school.material);
            if (mesh != null) Destroy(mesh);
        }
    }
}
