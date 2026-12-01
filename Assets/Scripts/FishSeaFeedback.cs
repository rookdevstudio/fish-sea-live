using UnityEngine;

namespace FishSeaLive
{
    public partial class FishSeaGame
    {
        private const float MusicLevel = .42f;
        private static readonly Color Foam = new Color(.78f,.98f,1f,.84f);
        private readonly AudioSource[] effectVoices = new AudioSource[6];
        private AudioSource musicSource;
        private Material dropletMaterial, ringMaterial;
        private Gradient fadeOverLife;
        private AnimationCurve grow, shrink;
        private float nextBiteSound;

        private void SetupFeedback()
        {
            dropletMaterial = environment.CreateParticleMaterial(false);
            ringMaterial = environment.CreateParticleMaterial(true);
            grow = AnimationCurve.EaseInOut(0,.20f,1,1);
            shrink = AnimationCurve.EaseInOut(0,1,1,.28f);
            fadeOverLife = new Gradient();
            fadeOverLife.SetKeys(
                new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(1,0), new GradientAlphaKey(.86f,.40f), new GradientAlphaKey(0,1) });

            if (FindAnyObjectByType<AudioListener>() == null)
                (viewCamera != null ? viewCamera.gameObject : gameObject).AddComponent<AudioListener>();
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.clip = oceanMusic;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.priority = 96;
            musicSource.volume = 0f;
            if (oceanMusic != null) musicSource.Play();

            for (int i = 0; i < effectVoices.Length; i++)
            {
                var voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                effectVoices[i] = voice;
            }
        }

        private void UpdateMusic()
        {
            if (musicSource == null) return;
            float target = musicMuted ? 0f : MusicLevel;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume,target,Time.unscaledDeltaTime*.81f);
        }

        private void SilenceEffects()
        {
            foreach (AudioSource voice in effectVoices)
                if (voice != null) voice.Stop();
        }

        public void PlayEffect(AudioClip clip, float volume, Vector3? origin = null)
        {
            if (clip == null || effectsMuted || paused || effectVoices[0] == null) return;
            AudioSource chosen = effectVoices[0];
            foreach (AudioSource voice in effectVoices)
            {
                if (!voice.isPlaying)
                {
                    chosen = voice;
                    break;
                }
                if (voice.volume < chosen.volume) chosen = voice;
            }
            if (chosen.isPlaying && chosen.volume >= volume) return;
            chosen.Stop();
            chosen.clip = clip;
            chosen.volume = Mathf.Clamp01(volume);
            chosen.pitch = Random.Range(.96f,1.04f);
            chosen.panStereo = origin.HasValue && viewCamera != null ?
                Mathf.Clamp(viewCamera.WorldToViewportPoint(origin.Value).x*2f-1f,-1f,1f)*.47f : 0f;
            chosen.Play();
        }

        internal void FeedFeedback(Vector3 at)
        {
            Transform effect = BeginEffect("Bite bubbles",at,.72f);
            Burst(effect,ringMaterial,new Color(.90f,.98f,1f,.86f),5,new Vector3(.05f,.62f,0),.43f,.55f,.13f);
            Burst(effect,dropletMaterial,new Color(1f,.84f,.35f,.92f),6,new Vector3(0,.28f,0),.71f,.31f,.09f);
            if (Time.unscaledTime < nextBiteSound) return;
            nextBiteSound = Time.unscaledTime+.10f;
            PlayEffect(eatSound,.29f,at);
        }

        private void ClashFeedback(Vector3 at, bool finalHit)
        {
            Transform effect = BeginEffect("Underwater clash",at,.89f);
            Pulse(effect,finalHit ? 1.95f : 1.36f,.67f,.36f, Foam);
            Burst(effect,dropletMaterial,new Color(.48f,.93f,1f,.89f),finalHit ? 24 : 12,
                Vector3.zero,3.3f,.50f,.14f);
            Burst(effect,dropletMaterial,new Color(1f,.75f,.36f,.90f),finalHit ? 12 : 6,
                Vector3.zero,1.75f,.32f,.11f);
            PlayEffect(fightSound,finalHit ? .58f : .41f,at);
        }

        internal void DiveFeedback(Vector3 waterline, Vector3 prey)
        {
            Transform effect = BeginEffect("Kingfisher water splash",waterline,1.04f);
            Pulse(effect,3.05f,.17f,.64f,Foam);
            Burst(effect,dropletMaterial,Foam,30,Vector3.up*3.6f,2.35f,.63f,.16f,.78f);
            SpawnSplash(prey,new Color(.59f,.92f,1f,.76f),12);
            PlayEffect(catchSound,.56f,waterline);
        }

        internal void EvolutionFeedback(Vector3 at, bool gold)
        {
            Color tint = gold ? new Color(1f,.84f,.32f,.92f) : new Color(.52f,.95f,1f,.88f);
            Transform effect = BeginEffect("Evolution glow",at,1.30f);
            Pulse(effect,2.33f,1.32f,.76f,tint);
            Burst(effect,dropletMaterial,tint,37,Vector3.up*.58f,2.0f,1.05f,.15f);
            Burst(effect,ringMaterial,Foam,8,Vector3.up*1.04f,.63f,.96f,.16f);
            PlayEffect(evolveSound,.53f,at);
        }

        public void SpawnSplash(Vector3 at, Color color, int count)
        {
            Transform effect = BeginEffect("Underwater bubbles",at,.89f);
            Burst(effect,ringMaterial,color,Mathf.Clamp(count,0,36),Vector3.up*.68f,.90f,.70f,.17f);
        }

        private Transform BeginEffect(string effectName, Vector3 at, float lifetime)
        {
            var item = new GameObject(effectName);
            item.transform.SetParent(transform,false);
            item.transform.position = at+Vector3.back*.52f;
            TrackEffect(item);
            Destroy(item,lifetime);
            return item.transform;
        }

        private void Burst(Transform parent, Material material, Color color, int count, Vector3 drift,
            float spread, float lifetime, float diameter, float gravity = 0f)
        {
            var particles = AddEmitter(parent,material,color,Mathf.Max(1,count),shrink);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime*.56f,lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(diameter*.36f,diameter);
            main.gravityModifier = gravity;
            particles.Play();
            for (int i = 0; i < count; i++)
            {
                Vector3 variation = Random.insideUnitSphere;
                variation.z *= .4f;
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = variation*.065f,
                    velocity = drift+variation*spread
                },1);
            }
        }

        private void Pulse(Transform parent, float width, float height, float lifetime, Color color)
        {
            var ripple = AddEmitter(parent,ringMaterial,color,1,grow);
            var main = ripple.main;
            main.startLifetime = lifetime;
            main.startSize3D = true;
            main.startSizeX = width;
            main.startSizeY = height;
            main.startSizeZ = 1f;
            ripple.Play();
            ripple.Emit(1);
        }

        private ParticleSystem AddEmitter(Transform parent, Material material, Color color, int capacity, AnimationCurve curve)
        {
            var emitter = new GameObject("Water particles");
            emitter.transform.SetParent(parent,false);
            ParticleSystem particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startSpeed = 0;
            main.startColor = color;
            main.maxParticles = capacity;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,curve);
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            fade.color = fadeOverLife;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return particles;
        }
    }
}
