using UnityEngine;
using UnityEngine.SceneManagement;

public class GameAudioManager : MonoBehaviour
{
    public static GameAudioManager Instance { get; private set; }

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float ambientVolume = 0.18f;
    [Range(0f, 1f)] public float sfxVolume = 0.55f;

    [Header("Optional Custom Clips (Auto-synthesized if left empty)")]
    public AudioClip customNightAmbience;
    public AudioClip customPistolShot;
    public AudioClip customShotgunShot;
    public AudioClip customRifleShot;
    public AudioClip customSniperShot;
    public AudioClip customEmptyClick;
    public AudioClip customReloadStart;
    public AudioClip customReloadComplete;
    public AudioClip customPurchaseSuccess;
    public AudioClip customPurchaseDenied;
    public AudioClip customMysteryBoxTick;

    // Cached synthesized clips across scene reloads so we only generate PCM once
    private static AudioClip s_nightAmbience;
    private static AudioClip s_pistolShot;
    private static AudioClip s_shotgunShot;
    private static AudioClip s_rifleShot;
    private static AudioClip s_sniperShot;
    private static AudioClip s_emptyClick;
    private static AudioClip s_reloadStart;
    private static AudioClip s_reloadComplete;
    private static AudioClip s_purchaseSuccess;
    private static AudioClip s_purchaseDenied;
    private static AudioClip s_boxTick;

    private AudioSource ambientSource;
    private AudioSource[] sfxPool;
    private int nextSfxIndex = 0;
    private float lastEmptyClickTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindFirstObjectByType<WaveManager>() == null && FindFirstObjectByType<PlayerHealth>() == null)
        {
            return;
        }

        if (FindFirstObjectByType<GameAudioManager>() != null)
        {
            return;
        }

        GameObject audioObj = new GameObject("GameAudioManager");
        SceneManager.MoveGameObjectToScene(audioObj, scene);
        audioObj.AddComponent<GameAudioManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureAudioListenerExists();
        EnsureClipsGenerated();
        SetupAudioSources();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void EnsureAudioListenerExists()
    {
        if (FindFirstObjectByType<AudioListener>() != null) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.gameObject.AddComponent<AudioListener>();
        }
        else
        {
            gameObject.AddComponent<AudioListener>();
        }
    }

    private void SetupAudioSources()
    {
        ambientSource = gameObject.AddComponent<AudioSource>();
        ambientSource.playOnAwake = false;
        ambientSource.loop = true;
        ambientSource.spatialBlend = 0f;
        ambientSource.volume = ambientVolume;
        ambientSource.clip = customNightAmbience != null ? customNightAmbience : s_nightAmbience;
        ambientSource.Play();

        sfxPool = new AudioSource[5];
        for (int i = 0; i < sfxPool.Length; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            sfxPool[i] = src;
        }
    }

    public void PlayWeaponShot(WeaponData.WeaponType type)
    {
        switch (type)
        {
            case WeaponData.WeaponType.Shotgun:
                PlaySFX(customShotgunShot != null ? customShotgunShot : s_shotgunShot, 0.90f, 0.94f, 1.05f);
                break;
            case WeaponData.WeaponType.Sniper:
                PlaySFX(customSniperShot != null ? customSniperShot : s_sniperShot, 0.92f, 0.96f, 1.03f);
                break;
            case WeaponData.WeaponType.Automatic:
            case WeaponData.WeaponType.SMG:
            case WeaponData.WeaponType.Burst:
                PlaySFX(customRifleShot != null ? customRifleShot : s_rifleShot, 0.68f, 0.95f, 1.06f);
                break;
            default:
                PlaySFX(customPistolShot != null ? customPistolShot : s_pistolShot, 0.78f, 0.95f, 1.06f);
                break;
        }
    }

    public void PlayEmptyClick()
    {
        if (Time.unscaledTime - lastEmptyClickTime < 0.20f) return;
        lastEmptyClickTime = Time.unscaledTime;
        PlaySFX(customEmptyClick != null ? customEmptyClick : s_emptyClick, 0.75f, 0.96f, 1.04f);
    }

    public void PlayReloadStart()
    {
        PlaySFX(customReloadStart != null ? customReloadStart : s_reloadStart, 0.72f, 0.98f, 1.02f);
    }

    public void PlayReloadComplete()
    {
        PlaySFX(customReloadComplete != null ? customReloadComplete : s_reloadComplete, 0.80f, 0.98f, 1.03f);
    }

    public void PlayPurchaseSuccess()
    {
        PlaySFX(customPurchaseSuccess != null ? customPurchaseSuccess : s_purchaseSuccess, 0.88f, 1.0f, 1.0f);
    }

    public void PlayPurchaseDenied()
    {
        PlaySFX(customPurchaseDenied != null ? customPurchaseDenied : s_purchaseDenied, 0.68f, 0.98f, 1.02f);
    }

    public void PlayBoxTick()
    {
        PlaySFX(customMysteryBoxTick != null ? customMysteryBoxTick : s_boxTick, 0.45f, 0.92f, 1.12f);
    }

    private void PlaySFX(AudioClip clip, float relVolume, float minPitch, float maxPitch)
    {
        if (clip == null || sfxPool == null || sfxPool.Length == 0) return;

        AudioSource src = sfxPool[nextSfxIndex];
        nextSfxIndex = (nextSfxIndex + 1) % sfxPool.Length;

        src.pitch = Random.Range(minPitch, maxPitch);
        src.volume = sfxVolume * relVolume;
        src.clip = clip;
        src.Play();
    }

    private static void EnsureClipsGenerated()
    {
        if (s_nightAmbience != null) return;

        const int rate = 22050;
        s_nightAmbience = GenerateNightWindAndCrickets(rate, 8.0f);
        s_pistolShot = GenerateGunshot(rate, 0.15f, 210f, 58f, 0.65f, 22f);
        s_rifleShot = GenerateGunshot(rate, 0.13f, 250f, 65f, 0.72f, 26f);
        s_shotgunShot = GenerateGunshot(rate, 0.28f, 125f, 36f, 0.92f, 12f);
        s_sniperShot = GenerateGunshot(rate, 0.26f, 310f, 44f, 0.85f, 14f);
        s_emptyClick = GenerateEmptyClick(rate);
        s_reloadStart = GenerateMechanicalClack(rate, 520f, 360f);
        s_reloadComplete = GenerateMechanicalClack(rate, 410f, 780f);
        s_purchaseSuccess = GeneratePurchaseChime(rate);
        s_purchaseDenied = GenerateDeniedBuzz(rate);
        s_boxTick = GenerateBoxTick(rate);
    }

    private static AudioClip GenerateNightWindAndCrickets(int sampleRate, float duration)
    {
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];
        System.Random rng = new System.Random(1987);

        float lp1 = 0f;
        float lp2 = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float norm = (float)i / samples;

            // Soft low-passed night breeze with seamless periodic swell (exact integer cycles)
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += 0.045f * (white - lp1);
            lp2 += 0.030f * (lp1 - lp2);

            float windSwell = 0.62f + 0.28f * Mathf.Sin(norm * Mathf.PI * 2f) + 0.10f * Mathf.Sin(norm * Mathf.PI * 4f);
            float sample = lp2 * windSwell * 0.85f;

            // Gentle distant cricket trills at two quiet intervals in the 8s loop
            sample += EvalCricketBout(t, 1.4f, 0.55f) + EvalCricketBout(t, 5.1f, 0.65f);

            // Crossfade very ends for a 100% click-free loop boundary
            float edgeFade = 1f;
            int fadeSamples = sampleRate / 10;
            if (i < fadeSamples) edgeFade = (float)i / fadeSamples;
            else if (i > samples - fadeSamples) edgeFade = (float)(samples - i) / fadeSamples;

            data[i] = Mathf.Clamp(sample * edgeFade + lp2 * (1f - edgeFade) * 0.45f, -0.9f, 0.9f);
        }

        AudioClip clip = AudioClip.Create("SynthesizedNightAmbience", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float EvalCricketBout(float t, float startTime, float length)
    {
        float local = t - startTime;
        if (local < 0f || local > length) return 0f;

        float window = Mathf.Sin((local / length) * Mathf.PI);
        float pulse = Mathf.Max(0f, Mathf.Sin(local * Mathf.PI * 2f * 26f));
        float carrier = Mathf.Sin(local * Mathf.PI * 2f * 4150f);
        return carrier * pulse * window * 0.038f;
    }

    private static AudioClip GenerateGunshot(int sampleRate, float duration, float startFreq, float endFreq, float noiseMix, float decaySpeed)
    {
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];
        System.Random rng = new System.Random((int)(startFreq * 100));

        float phase = 0f;
        float filteredNoise = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * decaySpeed);
            float attack = Mathf.Min(1f, i / (sampleRate * 0.0018f));

            float freq = Mathf.Lerp(endFreq, startFreq, Mathf.Exp(-t * 32f));
            phase += (freq / sampleRate) * Mathf.PI * 2f;
            float punch = Mathf.Sin(phase) * Mathf.Exp(-t * (decaySpeed * 1.35f));

            float rawNoise = (float)(rng.NextDouble() * 2.0 - 1.0);
            filteredNoise += 0.38f * (rawNoise - filteredNoise);

            float mixed = (punch * (1f - noiseMix * 0.45f) + filteredNoise * noiseMix) * env * attack;
            data[i] = Mathf.Clamp(mixed * 0.95f, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create($"SynthShot_{startFreq}", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip GenerateEmptyClick(int sampleRate)
    {
        int samples = Mathf.RoundToInt(sampleRate * 0.045f);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 115f);
            float metallic = Mathf.Sin(t * Mathf.PI * 2f * 1920f) * 0.65f + Mathf.Sin(t * Mathf.PI * 2f * 760f) * 0.35f;
            data[i] = metallic * env * 0.8f;
        }
        AudioClip clip = AudioClip.Create("SynthEmptyClick", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip GenerateMechanicalClack(int sampleRate, float freqA, float freqB)
    {
        int samples = Mathf.RoundToInt(sampleRate * 0.14f);
        float[] data = new float[samples];
        System.Random rng = new System.Random((int)freqA);

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float hit1 = t < 0.055f ? Mathf.Exp(-t * 68f) * (Mathf.Sin(t * Mathf.PI * 2f * freqA) + 0.35f * (float)(rng.NextDouble() * 2 - 1)) : 0f;
            float t2 = t - 0.065f;
            float hit2 = t2 >= 0f ? Mathf.Exp(-t2 * 62f) * (Mathf.Sin(t2 * Mathf.PI * 2f * freqB) + 0.30f * (float)(rng.NextDouble() * 2 - 1)) : 0f;
            data[i] = Mathf.Clamp((hit1 + hit2) * 0.65f, -0.9f, 0.9f);
        }
        AudioClip clip = AudioClip.Create($"SynthReload_{freqA}", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip GeneratePurchaseChime(int sampleRate)
    {
        // Retro vending coin clink + ascending major triad (C5 - E5 - G5)
        int samples = Mathf.RoundToInt(sampleRate * 0.42f);
        float[] data = new float[samples];
        float[] notes = { 523.25f, 659.25f, 783.99f };
        float[] starts = { 0.0f, 0.085f, 0.17f };

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - starts[n];
                if (nt >= 0f)
                {
                    float env = Mathf.Exp(-nt * 11f) * Mathf.Min(1f, nt / 0.004f);
                    sum += (Mathf.Sin(nt * Mathf.PI * 2f * notes[n]) + 0.25f * Mathf.Sin(nt * Mathf.PI * 4f * notes[n])) * env * 0.36f;
                }
            }
            data[i] = Mathf.Clamp(sum, -0.9f, 0.9f);
        }
        AudioClip clip = AudioClip.Create("SynthPurchaseChime", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip GenerateDeniedBuzz(int sampleRate)
    {
        int samples = Mathf.RoundToInt(sampleRate * 0.20f);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float freq = t < 0.095f ? 165f : 128f;
            float localT = t < 0.095f ? t : (t - 0.095f);
            float env = Mathf.Exp(-localT * 18f);
            float wave = Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * freq)) * 0.32f + Mathf.Sin(t * Mathf.PI * 2f * freq) * 0.45f;
            data[i] = Mathf.Clamp(wave * env * 0.55f, -0.8f, 0.8f);
        }
        AudioClip clip = AudioClip.Create("SynthDeniedBuzz", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip GenerateBoxTick(int sampleRate)
    {
        int samples = Mathf.RoundToInt(sampleRate * 0.025f);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            data[i] = Mathf.Sin(t * Mathf.PI * 2f * 1080f) * Mathf.Exp(-t * 160f) * 0.65f;
        }
        AudioClip clip = AudioClip.Create("SynthBoxTick", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
