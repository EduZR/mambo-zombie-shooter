using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;

public class GameMenuController : MonoBehaviour
{
    public enum MenuState
    {
        StartMenu,
        Playing,
        Paused,
        GameOver
    }

    public static GameMenuController Instance { get; private set; }

    // Blocks gameplay inputs while a menu is open AND for a brief grace window after closing
    public static bool IsInputBlocked =>
        Instance != null && (Instance.currentState != MenuState.Playing || Time.unscaledTime < Instance.inputUnblockTime);

    private static bool skipStartMenuOnNextLoad = false;

    private const string BestRoundKey = "Mambo_BestRound";
    private const string BestKillsKey = "Mambo_BestKills";

    private MenuState currentState = MenuState.Playing;
    private float inputUnblockTime = 0f;
    private TMP_FontAsset sharedFont;

    // Root overlay references
    private Canvas menuCanvas;
    private CanvasGroup backdropGroup;
    private Image backdropImage;
    private Image vignetteImage;
    private RectTransform particleContainer;
    private GameObject hudPauseBtnObj;

    // Synthwave title backdrop (start menu only)
    private RectTransform synthScene;
    private RectTransform sunRect;
    private Image sunGlow;
    private RectTransform gridLineContainer;
    private readonly List<Image> gridLines = new List<Image>();

    // Panels
    private RectTransform startPanel;
    private CanvasGroup startGroup;
    private RectTransform titleBadgeRect;
    private TextMeshProUGUI startRecordText;
    private GameObject controlsHintBox;

    private RectTransform pausePanel;
    private CanvasGroup pauseGroup;
    private TextMeshProUGUI pauseRoundValue;
    private TextMeshProUGUI pauseKillsValue;
    private TextMeshProUGUI pausePointsValue;

    private RectTransform gameOverPanel;
    private CanvasGroup gameOverGroup;
    private RectTransform gameOverTitleRect;
    private RectTransform glitchCyanRect;
    private RectTransform glitchMagentaRect;
    private RectTransform glitchMainRect;
    private TextMeshProUGUI gameOverSubtitle;
    private TextMeshProUGUI goRoundValue;
    private TextMeshProUGUI goKillsValue;
    private TextMeshProUGUI goPointsValue;
    private GameObject newRecordBadge;

    private WaveManager waveManager;
    private Coroutine panelTransitionCoroutine;
    private Coroutine statsCountCoroutine;

    private float glitchBurstUntil;
    private float nextGlitchBurst;

    // Floating spores for atmosphere
    private class Particle
    {
        public RectTransform rect;
        public Image img;
        public Vector2 velocity;
        public float baseAlpha;
        public float phase;
        public Color tint;
    }

    private readonly List<Particle> particles = new List<Particle>();

    public MenuState CurrentState => currentState;

    public static GameMenuController EnsureExists(TMP_FontAsset font = null)
    {
        if (Instance != null)
        {
            if (font != null && Instance.sharedFont == null)
            {
                Instance.sharedFont = font;
            }
            return Instance;
        }

        GameMenuController existing = FindObjectOfType<GameMenuController>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("GameMenuController");
        GameMenuController created = go.AddComponent<GameMenuController>();
        created.sharedFont = font;
        return created;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void Start()
    {
        waveManager = FindObjectOfType<WaveManager>();

        if (sharedFont == null)
        {
            UIManager ui = FindObjectOfType<UIManager>();
            if (ui != null && ui.scoreText != null)
            {
                sharedFont = ui.scoreText.font;
            }
        }
        if (NeonUI.FallbackFont == null) NeonUI.FallbackFont = sharedFont;

        BuildOverlayUI();
        BuildHUDPauseButton();

        if (skipStartMenuOnNextLoad)
        {
            skipStartMenuOnNextLoad = false;
            EnterPlayingStateImmediate();
        }
        else
        {
            ShowStartMenuImmediate();
        }
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool pausePressed =
            (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) ||
            (pad != null && pad.startButton.wasPressedThisFrame);

        bool confirmPressed =
            (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
            (pad != null && pad.buttonSouth.wasPressedThisFrame);

        if (pausePressed)
        {
            if (currentState == MenuState.Playing)
            {
                PauseGame();
            }
            else if (currentState == MenuState.Paused)
            {
                ResumeGame();
            }
        }
        else if (confirmPressed)
        {
            // Quick keyboard / gamepad shortcut for the main action of each screen
            if (currentState == MenuState.StartMenu) OnPlayButtonClicked();
            else if (currentState == MenuState.Paused) ResumeGame();
            else if (currentState == MenuState.GameOver) RestartMatch();
        }

        // Animate menu visuals in unscaled time when overlay is visible
        if (currentState != MenuState.Playing)
        {
            AnimateParticles();
            AnimateHeaders();
            if (currentState == MenuState.StartMenu) AnimateSynthScene();
        }
    }

    // =========================================================================
    // STATE TRANSITIONS
    // =========================================================================

    private void ShowStartMenuImmediate()
    {
        currentState = MenuState.StartMenu;
        Time.timeScale = 0f;

        if (hudPauseBtnObj != null) hudPauseBtnObj.SetActive(false);
        SetGameplayCanvasesInteractive(false);

        int bestRound = PlayerPrefs.GetInt(BestRoundKey, 1);
        int bestKills = PlayerPrefs.GetInt(BestKillsKey, 0);
        if (startRecordText != null)
        {
            startRecordText.text =
                $"<color={NeonUI.Html(NeonUI.Yellow)}>HI-SCORE</color>     " +
                $"RONDA <color={NeonUI.Html(NeonUI.Yellow)}>{bestRound}</color>   <color={NeonUI.Html(NeonUI.TextDim)}>·</color>   " +
                $"<color={NeonUI.Html(NeonUI.Yellow)}>{bestKills}</color> BAJAS";
        }

        menuCanvas.gameObject.SetActive(true);
        synthScene.gameObject.SetActive(true);
        // Mostly transparent so the level and characters stay visible behind the title screen
        backdropImage.color = NeonUI.WithAlpha(NeonUI.Bg, 0.25f);
        vignetteImage.color = new Color(0f, 0f, 0f, 0.75f);
        backdropGroup.alpha = 1f;
        SetParticlePalette(false);

        pausePanel.gameObject.SetActive(false);
        gameOverPanel.gameObject.SetActive(false);

        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(AnimatePanelIn(startPanel, startGroup, 0.55f));
    }

    private void EnterPlayingStateImmediate()
    {
        currentState = MenuState.Playing;
        Time.timeScale = 1f;
        inputUnblockTime = Time.unscaledTime + 0.18f;

        startPanel.gameObject.SetActive(false);
        pausePanel.gameObject.SetActive(false);
        gameOverPanel.gameObject.SetActive(false);
        menuCanvas.gameObject.SetActive(false);

        if (hudPauseBtnObj != null) hudPauseBtnObj.SetActive(true);
        SetGameplayCanvasesInteractive(true);
    }

    public void OnPlayButtonClicked()
    {
        if (currentState != MenuState.StartMenu) return;
        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(TransitionOutToPlay(startPanel, startGroup));
    }

    public void ToggleControlsHint()
    {
        if (controlsHintBox == null) return;
        controlsHintBox.SetActive(!controlsHintBox.activeSelf);
    }

    public void PauseGame()
    {
        if (currentState != MenuState.Playing) return;

        PlayerHealth ph = FindObjectOfType<PlayerHealth>();
        if (ph != null && ph.currentHealth <= 0f) return;

        currentState = MenuState.Paused;
        Time.timeScale = 0f;

        if (hudPauseBtnObj != null) hudPauseBtnObj.SetActive(false);
        SetGameplayCanvasesInteractive(false);

        int round = waveManager != null ? waveManager.currentRound : 1;
        int pts = ScoreManager.Instance != null ? ScoreManager.Instance.Points : 0;
        int kills = ScoreManager.Instance != null ? ScoreManager.Instance.Kills : 0;

        if (pauseRoundValue != null) pauseRoundValue.text = round.ToString();
        if (pauseKillsValue != null) pauseKillsValue.text = kills.ToString();
        if (pausePointsValue != null) pausePointsValue.text = "$" + pts;

        menuCanvas.gameObject.SetActive(true);
        synthScene.gameObject.SetActive(false);
        backdropImage.color = new Color(0.02f, 0.015f, 0.06f, 0.8f);
        vignetteImage.color = new Color(0f, 0f, 0f, 0.8f);
        backdropGroup.alpha = 1f;
        SetParticlePalette(false);

        startPanel.gameObject.SetActive(false);
        gameOverPanel.gameObject.SetActive(false);

        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(AnimatePanelIn(pausePanel, pauseGroup, 0.3f));
    }

    public void ResumeGame()
    {
        if (currentState != MenuState.Paused) return;
        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(TransitionOutToPlay(pausePanel, pauseGroup));
    }

    public void ShowGameOver()
    {
        if (currentState == MenuState.GameOver) return;

        currentState = MenuState.GameOver;
        Time.timeScale = 0f;

        if (hudPauseBtnObj != null) hudPauseBtnObj.SetActive(false);
        SetGameplayCanvasesInteractive(false);

        int round = waveManager != null ? waveManager.currentRound : 1;
        int pts = ScoreManager.Instance != null ? ScoreManager.Instance.Points : 0;
        int kills = ScoreManager.Instance != null ? ScoreManager.Instance.Kills : 0;

        int prevBestRound = PlayerPrefs.GetInt(BestRoundKey, 1);
        int prevBestKills = PlayerPrefs.GetInt(BestKillsKey, 0);
        bool isNewRecord = round > prevBestRound || (round == prevBestRound && kills > prevBestKills && kills > 0);

        if (round > prevBestRound) PlayerPrefs.SetInt(BestRoundKey, round);
        if (kills > prevBestKills) PlayerPrefs.SetInt(BestKillsKey, kills);
        PlayerPrefs.Save();

        if (newRecordBadge != null)
        {
            newRecordBadge.SetActive(isNewRecord);
        }

        if (gameOverSubtitle != null)
        {
            gameOverSubtitle.text = $"LA HORDA TE ALCANZÓ EN LA RONDA <color={NeonUI.Html(NeonUI.Yellow)}>{round}</color>";
        }

        menuCanvas.gameObject.SetActive(true);
        synthScene.gameObject.SetActive(false);
        backdropImage.color = new Color(0.14f, 0.01f, 0.07f, 0.84f);
        vignetteImage.color = new Color(0.25f, 0f, 0.04f, 0.9f);
        SetParticlePalette(true);

        startPanel.gameObject.SetActive(false);
        pausePanel.gameObject.SetActive(false);

        nextGlitchBurst = Time.unscaledTime + 0.35f;

        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(AnimatePanelIn(gameOverPanel, gameOverGroup, 0.5f, true));

        if (statsCountCoroutine != null) StopCoroutine(statsCountCoroutine);
        statsCountCoroutine = StartCoroutine(AnimateGameOverStats(round, kills, pts));
    }

    public void RestartMatch()
    {
        skipStartMenuOnNextLoad = true;
        ReloadCleanScene();
    }

    public void ReturnToMainMenu()
    {
        skipStartMenuOnNextLoad = false;
        ReloadCleanScene();
    }

    public void QuitGame()
    {
        Debug.Log("[Menu] Quit requested.");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ReloadCleanScene()
    {
        Time.timeScale = 1f;
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetPoints();
        }
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void SetGameplayCanvasesInteractive(bool interactive)
    {
        // Hide/disable mobile joysticks & action buttons while menu overlay is open so touches never leak
        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        foreach (Canvas c in canvases)
        {
            if (c == null || c == menuCanvas) continue;
            GraphicRaycaster raycaster = c.GetComponent<GraphicRaycaster>();
            if (raycaster != null)
            {
                raycaster.enabled = interactive;
            }
        }
    }

    // =========================================================================
    // PROCEDURAL ANIMATIONS (UNSCALED TIME)
    // =========================================================================

    private IEnumerator AnimatePanelIn(RectTransform panel, CanvasGroup group, float duration, bool dramaticBackdrop = false)
    {
        panel.gameObject.SetActive(true);
        group.alpha = 0f;
        panel.localScale = new Vector3(1.06f, 0.02f, 1f);

        float startBackdrop = dramaticBackdrop ? 0f : 0.4f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // CRT "power on": the panel opens vertically from a bright line, with a little overshoot
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float backT = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
            float openT = Mathf.Clamp01(t * 1.6f);

            group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.2f));
            backdropGroup.alpha = Mathf.Lerp(startBackdrop, 1f, Mathf.SmoothStep(0f, 1f, t));
            float sx = Mathf.LerpUnclamped(1.06f, 1f, backT);
            float sy = Mathf.LerpUnclamped(0.02f, 1f, 1f - Mathf.Pow(1f - openT, 3f));
            panel.localScale = new Vector3(sx, sy, 1f);

            yield return null;
        }

        group.alpha = 1f;
        backdropGroup.alpha = 1f;
        panel.localScale = Vector3.one;
    }

    private IEnumerator TransitionOutToPlay(RectTransform panel, CanvasGroup group)
    {
        float duration = 0.22f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            group.alpha = 1f - t;
            backdropGroup.alpha = 1f - t;
            panel.localScale = new Vector3(Mathf.Lerp(1f, 1.04f, t), Mathf.Lerp(1f, 0.04f, t * t), 1f);
            yield return null;
        }

        panel.localScale = Vector3.one;
        EnterPlayingStateImmediate();
    }

    private IEnumerator AnimateGameOverStats(int finalRound, int finalKills, int finalPoints)
    {
        // Small delay so the numbers start counting once the panel is open
        float wait = 0.25f;
        while (wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }

        float duration = 0.9f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / duration), 3f);

            SetGameOverStats(
                Mathf.RoundToInt(Mathf.Lerp(1f, finalRound, t)),
                Mathf.RoundToInt(Mathf.Lerp(0f, finalKills, t)),
                Mathf.RoundToInt(Mathf.Lerp(0f, finalPoints, t)));

            yield return null;
        }

        SetGameOverStats(finalRound, finalKills, finalPoints);
    }

    private void SetGameOverStats(int round, int kills, int points)
    {
        if (goRoundValue != null) goRoundValue.text = round.ToString();
        if (goKillsValue != null) goKillsValue.text = kills.ToString();
        if (goPointsValue != null) goPointsValue.text = "$" + points;
    }

    private void AnimateHeaders()
    {
        float time = Time.unscaledTime;

        if (currentState == MenuState.StartMenu && titleBadgeRect != null)
        {
            float pulse = 1f + Mathf.Sin(time * 2.1f) * 0.018f;
            titleBadgeRect.localScale = new Vector3(pulse, pulse, 1f);
        }
        else if (currentState == MenuState.GameOver && gameOverTitleRect != null)
        {
            AnimateGlitchTitle(time);
        }

        if (newRecordBadge != null && newRecordBadge.activeInHierarchy)
        {
            float s = 1f + Mathf.Max(0f, Mathf.Sin(time * 5f)) * 0.06f;
            newRecordBadge.transform.localScale = new Vector3(s, s, 1f);
        }
    }

    private void AnimateGlitchTitle(float time)
    {
        if (time >= nextGlitchBurst)
        {
            glitchBurstUntil = time + Random.Range(0.08f, 0.2f);
            nextGlitchBurst = glitchBurstUntil + Random.Range(0.9f, 2.6f);
        }

        bool burst = time < glitchBurstUntil;
        float amp = burst ? 14f : 2.5f;

        if (glitchCyanRect != null)
        {
            glitchCyanRect.anchoredPosition = new Vector2(-3f + Random.Range(-amp, amp) * 0.5f, Random.Range(-1f, 1f) * (burst ? 4f : 0.5f));
        }
        if (glitchMagentaRect != null)
        {
            glitchMagentaRect.anchoredPosition = new Vector2(3f + Random.Range(-amp, amp) * 0.5f, Random.Range(-1f, 1f) * (burst ? 4f : 0.5f));
        }
        if (glitchMainRect != null)
        {
            glitchMainRect.anchoredPosition = burst ? new Vector2(Random.Range(-6f, 6f), 0f) : Vector2.zero;
        }
    }

    private void AnimateSynthScene()
    {
        float time = Time.unscaledTime;

        // Floor lines scroll towards the viewer
        if (gridLineContainer != null && gridLines.Count > 0)
        {
            float height = gridLineContainer.rect.height;
            int n = gridLines.Count;
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Repeat((float)i / n + time * 0.07f, 1f);
                float v = Mathf.Pow(s, 2.3f); // bunch up near the horizon
                RectTransform rt = gridLines[i].rectTransform;
                rt.anchoredPosition = new Vector2(0f, -v * height);
                rt.sizeDelta = new Vector2(0f, Mathf.Lerp(1.5f, 4f, v));
                gridLines[i].color = NeonUI.WithAlpha(NeonUI.Magenta, Mathf.SmoothStep(0f, 1f, v * 6f) * 0.75f);
            }
        }

        if (sunGlow != null)
        {
            sunGlow.color = NeonUI.WithAlpha(NeonUI.Magenta, 0.16f + 0.05f * Mathf.Sin(time * 1.3f));
        }
        if (sunRect != null)
        {
            sunRect.anchoredPosition = new Vector2(0f, 150f + Mathf.Sin(time * 0.6f) * 6f);
        }
    }

    private void SetParticlePalette(bool danger)
    {
        Color[] palette = danger
            ? new[] { NeonUI.Red, NeonUI.Magenta, NeonUI.Orange }
            : new[] { NeonUI.Green, NeonUI.Magenta, NeonUI.Cyan };

        for (int i = 0; i < particles.Count; i++)
        {
            particles[i].tint = palette[i % palette.Length];
        }
    }

    private void AnimateParticles()
    {
        float dt = Time.unscaledDeltaTime;
        float time = Time.unscaledTime;

        for (int i = 0; i < particles.Count; i++)
        {
            Particle p = particles[i];
            if (p.rect == null) continue;

            Vector2 pos = p.rect.anchoredPosition;
            pos += p.velocity * dt;
            pos.x += Mathf.Sin(time * 1.3f + p.phase) * 16f * dt;

            if (pos.y > 580f)
            {
                pos.y = -580f;
                pos.x = Random.Range(-940f, 940f);
            }

            p.rect.anchoredPosition = pos;

            Color c = p.tint;
            c.a = p.baseAlpha * (0.55f + 0.45f * Mathf.Sin(time * 2.6f + p.phase));
            p.img.color = c;
        }
    }

    // =========================================================================
    // PROCEDURAL UI CONSTRUCTION
    // =========================================================================

    private void BuildOverlayUI()
    {
        GameObject canvasObj = new GameObject("MenuOverlayCanvas");
        canvasObj.layer = 5;
        canvasObj.transform.SetParent(transform, false);

        menuCanvas = canvasObj.AddComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        menuCanvas.sortingOrder = 100; // Always above gameplay & HUD canvases

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // Fullscreen backdrop (its CanvasGroup fades everything atmospheric together)
        GameObject bgObj = NeonUI.CreateUI("Backdrop", canvasObj.transform);
        NeonUI.Stretch(bgObj.GetComponent<RectTransform>());
        backdropImage = bgObj.AddComponent<Image>();
        backdropImage.color = NeonUI.WithAlpha(NeonUI.Bg, 0.9f);
        backdropGroup = bgObj.AddComponent<CanvasGroup>();
        backdropGroup.blocksRaycasts = true;

        BuildSynthScene(bgObj.transform);

        particleContainer = NeonUI.CreateRect("Particles", bgObj.transform);
        NeonUI.Stretch(particleContainer);
        SpawnParticles(28);

        vignetteImage = NeonUI.VignetteLayer(bgObj.transform, new Color(0f, 0f, 0f, 0.7f));

        // Screens
        BuildStartMenuPanel(canvasObj.transform);
        BuildPauseMenuPanel(canvasObj.transform);
        BuildGameOverPanel(canvasObj.transform);

        // CRT scanlines over everything
        NeonUI.Scanlines(canvasObj.transform, 0.12f);
    }

    // How much the synthwave sky/floor cover the game world on the title screen (0 = invisible, 1 = opaque)
    private const float SynthSceneOpacity = 0.45f;

    private void BuildSynthScene(Transform parent)
    {
        synthScene = NeonUI.CreateRect("SynthwaveScene", parent);
        NeonUI.Stretch(synthScene);

        const float horizon = 0.43f; // fraction of screen height covered by the floor

        // Sky
        RectTransform sky = NeonUI.CreateRect("Sky", synthScene);
        sky.anchorMin = new Vector2(0f, horizon);
        sky.anchorMax = Vector2.one;
        sky.offsetMin = Vector2.zero;
        sky.offsetMax = Vector2.zero;
        RawImage skyImg = sky.gameObject.AddComponent<RawImage>();
        skyImg.texture = NeonUI.SkyGradient;
        skyImg.color = new Color(1f, 1f, 1f, SynthSceneOpacity);
        skyImg.raycastTarget = false;

        // Sun (anchored on the horizon line) with a soft halo
        RectTransform sunAnchor = NeonUI.CreateRect("SunAnchor", synthScene);
        sunAnchor.anchorMin = new Vector2(0.5f, horizon);
        sunAnchor.anchorMax = new Vector2(0.5f, horizon);
        sunAnchor.sizeDelta = Vector2.zero;

        GameObject halo = NeonUI.CreateUI("SunHalo", sunAnchor);
        NeonUI.Place(halo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(980f, 980f));
        sunGlow = NeonUI.AddImage(halo, NeonUI.SoftCircle, NeonUI.WithAlpha(NeonUI.Magenta, 0.3f), false);

        GameObject sun = NeonUI.CreateUI("Sun", sunAnchor);
        sunRect = sun.GetComponent<RectTransform>();
        NeonUI.Place(sunRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(520f, 520f));
        NeonUI.AddImage(sun, NeonUI.Sun, new Color(1f, 1f, 1f, 0.55f), false);

        // Floor (opaque, hides the lower half of the sun)
        RectTransform floor = NeonUI.CreateRect("Floor", synthScene);
        floor.anchorMin = Vector2.zero;
        floor.anchorMax = new Vector2(1f, horizon);
        floor.offsetMin = Vector2.zero;
        floor.offsetMax = Vector2.zero;
        RawImage floorImg = floor.gameObject.AddComponent<RawImage>();
        floorImg.texture = NeonUI.FloorGradient;
        floorImg.color = new Color(1f, 1f, 1f, SynthSceneOpacity);
        floorImg.raycastTarget = false;

        RawImage grid = NeonUI.CreateUI("GridVertical", floor).AddComponent<RawImage>();
        NeonUI.Stretch(grid.rectTransform);
        grid.texture = NeonUI.GridTexture;
        grid.color = NeonUI.WithAlpha(NeonUI.Magenta, 0.4f);
        grid.raycastTarget = false;

        gridLineContainer = NeonUI.CreateRect("GridHorizontal", floor);
        NeonUI.Stretch(gridLineContainer);
        for (int i = 0; i < 16; i++)
        {
            GameObject line = NeonUI.CreateUI("Line_" + i, gridLineContainer);
            RectTransform rt = line.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Image img = line.AddComponent<Image>();
            img.raycastTarget = false;
            gridLines.Add(img);
        }

        // Glowing horizon line
        RectTransform horizonLine = NeonUI.CreateRect("Horizon", synthScene);
        horizonLine.anchorMin = new Vector2(0f, horizon);
        horizonLine.anchorMax = new Vector2(1f, horizon);
        horizonLine.sizeDelta = new Vector2(0f, 3f);
        horizonLine.anchoredPosition = Vector2.zero;
        Image hl = horizonLine.gameObject.AddComponent<Image>();
        hl.color = NeonUI.Magenta;
        hl.raycastTarget = false;
        Image hlGlow = NeonUI.GlowLayer(horizonLine, NeonUI.WithAlpha(NeonUI.Magenta, 0.45f));
        hlGlow.rectTransform.offsetMin = new Vector2(-40f, -26f);
        hlGlow.rectTransform.offsetMax = new Vector2(40f, 26f);
    }

    private void SpawnParticles(int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject pObj = NeonUI.CreateUI($"Spore_{i}", particleContainer);
            RectTransform rt = pObj.GetComponent<RectTransform>();
            float size = Random.Range(8f, 26f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(Random.Range(-940f, 940f), Random.Range(-540f, 540f));

            Image img = NeonUI.AddImage(pObj, NeonUI.SoftCircle, Color.clear, false);

            particles.Add(new Particle
            {
                rect = rt,
                img = img,
                velocity = new Vector2(Random.Range(-8f, 8f), Random.Range(22f, 64f)),
                baseAlpha = Random.Range(0.2f, 0.6f),
                phase = Random.Range(0f, Mathf.PI * 2f),
                tint = NeonUI.Green
            });
        }
    }

    private void BuildStartMenuPanel(Transform parent)
    {
        startPanel = NeonUI.CreateRect("StartMenuPanel", parent);
        NeonUI.Stretch(startPanel);
        startGroup = startPanel.gameObject.AddComponent<CanvasGroup>();

        Vector2 center = new Vector2(0.5f, 0.5f);

        // ---- Title block (pulses gently) ----
        titleBadgeRect = NeonUI.CreateRect("TitleBlock", startPanel);
        NeonUI.Place(titleBadgeRect, center, center, new Vector2(0f, 250f), new Vector2(1200f, 330f));

        TextMeshProUGUI title = NeonUI.Text(titleBadgeRect, "MainTitle", "MAMBO", 196f, NeonUI.TextMain, true, NeonUI.WithAlpha(NeonUI.Magenta, 0.85f), 0.65f);
        title.characterSpacing = 4f;
        NeonUI.Place(title.rectTransform, center, center, new Vector2(0f, 62f), new Vector2(1200f, 210f));

        RectTransform subWrap = NeonUI.CreateRect("SubtitleWrap", titleBadgeRect);
        NeonUI.Place(subWrap, center, center, new Vector2(0f, -72f), new Vector2(1100f, 80f));
        subWrap.gameObject.AddComponent<NeonFlicker>();
        TextMeshProUGUI subtitle = NeonUI.Text(subWrap, "Subtitle", "ZOMBIE SHOOTER", 62f, NeonUI.Green, true, NeonUI.WithAlpha(NeonUI.Green, 0.8f), 0.6f);
        subtitle.characterSpacing = 18f;
        NeonUI.Stretch(subtitle.rectTransform);

        TextMeshProUGUI tagline = NeonUI.Text(titleBadgeRect, "Tagline", "SUPERVIVENCIA DE HORDAS  ·  ARCADE", 20f, NeonUI.Cyan, false, NeonUI.WithAlpha(NeonUI.Cyan, 0.5f), 0.3f);
        tagline.characterSpacing = 22f;
        NeonUI.Place(tagline.rectTransform, center, center, new Vector2(0f, -136f), new Vector2(1000f, 34f));

        // ---- Buttons ----
        NeonUI.CreateButton(startPanel, "BtnPlay", "JUGAR", new Vector2(0f, -40f), new Vector2(480f, 92f),
            NeonUI.Green, true, 44f, OnPlayButtonClicked);

        NeonUI.CreateButton(startPanel, "BtnControls", "CONTROLES", new Vector2(-126f, -152f), new Vector2(232f, 64f),
            NeonUI.Cyan, false, 22f, ToggleControlsHint);

        NeonUI.CreateButton(startPanel, "BtnQuit", "SALIR", new Vector2(126f, -152f), new Vector2(232f, 64f),
            NeonUI.Magenta, false, 22f, QuitGame);

        // ---- Collapsible controls box ----
        controlsHintBox = NeonUI.CreateUI("ControlsHintBox", startPanel);
        RectTransform hintRt = controlsHintBox.GetComponent<RectTransform>();
        NeonUI.Place(hintRt, center, center, new Vector2(0f, -290f), new Vector2(860f, 160f));
        NeonUI.Layer(hintRt, "Body", NeonUI.RoundedFill, NeonUI.PanelFill);
        NeonUI.Layer(hintRt, "Outline", NeonUI.RoundedOutline, NeonUI.WithAlpha(NeonUI.Cyan, 0.6f));

        string key = NeonUI.Html(NeonUI.Cyan);
        string dim = NeonUI.Html(NeonUI.TextDim);
        TextMeshProUGUI pcText = NeonUI.Text(hintRt, "PcControls",
            $"<color={NeonUI.Html(NeonUI.Green)}>PC</color>\n" +
            $"<color={key}>WASD</color> <color={dim}>mover</color>    <color={key}>CLIC IZQ</color> <color={dim}>disparar</color>\n" +
            $"<color={key}>CLIC DER</color> <color={dim}>golpe</color>    <color={key}>R</color> <color={dim}>recargar</color>\n" +
            $"<color={key}>Q</color> <color={dim}>cambiar arma</color>    <color={key}>E</color> <color={dim}>comprar</color>",
            18f, NeonUI.TextMain, false, null, 0f, TextAlignmentOptions.TopLeft);
        pcText.lineSpacing = 12f;
        NeonUI.Place(pcText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(400f, 130f));

        TextMeshProUGUI mobileText = NeonUI.Text(hintRt, "MobileControls",
            $"<color={NeonUI.Html(NeonUI.Magenta)}>MÓVIL</color>\n" +
            $"<color={key}>STICK IZQ</color> <color={dim}>mover</color>\n" +
            $"<color={key}>STICK DER</color> <color={dim}>apuntar / disparar</color>\n" +
            $"<color={key}>SWIPE</color> <color={dim}>golpe</color>    <color={key}>DOBLE TAP</color> <color={dim}>dash</color>",
            18f, NeonUI.TextMain, false, null, 0f, TextAlignmentOptions.TopLeft);
        mobileText.lineSpacing = 12f;
        NeonUI.Place(mobileText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-36f, 0f), new Vector2(380f, 130f));

        controlsHintBox.SetActive(false);

        // ---- Hi-score strip ----
        RectTransform rec = NeonUI.CreateRect("HiScore", startPanel);
        NeonUI.Place(rec, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(660f, 58f));
        NeonUI.Layer(rec, "Body", NeonUI.RoundedFill, new Color(0f, 0f, 0f, 0.55f));
        NeonUI.Layer(rec, "Outline", NeonUI.RoundedOutline, NeonUI.WithAlpha(NeonUI.Yellow, 0.55f));
        startRecordText = NeonUI.Text(rec, "RecordText", "", 24f, NeonUI.TextMain, false, NeonUI.WithAlpha(NeonUI.Yellow, 0.35f), 0.25f);
        startRecordText.characterSpacing = 4f;
        NeonUI.Stretch(startRecordText.rectTransform);

        TextMeshProUGUI footer = NeonUI.Text(startPanel, "Footer", "ENTER  JUGAR     ·     ESC  PAUSA", 15f, NeonUI.TextDim);
        footer.characterSpacing = 16f;
        NeonUI.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(800f, 26f));
    }

    private void BuildPauseMenuPanel(Transform parent)
    {
        pausePanel = NeonUI.Panel(parent, "PauseMenuPanel", new Vector2(640f, 620f), NeonUI.Cyan, out pauseGroup);
        Vector2 top = new Vector2(0.5f, 1f);
        Vector2 center = new Vector2(0.5f, 0.5f);

        TextMeshProUGUI caption = NeonUI.Text(pausePanel, "PauseSub", "PARTIDA EN ESPERA", 18f, NeonUI.Cyan);
        caption.characterSpacing = 18f;
        NeonUI.Place(caption.rectTransform, top, top, new Vector2(0f, -40f), new Vector2(560f, 28f));

        TextMeshProUGUI title = NeonUI.Text(pausePanel, "PauseTitle", "PAUSA", 96f, NeonUI.TextMain, true, NeonUI.WithAlpha(NeonUI.Cyan, 0.85f), 0.6f);
        title.characterSpacing = 10f;
        NeonUI.Place(title.rectTransform, top, top, new Vector2(0f, -66f), new Vector2(580f, 116f));

        pauseRoundValue = NeonUI.StatChip(pausePanel, "RoundChip", "RONDA", NeonUI.Yellow, new Vector2(-188f, -200f), new Vector2(172f, 108f));
        pauseKillsValue = NeonUI.StatChip(pausePanel, "KillsChip", "BAJAS", NeonUI.Orange, new Vector2(0f, -200f), new Vector2(172f, 108f));
        pausePointsValue = NeonUI.StatChip(pausePanel, "PointsChip", "PUNTOS", NeonUI.Green, new Vector2(188f, -200f), new Vector2(172f, 108f));

        NeonUI.CreateButton(pausePanel, "BtnResume", "CONTINUAR", new Vector2(0f, -72f), new Vector2(440f, 82f),
            NeonUI.Green, true, 36f, ResumeGame, center);

        NeonUI.CreateButton(pausePanel, "BtnRestart", "REINICIAR", new Vector2(0f, -170f), new Vector2(440f, 64f),
            NeonUI.Cyan, false, 22f, RestartMatch, center);

        NeonUI.CreateButton(pausePanel, "BtnMainMenu", "MENÚ PRINCIPAL", new Vector2(0f, -248f), new Vector2(440f, 64f),
            NeonUI.Magenta, false, 22f, ReturnToMainMenu, center);
    }

    private void BuildGameOverPanel(Transform parent)
    {
        gameOverPanel = NeonUI.Panel(parent, "GameOverPanel", new Vector2(720f, 680f), NeonUI.Red, out gameOverGroup, 0.3f);
        Vector2 top = new Vector2(0.5f, 1f);
        Vector2 center = new Vector2(0.5f, 0.5f);

        TextMeshProUGUI caption = NeonUI.Text(gameOverPanel, "GoSub", "FIN DE LA PARTIDA", 18f, NeonUI.Red);
        caption.characterSpacing = 18f;
        NeonUI.Place(caption.rectTransform, top, top, new Vector2(0f, -40f), new Vector2(600f, 28f));

        // Glitch title: cyan + magenta ghost copies jitter behind the main text
        gameOverTitleRect = NeonUI.CreateRect("GameOverHeader", gameOverPanel);
        NeonUI.Place(gameOverTitleRect, top, top, new Vector2(0f, -66f), new Vector2(680f, 128f));

        TextMeshProUGUI ghostCyan = NeonUI.Text(gameOverTitleRect, "GhostCyan", "GAME OVER", 104f, NeonUI.WithAlpha(NeonUI.Cyan, 0.55f), true);
        glitchCyanRect = ghostCyan.rectTransform;
        NeonUI.Stretch(glitchCyanRect);

        TextMeshProUGUI ghostMagenta = NeonUI.Text(gameOverTitleRect, "GhostMagenta", "GAME OVER", 104f, NeonUI.WithAlpha(NeonUI.Magenta, 0.55f), true);
        glitchMagentaRect = ghostMagenta.rectTransform;
        NeonUI.Stretch(glitchMagentaRect);

        TextMeshProUGUI main = NeonUI.Text(gameOverTitleRect, "GoTitle", "GAME OVER", 104f, NeonUI.TextMain, true, NeonUI.WithAlpha(NeonUI.Red, 0.9f), 0.65f);
        glitchMainRect = main.rectTransform;
        NeonUI.Stretch(glitchMainRect);

        gameOverSubtitle = NeonUI.Text(gameOverPanel, "GoSubtitle", "", 21f, NeonUI.TextDim);
        gameOverSubtitle.characterSpacing = 6f;
        NeonUI.Place(gameOverSubtitle.rectTransform, top, top, new Vector2(0f, -196f), new Vector2(640f, 32f));

        // New record badge (solid yellow pill with dark text)
        newRecordBadge = NeonUI.CreateUI("NewRecordBadge", gameOverPanel);
        RectTransform badgeRt = newRecordBadge.GetComponent<RectTransform>();
        NeonUI.Place(badgeRt, top, new Vector2(0.5f, 0.5f), new Vector2(0f, -262f), new Vector2(300f, 46f));
        NeonUI.GlowLayer(badgeRt, NeonUI.WithAlpha(NeonUI.Yellow, 0.4f));
        NeonUI.Layer(badgeRt, "Body", NeonUI.RoundedFill, NeonUI.Yellow);
        TextMeshProUGUI badgeTxt = NeonUI.Text(badgeRt, "BadgeTxt", "¡NUEVO RÉCORD!", 22f, NeonUI.Bg, true);
        badgeTxt.characterSpacing = 6f;
        NeonUI.Stretch(badgeTxt.rectTransform);

        goRoundValue = NeonUI.StatChip(gameOverPanel, "RoundChip", "RONDA", NeonUI.Yellow, new Vector2(-198f, -304f), new Vector2(182f, 108f));
        goKillsValue = NeonUI.StatChip(gameOverPanel, "KillsChip", "BAJAS", NeonUI.Orange, new Vector2(0f, -304f), new Vector2(182f, 108f));
        goPointsValue = NeonUI.StatChip(gameOverPanel, "PointsChip", "PUNTOS", NeonUI.Green, new Vector2(198f, -304f), new Vector2(182f, 108f));

        NeonUI.CreateButton(gameOverPanel, "BtnRetry", "REINTENTAR", new Vector2(0f, -164f), new Vector2(460f, 84f),
            NeonUI.Green, true, 36f, RestartMatch, center);

        NeonUI.CreateButton(gameOverPanel, "BtnGoMenu", "MENÚ PRINCIPAL", new Vector2(0f, -264f), new Vector2(460f, 64f),
            NeonUI.Magenta, false, 22f, ReturnToMainMenu, center);
    }

    private void BuildHUDPauseButton()
    {
        UIManager ui = FindObjectOfType<UIManager>();
        Transform hudParent = (ui != null && ui.scoreText != null) ? ui.scoreText.transform.parent : null;
        if (hudParent == null) return;

        Button btn = NeonUI.CreateButton(hudParent, "HUDPauseButton", "", new Vector2(-28f, -26f), new Vector2(64f, 64f),
            NeonUI.Cyan, false, 10f, PauseGame, new Vector2(1f, 1f));
        hudPauseBtnObj = btn.gameObject;
        hudPauseBtnObj.transform.SetAsLastSibling();

        RectTransform rt = hudPauseBtnObj.GetComponent<RectTransform>();
        rt.pivot = new Vector2(1f, 1f);

        // Pause icon: two glowing bars
        for (int i = 0; i < 2; i++)
        {
            GameObject bar = NeonUI.CreateUI(i == 0 ? "BarL" : "BarR", rt);
            NeonUI.Place(bar.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(i == 0 ? -8f : 8f, 0f), new Vector2(8f, 26f));
            NeonUI.AddImage(bar, NeonUI.RoundedFill, NeonUI.TextMain);
            bar.GetComponent<Image>().pixelsPerUnitMultiplier = 4f; // keep the corner radius small on a tiny rect
        }
    }
}