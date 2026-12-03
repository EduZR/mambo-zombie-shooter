using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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

    // Procedural sprites
    private Sprite roundedCardSprite;
    private Sprite roundedButtonSprite;
    private Sprite softCircleSprite;

    // Root overlay references
    private Canvas menuCanvas;
    private CanvasGroup backdropGroup;
    private Image backdropImage;
    private RectTransform emberContainer;
    private GameObject hudPauseBtnObj;

    // Panels
    private RectTransform startPanel;
    private CanvasGroup startGroup;
    private RectTransform titleBadgeRect;
    private TextMeshProUGUI startRecordText;
    private GameObject controlsHintBox;

    private RectTransform pausePanel;
    private CanvasGroup pauseGroup;
    private TextMeshProUGUI pauseStatsText;

    private RectTransform gameOverPanel;
    private CanvasGroup gameOverGroup;
    private RectTransform gameOverTitleRect;
    private TextMeshProUGUI gameOverStatsText;
    private GameObject newRecordBadge;

    private WaveManager waveManager;
    private Coroutine panelTransitionCoroutine;
    private Coroutine statsCountCoroutine;

    // Floating background embers for atmosphere
    private class EmberParticle
    {
        public RectTransform rect;
        public Image img;
        public Vector2 velocity;
        public float baseAlpha;
        public float phase;
    }

    private readonly List<EmberParticle> embers = new List<EmberParticle>();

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

        GenerateProceduralSprites();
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
        // Keyboard pause toggle (ESC or P)
        if (Keyboard.current != null &&
            (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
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

        // Animate menu visuals in unscaled time when overlay is visible
        if (currentState != MenuState.Playing)
        {
            AnimateEmbers();
            AnimateHeaders();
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
            startRecordText.text = $"MEJOR RONDA: {bestRound}   |   RÉCORD BAJAS: {bestKills}";
        }

        menuCanvas.gameObject.SetActive(true);
        backdropImage.color = new Color(0.04f, 0.05f, 0.08f, 0.78f);
        backdropGroup.alpha = 1f;

        pausePanel.gameObject.SetActive(false);
        gameOverPanel.gameObject.SetActive(false);

        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(AnimatePanelIn(startPanel, startGroup, 0.42f));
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

        if (pauseStatsText != null)
        {
            pauseStatsText.text = $"RONDA ACTUAL: <color=#FFD54F>{round}</color>     BAJAS: <color=#FF7043>{kills}</color>\nPUNTOS: <color=#69F0AE>${pts} PTS</color>";
        }

        menuCanvas.gameObject.SetActive(true);
        backdropImage.color = new Color(0.03f, 0.04f, 0.07f, 0.72f);
        backdropGroup.alpha = 1f;

        startPanel.gameObject.SetActive(false);
        gameOverPanel.gameObject.SetActive(false);

        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(AnimatePanelIn(pausePanel, pauseGroup, 0.28f));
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

        menuCanvas.gameObject.SetActive(true);
        backdropImage.color = new Color(0.16f, 0.02f, 0.03f, 0.84f);

        startPanel.gameObject.SetActive(false);
        pausePanel.gameObject.SetActive(false);

        if (panelTransitionCoroutine != null) StopCoroutine(panelTransitionCoroutine);
        panelTransitionCoroutine = StartCoroutine(AnimatePanelIn(gameOverPanel, gameOverGroup, 0.45f, true));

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
        panel.localScale = Vector3.one * 0.84f;

        float startBackdrop = dramaticBackdrop ? 0f : 0.4f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // EaseOutBack overshoot curve
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float scaleT = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);

            group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.35f));
            backdropGroup.alpha = Mathf.Lerp(startBackdrop, 1f, Mathf.SmoothStep(0f, 1f, t));
            panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.84f, 1f, scaleT);

            yield return null;
        }

        group.alpha = 1f;
        backdropGroup.alpha = 1f;
        panel.localScale = Vector3.one;
    }

    private IEnumerator TransitionOutToPlay(RectTransform panel, CanvasGroup group)
    {
        float duration = 0.2f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            group.alpha = 1f - t;
            backdropGroup.alpha = 1f - t;
            panel.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, t);
            yield return null;
        }

        EnterPlayingStateImmediate();
    }

    private IEnumerator AnimateGameOverStats(int finalRound, int finalKills, int finalPoints)
    {
        if (gameOverStatsText == null) yield break;

        float duration = 0.75f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / duration), 3f);

            int r = Mathf.RoundToInt(Mathf.Lerp(1f, finalRound, t));
            int k = Mathf.RoundToInt(Mathf.Lerp(0f, finalKills, t));
            int p = Mathf.RoundToInt(Mathf.Lerp(0f, finalPoints, t));

            gameOverStatsText.text =
                $"RONDA ALCANZADA:  <color=#FFD54F>{r}</color>\n" +
                $"ZOMBIS ELIMINADOS:  <color=#FF8A65>{k}</color>\n" +
                $"PUNTOS EN PARTIDA:  <color=#69F0AE>${p} PTS</color>";

            yield return null;
        }

        gameOverStatsText.text =
            $"RONDA ALCANZADA:  <color=#FFD54F>{finalRound}</color>\n" +
            $"ZOMBIS ELIMINADOS:  <color=#FF8A65>{finalKills}</color>\n" +
            $"PUNTOS EN PARTIDA:  <color=#69F0AE>${finalPoints} PTS</color>";
    }

    private void AnimateHeaders()
    {
        float time = Time.unscaledTime;

        if (currentState == MenuState.StartMenu && titleBadgeRect != null)
        {
            float pulse = 1f + Mathf.Sin(time * 2.4f) * 0.028f;
            titleBadgeRect.localScale = new Vector3(pulse, pulse, 1f);
        }
        else if (currentState == MenuState.GameOver && gameOverTitleRect != null)
        {
            float pulse = 1f + Mathf.Sin(time * 3.2f) * 0.032f;
            gameOverTitleRect.localScale = new Vector3(pulse, pulse, 1f);
        }
    }

    private void AnimateEmbers()
    {
        float dt = Time.unscaledDeltaTime;
        float time = Time.unscaledTime;

        for (int i = 0; i < embers.Count; i++)
        {
            EmberParticle e = embers[i];
            if (e.rect == null) continue;

            Vector2 pos = e.rect.anchoredPosition;
            pos += e.velocity * dt;
            pos.x += Mathf.Sin(time * 1.6f + e.phase) * 18f * dt;

            if (pos.y > 580f)
            {
                pos.y = -580f;
                pos.x = Random.Range(-920f, 920f);
            }

            e.rect.anchoredPosition = pos;

            Color c = currentState == MenuState.GameOver
                ? new Color(1f, 0.25f, 0.18f, 1f)
                : new Color(1f, 0.62f, 0.18f, 1f);
            c.a = e.baseAlpha * (0.6f + 0.4f * Mathf.Sin(time * 3f + e.phase));
            e.img.color = c;
        }
    }

    // =========================================================================
    // PROCEDURAL UI CONSTRUCTION
    // =========================================================================

    private void GenerateProceduralSprites()
    {
        roundedCardSprite = CreateRoundedRectSprite(64, 64, 14, 2, new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0.22f));
        roundedButtonSprite = CreateRoundedRectSprite(64, 64, 12, 0, Color.white, Color.white);
        softCircleSprite = CreateSoftCircleSprite(32);
    }

    private Sprite CreateRoundedRectSprite(int w, int h, int radius, int borderThickness, Color fill, Color rim)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[w * h];
        float r = radius;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(r - x, 0f, x - (w - 1 - r));
                float dy = Mathf.Max(r - y, 0f, y - (h - 1 - r));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Mathf.Clamp01(r + 0.5f - dist);
                if (alpha <= 0f)
                {
                    pixels[y * w + x] = Color.clear;
                }
                else if (borderThickness > 0 && dist >= r - borderThickness)
                {
                    Color c = rim;
                    c.a *= alpha;
                    pixels[y * w + x] = c;
                }
                else
                {
                    Color c = fill;
                    c.a *= alpha;
                    pixels[y * w + x] = c;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        Vector4 border = new Vector4(radius + 2, radius + 2, radius + 2, radius + 2);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    private Sprite CreateSoftCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private void BuildOverlayUI()
    {
        GameObject canvasObj = new GameObject("MenuOverlayCanvas");
        canvasObj.transform.SetParent(transform, false);

        menuCanvas = canvasObj.AddComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        menuCanvas.sortingOrder = 100; // Always above gameplay & HUD canvases

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // Fullscreen dark atmospheric backdrop
        GameObject bgObj = CreateUIObject("Backdrop", canvasObj.transform);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        StretchFull(bgRt);

        backdropImage = bgObj.AddComponent<Image>();
        backdropImage.color = new Color(0.04f, 0.05f, 0.08f, 0.8f);
        backdropGroup = bgObj.AddComponent<CanvasGroup>();

        // Floating embers layer
        GameObject emberObj = CreateUIObject("Embers", bgObj.transform);
        emberContainer = emberObj.GetComponent<RectTransform>();
        StretchFull(emberContainer);
        SpawnEmbers(22);

        // Build the 3 modal cards
        BuildStartMenuPanel(canvasObj.transform);
        BuildPauseMenuPanel(canvasObj.transform);
        BuildGameOverPanel(canvasObj.transform);
    }

    private void SpawnEmbers(int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject eObj = CreateUIObject($"Ember_{i}", emberContainer);
            RectTransform rt = eObj.GetComponent<RectTransform>();
            float size = Random.Range(10f, 28f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(Random.Range(-920f, 920f), Random.Range(-540f, 540f));

            Image img = eObj.AddComponent<Image>();
            img.sprite = softCircleSprite;
            img.raycastTarget = false;

            embers.Add(new EmberParticle
            {
                rect = rt,
                img = img,
                velocity = new Vector2(Random.Range(-10f, 10f), Random.Range(28f, 72f)),
                baseAlpha = Random.Range(0.18f, 0.55f),
                phase = Random.Range(0f, Mathf.PI * 2f)
            });
        }
    }

    private void BuildStartMenuPanel(Transform parent)
    {
        startPanel = CreateCardPanel("StartMenuPanel", parent, new Vector2(760f, 650f), new Color(0.08f, 0.09f, 0.13f, 0.96f), new Color(1f, 0.55f, 0.12f, 0.9f), out startGroup);

        // Title container (pulsing)
        GameObject titleWrap = CreateUIObject("TitleBadge", startPanel);
        titleBadgeRect = titleWrap.GetComponent<RectTransform>();
        SetTopAnchored(titleBadgeRect, -38f, new Vector2(680f, 130f));

        CreateLabel(titleBadgeRect, "SubTag", "SUPERVIVENCIA ISOMÉTRICA DE HORDAS", 19f, new Color(1f, 0.65f, 0.2f), FontStyles.Bold, new Vector2(0f, -8f), new Vector2(660f, 30f));
        CreateLabel(titleBadgeRect, "MainTitle", "MAMBO: ZOMBIE SHOOTER", 46f, Color.white, FontStyles.Bold, new Vector2(0f, -46f), new Vector2(700f, 75f));

        // Record pill
        GameObject recPill = CreateUIObject("RecordPill", startPanel);
        RectTransform recRt = recPill.GetComponent<RectTransform>();
        SetTopAnchored(recRt, -175f, new Vector2(560f, 46f));
        Image recBg = recPill.AddComponent<Image>();
        recBg.sprite = roundedButtonSprite;
        recBg.type = Image.Type.Sliced;
        recBg.color = new Color(0.14f, 0.16f, 0.22f, 0.95f);

        startRecordText = CreateLabel(recRt, "RecordText", "MEJOR RONDA: 1   |   RÉCORD BAJAS: 0", 20f, new Color(1f, 0.86f, 0.38f), FontStyles.Bold, Vector2.zero, new Vector2(540f, 46f), true);

        // Action buttons
        CreateStyledButton(startPanel, "BtnPlay", "JUGAR AHORA", new Vector2(0f, -250f), new Vector2(420f, 68f),
            new Color(0.92f, 0.36f, 0.12f), new Color(1f, 0.48f, 0.18f), 28f, OnPlayButtonClicked);

        CreateStyledButton(startPanel, "BtnControls", "VER CONTROLES", new Vector2(0f, -334f), new Vector2(420f, 56f),
            new Color(0.18f, 0.21f, 0.29f), new Color(0.26f, 0.30f, 0.42f), 22f, ToggleControlsHint);

        CreateStyledButton(startPanel, "BtnQuit", "SALIR DEL JUEGO", new Vector2(0f, -404f), new Vector2(420f, 56f),
            new Color(0.32f, 0.12f, 0.15f), new Color(0.46f, 0.16f, 0.2f), 22f, QuitGame);

        // Collapsible controls box at bottom of card
        controlsHintBox = CreateUIObject("ControlsHintBox", startPanel);
        RectTransform hintRt = controlsHintBox.GetComponent<RectTransform>();
        SetTopAnchored(hintRt, -478f, new Vector2(660f, 138f));
        Image hintBg = controlsHintBox.AddComponent<Image>();
        hintBg.sprite = roundedButtonSprite;
        hintBg.type = Image.Type.Sliced;
        hintBg.color = new Color(0.05f, 0.06f, 0.09f, 0.92f);

        CreateLabel(
            hintRt,
            "ControlsText",
            "<b>PC:</b> WASD Mover  |  Clic Izq Disparar  |  Clic Der Golpe  |  R Recargar  |  Q Arma  |  E Comprar\n" +
            "<b>MÓVIL:</b> Stick Izq Mover  |  Stick Der Apuntar/Disparar  |  Swipe Der Golpe  |  Doble Tap Dash",
            17.5f,
            new Color(0.82f, 0.86f, 0.92f),
            FontStyles.Normal,
            Vector2.zero,
            new Vector2(630f, 126f),
            true
        );
        controlsHintBox.SetActive(false);
    }

    private void BuildPauseMenuPanel(Transform parent)
    {
        pausePanel = CreateCardPanel("PauseMenuPanel", parent, new Vector2(640f, 520f), new Color(0.08f, 0.1f, 0.14f, 0.97f), new Color(0.25f, 0.72f, 1f, 0.9f), out pauseGroup);

        CreateLabel(pausePanel, "PauseSub", "PARTIDA EN ESPERA", 19f, new Color(0.45f, 0.8f, 1f), FontStyles.Bold, new Vector2(0f, -42f), new Vector2(560f, 30f));
        CreateLabel(pausePanel, "PauseTitle", "JUEGO PAUSADO", 42f, Color.white, FontStyles.Bold, new Vector2(0f, -76f), new Vector2(580f, 62f));

        // Stats box
        GameObject statsBox = CreateUIObject("PauseStatsBox", pausePanel);
        RectTransform statsRt = statsBox.GetComponent<RectTransform>();
        SetTopAnchored(statsRt, -155f, new Vector2(520f, 86f));
        Image statsBg = statsBox.AddComponent<Image>();
        statsBg.sprite = roundedButtonSprite;
        statsBg.type = Image.Type.Sliced;
        statsBg.color = new Color(0.13f, 0.15f, 0.21f, 0.95f);

        pauseStatsText = CreateLabel(statsRt, "StatsTxt", "", 21f, Color.white, FontStyles.Bold, Vector2.zero, new Vector2(490f, 78f), true);

        CreateStyledButton(pausePanel, "BtnResume", "CONTINUAR", new Vector2(0f, -268f), new Vector2(390f, 64f),
            new Color(0.16f, 0.62f, 0.36f), new Color(0.22f, 0.76f, 0.45f), 26f, ResumeGame);

        CreateStyledButton(pausePanel, "BtnRestart", "REINICIAR PARTIDA", new Vector2(0f, -346f), new Vector2(390f, 56f),
            new Color(0.20f, 0.24f, 0.34f), new Color(0.28f, 0.34f, 0.46f), 22f, RestartMatch);

        CreateStyledButton(pausePanel, "BtnMainMenu", "MENÚ PRINCIPAL", new Vector2(0f, -416f), new Vector2(390f, 56f),
            new Color(0.36f, 0.14f, 0.17f), new Color(0.50f, 0.18f, 0.22f), 22f, ReturnToMainMenu);
    }

    private void BuildGameOverPanel(Transform parent)
    {
        gameOverPanel = CreateCardPanel("GameOverPanel", parent, new Vector2(680f, 560f), new Color(0.10f, 0.06f, 0.08f, 0.97f), new Color(0.95f, 0.2f, 0.22f, 0.95f), out gameOverGroup);

        GameObject goHeader = CreateUIObject("GameOverHeader", gameOverPanel);
        gameOverTitleRect = goHeader.GetComponent<RectTransform>();
        SetTopAnchored(gameOverTitleRect, -38f, new Vector2(620f, 110f));

        CreateLabel(gameOverTitleRect, "GoSub", "FIN DE LA SUPERVIVENCIA", 19f, new Color(1f, 0.45f, 0.45f), FontStyles.Bold, new Vector2(0f, -6f), new Vector2(580f, 28f));
        CreateLabel(gameOverTitleRect, "GoTitle", "¡HAS CAÍDO!", 48f, new Color(1f, 0.28f, 0.28f), FontStyles.Bold, new Vector2(0f, -42f), new Vector2(600f, 70f));

        // New Record Badge
        newRecordBadge = CreateUIObject("NewRecordBadge", gameOverPanel);
        RectTransform badgeRt = newRecordBadge.GetComponent<RectTransform>();
        SetTopAnchored(badgeRt, -150f, new Vector2(280f, 38f));
        Image badgeBg = newRecordBadge.AddComponent<Image>();
        badgeBg.sprite = roundedButtonSprite;
        badgeBg.type = Image.Type.Sliced;
        badgeBg.color = new Color(0.85f, 0.58f, 0.08f, 0.95f);
        CreateLabel(badgeRt, "BadgeTxt", "¡NUEVO RÉCORD!", 19f, Color.white, FontStyles.Bold, Vector2.zero, new Vector2(260f, 36f), true);

        // Summary box
        GameObject statsBox = CreateUIObject("GameOverStatsBox", gameOverPanel);
        RectTransform statsRt = statsBox.GetComponent<RectTransform>();
        SetTopAnchored(statsRt, -202f, new Vector2(540f, 138f));
        Image statsBg = statsBox.AddComponent<Image>();
        statsBg.sprite = roundedButtonSprite;
        statsBg.type = Image.Type.Sliced;
        statsBg.color = new Color(0.15f, 0.09f, 0.11f, 0.95f);

        gameOverStatsText = CreateLabel(statsRt, "GoStatsTxt", "", 23f, Color.white, FontStyles.Bold, Vector2.zero, new Vector2(500f, 124f), true);

        CreateStyledButton(gameOverPanel, "BtnRetry", "REINTENTAR", new Vector2(0f, -366f), new Vector2(400f, 66f),
            new Color(0.88f, 0.24f, 0.22f), new Color(1f, 0.34f, 0.30f), 27f, RestartMatch);

        CreateStyledButton(gameOverPanel, "BtnGoMenu", "MENÚ PRINCIPAL", new Vector2(0f, -448f), new Vector2(400f, 56f),
            new Color(0.22f, 0.18f, 0.24f), new Color(0.32f, 0.26f, 0.35f), 22f, ReturnToMainMenu);
    }

    private void BuildHUDPauseButton()
    {
        UIManager ui = FindObjectOfType<UIManager>();
        Transform hudParent = (ui != null && ui.scoreText != null) ? ui.scoreText.transform.parent : null;
        if (hudParent == null) return;

        hudPauseBtnObj = CreateUIObject("HUDPauseButton", hudParent);
        hudPauseBtnObj.transform.SetAsLastSibling();

        RectTransform rt = hudPauseBtnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-225f, -18f);
        rt.sizeDelta = new Vector2(48f, 48f);

        Image bg = hudPauseBtnObj.AddComponent<Image>();
        bg.sprite = roundedButtonSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.12f, 0.14f, 0.2f, 0.88f);

        Button btn = hudPauseBtnObj.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(PauseGame);

        MenuButtonAnimator anim = hudPauseBtnObj.AddComponent<MenuButtonAnimator>();
        anim.Configure(bg, new Color(0.12f, 0.14f, 0.2f, 0.88f), new Color(0.24f, 0.3f, 0.42f, 0.98f));

        CreateLabel(rt, "PauseIcon", "||", 24f, Color.white, FontStyles.Bold, Vector2.zero, new Vector2(48f, 48f), true);
    }

    // =========================================================================
    // UI BUILDER HELPERS
    // =========================================================================

    private RectTransform CreateCardPanel(string name, Transform parent, Vector2 size, Color cardColor, Color accentColor, out CanvasGroup group)
    {
        GameObject panelObj = CreateUIObject(name, parent);
        RectTransform rt = panelObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;

        Image cardImg = panelObj.AddComponent<Image>();
        cardImg.sprite = roundedCardSprite;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = cardColor;

        group = panelObj.AddComponent<CanvasGroup>();

        // Glowing top accent bar
        GameObject accent = CreateUIObject("TopAccent", rt);
        RectTransform accRt = accent.GetComponent<RectTransform>();
        SetTopAnchored(accRt, -10f, new Vector2(size.x - 44f, 6f));
        Image accImg = accent.AddComponent<Image>();
        accImg.sprite = roundedButtonSprite;
        accImg.type = Image.Type.Sliced;
        accImg.color = accentColor;
        accImg.raycastTarget = false;

        return rt;
    }

    private Button CreateStyledButton(Transform parent, string name, string label, Vector2 topOffset, Vector2 size, Color baseColor, Color hoverColor, float fontSize, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = topOffset - new Vector2(0f, size.y * 0.5f);
        rt.sizeDelta = size;

        Image img = btnObj.AddComponent<Image>();
        img.sprite = roundedButtonSprite;
        img.type = Image.Type.Sliced;
        img.color = baseColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        MenuButtonAnimator anim = btnObj.AddComponent<MenuButtonAnimator>();
        anim.Configure(img, baseColor, hoverColor);

        CreateLabel(rt, "Label", label, fontSize, Color.white, FontStyles.Bold, Vector2.zero, size, true);
        return btn;
    }

    private TextMeshProUGUI CreateLabel(Transform parent, string name, string content, float fontSize, Color color, FontStyles style, Vector2 topOffset, Vector2 size, bool centerInParent = false)
    {
        GameObject txtObj = CreateUIObject(name, parent);
        RectTransform rt = txtObj.GetComponent<RectTransform>();

        if (centerInParent)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = topOffset;
        }
        else
        {
            SetTopAnchored(rt, topOffset.y, size);
        }

        rt.sizeDelta = size;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null)
        {
            tmp.font = sharedFont;
        }
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.layer = 5; // UI Layer
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void SetTopAnchored(RectTransform rt, float yOffset, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, yOffset);
        rt.sizeDelta = size;
    }
}

public class MenuButtonAnimator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Image targetImage;
    private Color normalColor = Color.white;
    private Color hoverColor = Color.white;
    private bool isHovered = false;
    private bool isPressed = false;
    private Vector3 currentScale = Vector3.one;

    public void Configure(Image img, Color baseCol, Color hoverCol)
    {
        targetImage = img;
        normalColor = baseCol;
        hoverColor = hoverCol;
    }

    void OnEnable()
    {
        isHovered = false;
        isPressed = false;
        currentScale = Vector3.one;
        transform.localScale = Vector3.one;
        if (targetImage != null) targetImage.color = normalColor;
    }

    void Update()
    {
        float targetFactor = isPressed ? 0.94f : (isHovered ? 1.05f : 1.0f);
        Vector3 desiredScale = Vector3.one * targetFactor;
        currentScale = Vector3.Lerp(currentScale, desiredScale, Mathf.Clamp01(Time.unscaledDeltaTime * 16f));
        transform.localScale = currentScale;

        if (targetImage != null)
        {
            Color desiredColor = isHovered || isPressed ? hoverColor : normalColor;
            targetImage.color = Color.Lerp(targetImage.color, desiredColor, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
        }
    }

    public void OnPointerEnter(PointerEventData eventData) => isHovered = true;
    public void OnPointerExit(PointerEventData eventData) { isHovered = false; isPressed = false; }
    public void OnPointerDown(PointerEventData eventData) => isPressed = true;
    public void OnPointerUp(PointerEventData eventData) => isPressed = false;
}
