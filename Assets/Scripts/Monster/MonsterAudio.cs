using UnityEngine;

/// <summary>
/// 3D horror audio controller for the monster + dynamic proximity heartbeat.
/// Supports custom AudioClips in Inspector AND generates dark procedural fallback sounds
/// automatically if no clips are assigned, so the monster is never silent.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MonsterAudio : MonoBehaviour
{
    [Header("Звуки монстра (необязательно — если пусто, синтезируются автоматически)")]
    public AudioClip[] footstepClips;
    public AudioClip[] growlClips;
    public AudioClip rageClip;
    public AudioClip attackClip;
    public AudioClip heartbeatClip;

    [Header("Настройки 3D-звука")]
    public float minAudioDistance = 2.5f;
    public float maxAudioDistance = 28f;
    public float walkStepInterval = 0.58f;
    public float runStepInterval = 0.30f;
    public float growlIntervalMin = 5f;
    public float growlIntervalMax = 11f;

    [Header("Сердцебиение игрока рядом с монстром")]
    public bool enableProximityHeartbeat = true;
    public float heartbeatMaxDistance = 16f;
    public float heartbeatMaxVolume = 0.55f;

    private AudioSource spatialSource;
    private AudioSource heartbeatSource;

    private AudioClip fallbackFootstep;
    private AudioClip fallbackGrowl;
    private AudioClip fallbackRage;
    private AudioClip fallbackAttack;
    private AudioClip fallbackHeartbeat;

    private float stepTimer;
    private float growlTimer;
    private float heartbeatTimer;

    private void Awake()
    {
        spatialSource = GetComponent<AudioSource>();
        spatialSource.spatialBlend = 1f;
        spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialSource.minDistance = minAudioDistance;
        spatialSource.maxDistance = maxAudioDistance;
        spatialSource.playOnAwake = false;

        if (enableProximityHeartbeat)
        {
            GameObject hbObj = new GameObject("MonsterHeartbeat2D");
            hbObj.transform.SetParent(transform, false);
            heartbeatSource = hbObj.AddComponent<AudioSource>();
            heartbeatSource.spatialBlend = 0f;
            heartbeatSource.playOnAwake = false;
        }

        BuildProceduralFallbacks();
        growlTimer = Random.Range(growlIntervalMin, growlIntervalMax);
    }

    public void UpdateMovementAudio(float speed, MonsterState state, Transform player)
    {
        // Footsteps synced to actual movement speed
        if (speed > 0.25f)
        {
            float interval = speed > 3.5f ? runStepInterval : walkStepInterval;
            stepTimer += Time.deltaTime;
            if (stepTimer >= interval)
            {
                stepTimer = 0f;
                PlayFootstep(speed > 3.5f ? 0.9f : 0.55f);
            }
        }
        else
        {
            stepTimer = 0f;
        }

        // Ambient creepy growls
        growlTimer -= Time.deltaTime;
        if (growlTimer <= 0f)
        {
            growlTimer = state == MonsterState.Chase
                ? Random.Range(2.5f, 4.5f)
                : Random.Range(growlIntervalMin, growlIntervalMax);
            PlayGrowl();
        }

        // Tension heartbeat when close to player
        if (enableProximityHeartbeat && heartbeatSource != null && player != null)
        {
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist < heartbeatMaxDistance)
            {
                float tension = 1f - Mathf.Clamp01(dist / heartbeatMaxDistance);
                float interval = Mathf.Lerp(1.05f, 0.34f, tension);
                heartbeatTimer += Time.deltaTime;
                if (heartbeatTimer >= interval)
                {
                    heartbeatTimer = 0f;
                    AudioClip clip = heartbeatClip != null ? heartbeatClip : fallbackHeartbeat;
                    if (clip != null)
                    {
                        heartbeatSource.pitch = Mathf.Lerp(0.9f, 1.25f, tension);
                        heartbeatSource.PlayOneShot(clip, tension * heartbeatMaxVolume);
                    }
                }
            }
            else
            {
                heartbeatTimer = 0f;
            }
        }
    }

    public void PlayFootstep(float volume = 0.7f)
    {
        AudioClip clip = PickClip(footstepClips, fallbackFootstep);
        if (clip == null) return;
        spatialSource.pitch = Random.Range(0.82f, 1.12f);
        spatialSource.PlayOneShot(clip, volume);
    }

    public void PlayGrowl()
    {
        AudioClip clip = PickClip(growlClips, fallbackGrowl);
        if (clip == null) return;
        spatialSource.pitch = Random.Range(0.75f, 1.0f);
        spatialSource.PlayOneShot(clip, 0.65f);
    }

    public void PlayRage()
    {
        AudioClip clip = rageClip != null ? rageClip : fallbackRage;
        if (clip == null) return;
        spatialSource.pitch = Random.Range(0.92f, 1.05f);
        spatialSource.PlayOneShot(clip, 1.0f);
    }

    public void PlayAttack()
    {
        AudioClip clip = attackClip != null ? attackClip : fallbackAttack;
        if (clip == null) return;
        spatialSource.pitch = Random.Range(0.95f, 1.12f);
        spatialSource.PlayOneShot(clip, 1.0f);
    }

    private AudioClip PickClip(AudioClip[] clips, AudioClip fallback)
    {
        if (clips != null && clips.Length > 0)
        {
            AudioClip chosen = clips[Random.Range(0, clips.Length)];
            if (chosen != null) return chosen;
        }
        return fallback;
    }

    // ---------- PROCEDURAL HORROR FALLBACK AUDIO ----------
    private void BuildProceduralFallbacks()
    {
        if (footstepClips == null || footstepClips.Length == 0)
            fallbackFootstep = CreateThudClip("Proc_MonsterStep", 0.16f, 68f, 0.85f);
        if (growlClips == null || growlClips.Length == 0)
            fallbackGrowl = CreateGrowlClip("Proc_MonsterGrowl", 0.95f, 58f, 0.5f);
        if (rageClip == null)
            fallbackRage = CreateRoarClip("Proc_MonsterRage", 1.15f, 145f, 0.9f);
        if (attackClip == null)
            fallbackAttack = CreateRoarClip("Proc_MonsterAttack", 0.55f, 220f, 1.0f);
        if (heartbeatClip == null && enableProximityHeartbeat)
            fallbackHeartbeat = CreateHeartbeatClip("Proc_Heartbeat");
    }

    private static AudioClip CreateThudClip(string clipName, float duration, float baseFreq, float gain)
    {
        const int sampleRate = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(duration * sampleRate));
        float[] data = new float[samples];
        System.Random rng = new System.Random(clipName.GetHashCode());

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 22f);
            float freq = Mathf.Lerp(baseFreq * 1.4f, baseFreq * 0.45f, t / duration);
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t);
            float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.25f;
            data[i] = Mathf.Clamp((tone + noise) * env * gain, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateGrowlClip(string clipName, float duration, float baseFreq, float gain)
    {
        const int sampleRate = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(duration * sampleRate));
        float[] data = new float[samples];
        System.Random rng = new System.Random(clipName.GetHashCode());

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float norm = t / duration;
            float env = Mathf.Sin(norm * Mathf.PI);
            float flutter = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 19f * t);
            float wave = Mathf.Sin(2f * Mathf.PI * baseFreq * t)
                       + 0.45f * Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.52f) * t);
            float grit = ((float)rng.NextDouble() * 2f - 1f) * 0.3f;
            data[i] = Mathf.Clamp((wave * 0.6f + grit) * flutter * env * gain, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateRoarClip(string clipName, float duration, float startFreq, float gain)
    {
        const int sampleRate = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(duration * sampleRate));
        float[] data = new float[samples];
        System.Random rng = new System.Random(clipName.GetHashCode());

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float norm = t / duration;
            float env = Mathf.Clamp01(norm * 10f) * Mathf.Exp(-norm * 2.4f);
            float freq = Mathf.Lerp(startFreq, startFreq * 0.42f, norm);
            float raw = Mathf.Sin(2f * Mathf.PI * freq * t)
                      + 0.65f * Mathf.Sin(2f * Mathf.PI * (freq * 1.37f) * t)
                      + ((float)rng.NextDouble() * 2f - 1f) * 0.55f;
            float distorted = (float)System.Math.Tanh(raw * 2.2f);
            data[i] = Mathf.Clamp(distorted * env * gain, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateHeartbeatClip(string clipName)
    {
        const int sampleRate = 22050;
        float duration = 0.32f;
        int samples = Mathf.RoundToInt(duration * sampleRate);
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float beat1 = Mathf.Exp(-Mathf.Pow((t - 0.045f) / 0.025f, 2f)) * Mathf.Sin(2f * Mathf.PI * 52f * t);
            float beat2 = Mathf.Exp(-Mathf.Pow((t - 0.165f) / 0.028f, 2f)) * Mathf.Sin(2f * Mathf.PI * 44f * t) * 0.72f;
            data[i] = Mathf.Clamp((beat1 + beat2) * 0.95f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
