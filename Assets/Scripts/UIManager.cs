using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DefaultExecutionOrder(200)]
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("UI Components")]
    public Slider healthSlider;
    public TextMeshProUGUI healthValueText; // Auto-created inside healthSlider if left unassigned
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI roundText;
    public TextMeshProUGUI announcementText; // For alerts like "RESTING (3s)" or "BOSS ROUND!"

    [Header("Weapon & Interaction HUD")]
    public TextMeshProUGUI ammoText;              // Auto-created under HUDCanvas if left unassigned
    public TextMeshProUGUI interactionPromptText; // Auto-created at bottom-center if left unassigned

    [Header("Mobile Action Buttons (Auto-linked / Auto-created)")]
    public Button reloadButton;
    public Button switchWeaponButton;
    public Button grenadeButton;

    [Header("Dash Cooldown HUD")]
    public Image dashCooldownImage; // Image component with Fill Method set to Radial/Horizontal

    [Header("Active Perk Icons")]
    public GameObject greenIcon;
    public GameObject blueIcon;
    public GameObject yellowIcon;
    public GameObject redIcon;
    public GameObject purpleIcon;

    [Header("Active Perk Level Texts (Optional)")]
    public TextMeshProUGUI greenLevelText;
    public TextMeshProUGUI blueLevelText;
    public TextMeshProUGUI yellowLevelText;
    public TextMeshProUGUI redLevelText;
    public TextMeshProUGUI purpleLevelText;

    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private PlayerCombat playerCombat;
    private PlayerWeaponManager weaponManager;
    private WaveManager waveManager;
    private Image healthFillImage;

    // Safe Area & Overhead Reload Indicator state
    private Canvas hudCanvas;
    private RectTransform hudCanvasRect;
    private RectTransform safeAreaRect;
    private Rect lastSafeArea = Rect.zero;
    private int lastScreenWidth = 0;
    private int lastScreenHeight = 0;

    private RectTransform overheadReloadRoot;
    private Image overheadReloadFill;
    private Material sharedOutlineFontMaterial;
    private static Sprite s_ringSprite;

    // Interaction prompt & temporary feedback state
    private UnityEngine.Object activePromptSource;
    private string currentStationPrompt = "";
    private float feedbackTimer = 0f;
    private string feedbackMessage = "";
    private Color feedbackColor = Color.white;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (sharedOutlineFontMaterial != null)
        {
            Destroy(sharedOutlineFontMaterial);
            sharedOutlineFontMaterial = null;
        }
    }

    void Start()
    {
        // Automatically find game state references in the scene
        playerHealth = FindObjectOfType<PlayerHealth>();
        playerMovement = FindObjectOfType<PlayerMovement>();
        playerCombat = FindObjectOfType<PlayerCombat>();
        weaponManager = FindObjectOfType<PlayerWeaponManager>();
        waveManager = FindObjectOfType<WaveManager>();

        ConfigureResponsiveHUDLayout();
        EnsureAmmoTextExists();
        EnsureInteractionPromptExists();
        EnsureOverheadReloadIndicatorExists();
        EnsureMobileActionButtons();
        GameMenuController.EnsureExists(scoreText != null ? scoreText.font : null);

        if (announcementText != null)
        {
            announcementText.gameObject.SetActive(false);
        }

        if (interactionPromptText != null)
        {
            interactionPromptText.gameObject.SetActive(false);
        }

        // Turn off perk icons and level texts initially
        if (greenIcon != null) greenIcon.SetActive(false);
        if (blueIcon != null) blueIcon.SetActive(false);
        if (yellowIcon != null) yellowIcon.SetActive(false);
        if (redIcon != null) redIcon.SetActive(false);
        if (purpleIcon != null) purpleIcon.SetActive(false);

        if (greenLevelText != null) greenLevelText.gameObject.SetActive(false);
        if (blueLevelText != null) blueLevelText.gameObject.SetActive(false);
        if (yellowLevelText != null) yellowLevelText.gameObject.SetActive(false);
        if (redLevelText != null) redLevelText.gameObject.SetActive(false);
        if (purpleLevelText != null) purpleLevelText.gameObject.SetActive(false);
    }

    void Update()
    {
        // 0. REFRESH MOBILE SAFE AREA IF SCREEN / ORIENTATION CHANGED
        RefreshSafeAreaIfNeeded();

        // 1. UPDATE HEALTH BAR & NUMERIC HP
        if (playerHealth != null && healthSlider != null)
        {
            healthSlider.maxValue = playerHealth.maxHealth;
            healthSlider.value = playerHealth.currentHealth;

            float hpPct = playerHealth.maxHealth > 0f
                ? Mathf.Clamp01(playerHealth.currentHealth / playerHealth.maxHealth)
                : 0f;

            if (healthFillImage != null)
            {
                if (hpPct > 0.55f)
                    healthFillImage.color = new Color(0.20f, 0.84f, 0.42f, 0.96f);
                else if (hpPct > 0.28f)
                    healthFillImage.color = new Color(0.96f, 0.66f, 0.16f, 0.96f);
                else
                    healthFillImage.color = new Color(0.92f, 0.23f, 0.23f, 0.96f);
            }

            if (healthValueText != null)
            {
                int curHp = Mathf.CeilToInt(Mathf.Max(0f, playerHealth.currentHealth));
                int maxHp = Mathf.RoundToInt(playerHealth.maxHealth);
                healthValueText.text = $"HP  {curHp} / {maxHp}";
            }
        }

        // 2. UPDATE SCORE
        if (ScoreManager.Instance != null && scoreText != null)
        {
            scoreText.text = $"${ScoreManager.Instance.Points} PTS";
        }

        // 2.2 UPDATE WEAPON & AMMO HUD
        UpdateWeaponHUD();

        // 2.3 UPDATE MOBILE BUTTON VISIBILITY
        UpdateMobileButtons();

        // 2.4 UPDATE INTERACTION PROMPT / FEEDBACK
        UpdateInteractionHUD();

        // 2.5 UPDATE DASH COOLDOWN HUD
        if (dashCooldownImage != null && playerMovement != null)
        {
            dashCooldownImage.fillAmount = playerMovement.DashCooldownPct;
        }

        // 2.6 UPDATE ACTIVE PERKS AND THEIR LEVELS
        UpdatePerkUI(greenIcon, greenLevelText, playerHealth != null ? playerHealth.greenPerkLevel : 0);
        UpdatePerkUI(blueIcon, blueLevelText, playerMovement != null ? playerMovement.bluePerkLevel : 0);
        UpdatePerkUI(yellowIcon, yellowLevelText, playerHealth != null ? playerHealth.yellowPerkLevel : 0);
        UpdatePerkUI(redIcon, redLevelText, playerCombat != null ? playerCombat.redPerkLevel : 0);
        UpdatePerkUI(purpleIcon, purpleLevelText, playerCombat != null ? playerCombat.purplePerkLevel : 0);

        // 3. UPDATE ROUND & ANNOUNCEMENTS
        if (waveManager != null)
        {
            if (roundText != null)
            {
                roundText.text = $"ROUND: {waveManager.currentRound}";
            }

            if (announcementText != null)
            {
                if (waveManager.IsResting)
                {
                    announcementText.gameObject.SetActive(true);
                    float remainingTime = Mathf.Max(0f, waveManager.RestTime - waveManager.Timer);
                    announcementText.text = $"NEXT ROUND IN: {remainingTime:F1}s";
                    announcementText.color = new Color(1f, 0.86f, 0.32f);
                }
                else if (waveManager.currentRound % 5 == 0)
                {
                    announcementText.gameObject.SetActive(true);
                    announcementText.text = "WARNING! GIANT MINIBOSS ROUND";
                    announcementText.color = new Color(1f, 0.35f, 0.35f);
                }
                else
                {
                    announcementText.gameObject.SetActive(false);
                }
            }
        }
    }

    void LateUpdate()
    {
        UpdateOverheadReloadIndicator();
    }

    public void ShowInteractionPrompt(string message, UnityEngine.Object source)
    {
        activePromptSource = source;
        currentStationPrompt = message;
    }

    public void ShowInteractionFeedback(string message, Color color, float duration = 1.3f)
    {
        feedbackMessage = message;
        feedbackColor = color;
        feedbackTimer = duration;
    }

    public void HideInteractionPrompt(UnityEngine.Object source)
    {
        if (source == null || activePromptSource == source)
        {
            activePromptSource = null;
            currentStationPrompt = "";
        }
    }

    private void UpdateInteractionHUD()
    {
        if (interactionPromptText == null) return;

        if (feedbackTimer > 0f)
        {
            feedbackTimer -= Time.deltaTime;
            interactionPromptText.gameObject.SetActive(true);
            interactionPromptText.text = feedbackMessage;
            interactionPromptText.color = feedbackColor;
            return;
        }

        if (activePromptSource != null && !string.IsNullOrEmpty(currentStationPrompt))
        {
            interactionPromptText.gameObject.SetActive(true);
            interactionPromptText.text = currentStationPrompt;
            interactionPromptText.color = new Color(1f, 0.95f, 0.6f);
        }
        else
        {
            interactionPromptText.gameObject.SetActive(false);
        }
    }

    private Transform GetHUDRootTransform()
    {
        if (safeAreaRect != null)
        {
            return safeAreaRect;
        }

        if (scoreText != null && scoreText.transform.parent != null)
        {
            return scoreText.transform.parent;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        return canvas != null ? canvas.transform : transform.parent;
    }

    private void ConfigureResponsiveHUDLayout()
    {
        hudCanvas = (scoreText != null ? scoreText.GetComponentInParent<Canvas>() : null) ?? GetComponentInParent<Canvas>();
        if (hudCanvas != null)
        {
            hudCanvasRect = hudCanvas.GetComponent<RectTransform>();
            CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            EnsureSafeAreaContainer();
        }

        Transform hudRoot = GetHUDRootTransform();

        // 1. Enlarge and style Health Bar + numeric HP readout (Top-Left, clear of playfield)
        if (healthSlider != null)
        {
            // Display-only bar: disable interaction without the grey "disabled" color tint
            healthSlider.transition = Selectable.Transition.None;
            healthSlider.interactable = false;
            RectTransform sliderRt = healthSlider.GetComponent<RectTransform>();
            if (sliderRt != null)
            {
                sliderRt.anchorMin = new Vector2(0f, 1f);
                sliderRt.anchorMax = new Vector2(0f, 1f);
                sliderRt.pivot = new Vector2(0f, 1f);
                sliderRt.anchoredPosition = new Vector2(36f, -26f);
                sliderRt.sizeDelta = new Vector2(370f, 38f);
            }

            if (healthSlider.handleRect != null)
            {
                healthSlider.handleRect.gameObject.SetActive(false);
            }

            Transform bg = healthSlider.transform.Find("Background");
            if (bg != null)
            {
                RectTransform bgRt = bg.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.anchorMin = Vector2.zero;
                    bgRt.anchorMax = Vector2.one;
                    bgRt.offsetMin = Vector2.zero;
                    bgRt.offsetMax = Vector2.zero;
                }
                Image bgImg = bg.GetComponent<Image>();
                if (bgImg != null) bgImg.color = new Color(0.05f, 0.08f, 0.14f, 0.88f);
            }

            if (healthSlider.fillRect != null)
            {
                RectTransform fillArea = healthSlider.fillRect.parent as RectTransform;
                if (fillArea != null)
                {
                    fillArea.anchorMin = Vector2.zero;
                    fillArea.anchorMax = Vector2.one;
                    fillArea.offsetMin = new Vector2(4f, 4f);
                    fillArea.offsetMax = new Vector2(-4f, -4f);
                }
                healthSlider.fillRect.offsetMin = Vector2.zero;
                healthSlider.fillRect.offsetMax = Vector2.zero;
                healthFillImage = healthSlider.fillRect.GetComponent<Image>();
            }

            if (healthValueText == null)
            {
                GameObject hpTxtObj = new GameObject("HealthValueText");
                hpTxtObj.layer = healthSlider.gameObject.layer;
                hpTxtObj.transform.SetParent(healthSlider.transform, false);

                RectTransform hpRt = hpTxtObj.AddComponent<RectTransform>();
                hpRt.anchorMin = Vector2.zero;
                hpRt.anchorMax = Vector2.one;
                hpRt.offsetMin = new Vector2(12f, 0f);
                hpRt.offsetMax = new Vector2(-12f, 0f);

                healthValueText = hpTxtObj.AddComponent<TextMeshProUGUI>();
                if (scoreText != null && scoreText.font != null)
                {
                    healthValueText.font = scoreText.font;
                }
                healthValueText.fontSize = 24f;
                healthValueText.fontStyle = FontStyles.Bold;
                healthValueText.alignment = TextAlignmentOptions.Center;
                healthValueText.color = Color.white;
                healthValueText.raycastTarget = false;
                EnsureReadableOutline(healthValueText);
            }

            // Stack PerksHUD cleanly right beneath the enlarged HealthSlider so they never overlap
            if (hudRoot != null)
            {
                Transform perksHud = hudRoot.Find("PerksHUD");
                if (perksHud != null)
                {
                    RectTransform perksRt = perksHud.GetComponent<RectTransform>();
                    if (perksRt != null)
                    {
                        perksRt.anchorMin = new Vector2(0f, 1f);
                        perksRt.anchorMax = new Vector2(0f, 1f);
                        perksRt.pivot = new Vector2(0f, 1f);
                        perksRt.anchoredPosition = new Vector2(36f, -74f);
                        perksRt.localScale = Vector3.one * 1.2f;
                    }
                }
            }
        }

        // 2. Enlarge and style Money / Score Text (Top-Right)
        if (scoreText != null)
        {
            RectTransform scoreRt = scoreText.GetComponent<RectTransform>();
            if (scoreRt != null)
            {
                scoreRt.anchorMin = new Vector2(1f, 1f);
                scoreRt.anchorMax = new Vector2(1f, 1f);
                scoreRt.pivot = new Vector2(1f, 1f);
                scoreRt.anchoredPosition = new Vector2(-36f, -22f);
                scoreRt.sizeDelta = new Vector2(460f, 58f);
            }
            scoreText.fontSize = 46f;
            scoreText.fontStyle = FontStyles.Bold;
            scoreText.alignment = TextAlignmentOptions.TopRight;
            scoreText.overflowMode = TextOverflowModes.Overflow;
            scoreText.color = new Color(0.36f, 0.96f, 0.56f);
            scoreText.raycastTarget = false;
            EnsureReadableOutline(scoreText);
        }

        // 3. Enlarge and style Round & Announcement Texts (Top-Center)
        if (roundText != null)
        {
            RectTransform roundRt = roundText.GetComponent<RectTransform>();
            if (roundRt != null)
            {
                roundRt.anchorMin = new Vector2(0.5f, 1f);
                roundRt.anchorMax = new Vector2(0.5f, 1f);
                roundRt.pivot = new Vector2(0.5f, 1f);
                roundRt.anchoredPosition = new Vector2(0f, -20f);
                roundRt.sizeDelta = new Vector2(440f, 56f);
            }
            roundText.fontSize = 42f;
            roundText.fontStyle = FontStyles.Bold;
            roundText.alignment = TextAlignmentOptions.Top;
            roundText.overflowMode = TextOverflowModes.Overflow;
            roundText.color = new Color(0.93f, 0.96f, 1f);
            roundText.raycastTarget = false;
            EnsureReadableOutline(roundText);
        }

        if (announcementText != null)
        {
            RectTransform annRt = announcementText.GetComponent<RectTransform>();
            if (annRt != null)
            {
                annRt.anchorMin = new Vector2(0.5f, 1f);
                annRt.anchorMax = new Vector2(0.5f, 1f);
                annRt.pivot = new Vector2(0.5f, 1f);
                annRt.anchoredPosition = new Vector2(0f, -72f);
                annRt.sizeDelta = new Vector2(780f, 56f);
            }
            announcementText.fontSize = 32f;
            announcementText.fontStyle = FontStyles.Bold;
            announcementText.alignment = TextAlignmentOptions.Top;
            announcementText.overflowMode = TextOverflowModes.Overflow;
            announcementText.raycastTarget = false;
            EnsureReadableOutline(announcementText);
        }

        // 4. Slightly enlarge Dash Cooldown icon while keeping it tucked on left margin
        if (dashCooldownImage != null)
        {
            Transform dashRoot = dashCooldownImage.transform.parent != null && dashCooldownImage.transform.parent.name == "DashIcon"
                ? dashCooldownImage.transform.parent
                : dashCooldownImage.transform;
            RectTransform dashRt = dashRoot.GetComponent<RectTransform>();
            if (dashRt != null)
            {
                dashRt.sizeDelta = new Vector2(66f, 66f);
            }
        }
    }

    private void EnsureReadableOutline(TextMeshProUGUI tmp)
    {
        if (tmp == null) return;

        if (sharedOutlineFontMaterial == null)
        {
            Material baseMat = tmp.fontSharedMaterial;
            if (baseMat == null && scoreText != null)
            {
                baseMat = scoreText.fontSharedMaterial;
            }
            if (baseMat == null) return;

            sharedOutlineFontMaterial = new Material(baseMat);
            sharedOutlineFontMaterial.EnableKeyword("OUTLINE_ON");
            sharedOutlineFontMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.20f);
            sharedOutlineFontMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(8, 12, 22, 235));
        }

        if (tmp.font != null && scoreText != null && tmp.font == scoreText.font)
        {
            tmp.fontSharedMaterial = sharedOutlineFontMaterial;
        }
    }

    private void EnsureAmmoTextExists()
    {
        if (ammoText == null)
        {
            Transform parentTransform = GetHUDRootTransform();
            if (parentTransform == null) return;

            GameObject ammoObj = new GameObject("AmmoText");
            ammoObj.layer = parentTransform.gameObject.layer;
            ammoObj.transform.SetParent(parentTransform, false);

            ammoObj.AddComponent<RectTransform>();
            ammoText = ammoObj.AddComponent<TextMeshProUGUI>();
            if (scoreText != null && scoreText.font != null)
            {
                ammoText.font = scoreText.font;
            }
        }

        RectTransform rt = ammoText.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-36f, -82f);
            rt.sizeDelta = new Vector2(460f, 92f);
        }

        ammoText.fontSize = 32f;
        ammoText.fontStyle = FontStyles.Bold;
        ammoText.alignment = TextAlignmentOptions.TopRight;
        ammoText.overflowMode = TextOverflowModes.Overflow;
        ammoText.raycastTarget = false;
        ammoText.color = Color.white;
        EnsureReadableOutline(ammoText);
    }

    private void EnsureInteractionPromptExists()
    {
        if (interactionPromptText == null)
        {
            Transform parentTransform = GetHUDRootTransform();
            if (parentTransform == null) return;

            GameObject promptObj = new GameObject("InteractionPromptText");
            promptObj.layer = parentTransform.gameObject.layer;
            promptObj.transform.SetParent(parentTransform, false);

            promptObj.AddComponent<RectTransform>();
            interactionPromptText = promptObj.AddComponent<TextMeshProUGUI>();
            if (scoreText != null && scoreText.font != null)
            {
                interactionPromptText.font = scoreText.font;
            }
        }

        RectTransform rt = interactionPromptText.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 64f);
            rt.sizeDelta = new Vector2(920f, 84f);
        }

        interactionPromptText.fontSize = 34f;
        interactionPromptText.fontStyle = FontStyles.Bold;
        interactionPromptText.alignment = TextAlignmentOptions.Bottom;
        interactionPromptText.overflowMode = TextOverflowModes.Overflow;
        interactionPromptText.raycastTarget = false;
        interactionPromptText.color = new Color(1f, 0.95f, 0.6f);
        EnsureReadableOutline(interactionPromptText);
    }

    private void EnsureSafeAreaContainer()
    {
        if (hudCanvas == null || safeAreaRect != null) return;

        Transform existing = hudCanvas.transform.Find("SafeAreaContainer");
        if (existing != null)
        {
            safeAreaRect = existing.GetComponent<RectTransform>();
        }
        else
        {
            GameObject safeObj = new GameObject("SafeAreaContainer");
            safeObj.layer = hudCanvas.gameObject.layer;
            safeObj.transform.SetParent(hudCanvas.transform, false);
            safeAreaRect = safeObj.AddComponent<RectTransform>();
            safeAreaRect.anchorMin = Vector2.zero;
            safeAreaRect.anchorMax = Vector2.one;
            safeAreaRect.offsetMin = Vector2.zero;
            safeAreaRect.offsetMax = Vector2.zero;

            // Move existing HUD elements inside SafeAreaContainer (keep UIManager itself on Canvas root)
            int childCount = hudCanvas.transform.childCount;
            Transform[] children = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
            {
                children[i] = hudCanvas.transform.GetChild(i);
            }

            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                if (child == safeAreaRect || child == transform) continue;
                child.SetParent(safeAreaRect, false);
            }
        }

        RefreshSafeAreaIfNeeded();
    }

    private void RefreshSafeAreaIfNeeded()
    {
        if (safeAreaRect == null || Screen.width <= 0 || Screen.height <= 0) return;

        Rect safe = Screen.safeArea;
        if (safe == lastSafeArea && Screen.width == lastScreenWidth && Screen.height == lastScreenHeight)
        {
            return;
        }

        lastSafeArea = safe;
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;

        Vector2 anchorMin = safe.position;
        Vector2 anchorMax = safe.position + safe.size;
        anchorMin.x /= Screen.width;
        anchorMin.y /= Screen.height;
        anchorMax.x /= Screen.width;
        anchorMax.y /= Screen.height;

        safeAreaRect.anchorMin = anchorMin;
        safeAreaRect.anchorMax = anchorMax;
        safeAreaRect.offsetMin = Vector2.zero;
        safeAreaRect.offsetMax = Vector2.zero;
    }

    private void EnsureOverheadReloadIndicatorExists()
    {
        if (overheadReloadRoot != null || hudCanvas == null) return;

        Sprite ring = GetOrCreateRingSprite();

        GameObject rootObj = new GameObject("OverheadReloadIndicator");
        rootObj.layer = hudCanvas.gameObject.layer;
        rootObj.transform.SetParent(hudCanvas.transform, false);

        overheadReloadRoot = rootObj.AddComponent<RectTransform>();
        overheadReloadRoot.anchorMin = new Vector2(0.5f, 0.5f);
        overheadReloadRoot.anchorMax = new Vector2(0.5f, 0.5f);
        overheadReloadRoot.pivot = new Vector2(0.5f, 0.5f);
        overheadReloadRoot.sizeDelta = new Vector2(54f, 54f);

        Image bgImg = rootObj.AddComponent<Image>();
        bgImg.sprite = ring;
        bgImg.color = new Color(0.04f, 0.07f, 0.13f, 0.82f);
        bgImg.raycastTarget = false;

        GameObject fillObj = new GameObject("Fill");
        fillObj.layer = hudCanvas.gameObject.layer;
        fillObj.transform.SetParent(rootObj.transform, false);

        RectTransform fillRt = fillObj.AddComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        overheadReloadFill = fillObj.AddComponent<Image>();
        overheadReloadFill.sprite = ring;
        overheadReloadFill.type = Image.Type.Filled;
        overheadReloadFill.fillMethod = Image.FillMethod.Radial360;
        overheadReloadFill.fillOrigin = (int)Image.Origin360.Top;
        overheadReloadFill.fillClockwise = true;
        overheadReloadFill.fillAmount = 0f;
        overheadReloadFill.color = new Color(1f, 0.82f, 0.25f);
        overheadReloadFill.raycastTarget = false;

        rootObj.SetActive(false);
    }

    private void UpdateOverheadReloadIndicator()
    {
        if (overheadReloadRoot == null || overheadReloadFill == null || hudCanvasRect == null) return;

        if (weaponManager == null || !weaponManager.IsReloading)
        {
            if (overheadReloadRoot.gameObject.activeSelf)
            {
                overheadReloadRoot.gameObject.SetActive(false);
            }
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 worldHeadPos = weaponManager.transform.position + Vector3.up * 2.35f;
        Vector3 screenPos = cam.WorldToScreenPoint(worldHeadPos);
        if (screenPos.z <= 0f)
        {
            if (overheadReloadRoot.gameObject.activeSelf)
            {
                overheadReloadRoot.gameObject.SetActive(false);
            }
            return;
        }

        Camera uiCam = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hudCanvasRect, screenPos, uiCam, out Vector2 localPt))
        {
            overheadReloadRoot.anchoredPosition = localPt;
        }

        float pct = weaponManager.ReloadProgress;
        overheadReloadFill.fillAmount = pct;
        overheadReloadFill.color = Color.Lerp(new Color(1f, 0.80f, 0.22f), new Color(0.30f, 0.96f, 0.52f), pct);

        if (!overheadReloadRoot.gameObject.activeSelf)
        {
            overheadReloadRoot.gameObject.SetActive(true);
        }
    }

    private static Sprite GetOrCreateRingSprite()
    {
        if (s_ringSprite != null) return s_ringSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float maxRadius = size * 0.5f;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float normDist = Mathf.Sqrt(dx * dx + dy * dy) / maxRadius;

                // Smooth anti-aliased hollow ring between normalized radius 0.62 and 0.95
                float innerAlpha = Mathf.SmoothStep(0.58f, 0.65f, normDist);
                float outerAlpha = 1f - Mathf.SmoothStep(0.91f, 0.98f, normDist);
                float alpha = Mathf.Clamp01(innerAlpha * outerAlpha);

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        s_ringSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return s_ringSprite;
    }

    private void EnsureMobileActionButtons()
    {
        // Auto-link existing scene buttons if not manually assigned in Inspector
        if (reloadButton == null)
        {
            GameObject reloadObj = GameObject.Find("TryReload");
            if (reloadObj != null) reloadButton = reloadObj.GetComponent<Button>();
        }

        if (switchWeaponButton == null)
        {
            GameObject switchObj = GameObject.Find("SwitchWeapon");
            if (switchObj != null) switchWeaponButton = switchObj.GetComponent<Button>();
        }

        // Auto-create Grenade mobile button (cloned from SwitchWeapon style so it sits above AimJoystick)
        if (grenadeButton == null && playerCombat != null)
        {
            if (switchWeaponButton != null)
            {
                GameObject grenadeObj = Instantiate(switchWeaponButton.gameObject, switchWeaponButton.transform.parent);
                grenadeObj.name = "ThrowGrenadeButton";
                grenadeObj.transform.SetAsLastSibling(); // Ensure it renders and receives touches above AimJoystick

                RectTransform rt = grenadeObj.GetComponent<RectTransform>();
                RectTransform switchRt = switchWeaponButton.GetComponent<RectTransform>();
                if (rt != null && switchRt != null)
                {
                    rt.anchoredPosition = switchRt.anchoredPosition + new Vector2(0f, 60f);
                }

                TextMeshProUGUI label = grenadeObj.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null)
                {
                    label.text = "Granada";
                }

                grenadeButton = grenadeObj.GetComponent<Button>();
                if (grenadeButton != null)
                {
                    grenadeButton.onClick = new Button.ButtonClickedEvent();
                    grenadeButton.onClick.AddListener(playerCombat.TryThrowGrenade);
                }
            }
            else
            {
                grenadeButton = CreateFallbackActionButton("ThrowGrenadeButton", "Granada", new Vector2(-110f, 220f), playerCombat.TryThrowGrenade);
            }
        }

        // Fallback creation if Reload / Switch buttons were removed from the scene
        if (switchWeaponButton == null && weaponManager != null)
        {
            switchWeaponButton = CreateFallbackActionButton("SwitchWeaponButton", "Cambiar arma", new Vector2(-110f, 160f), weaponManager.SwitchWeapon);
        }

        if (reloadButton == null && weaponManager != null)
        {
            reloadButton = CreateFallbackActionButton("ReloadButton", "Recargar", new Vector2(-110f, 100f), weaponManager.TryReload);
        }

        if (grenadeButton != null)
        {
            grenadeButton.gameObject.SetActive(false);
        }

        // Only restyle (size/contrast); keep each button's existing label text
        StyleMobileActionButton(reloadButton, null);
        StyleMobileActionButton(switchWeaponButton, null);
        StyleMobileActionButton(grenadeButton, null);
    }

    private void StyleMobileActionButton(Button btn, string defaultLabel)
    {
        if (btn == null) return;

        RectTransform rt = btn.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 185f), Mathf.Max(rt.sizeDelta.y, 44f));
        }

        Image bg = btn.GetComponent<Image>();
        if (bg != null)
        {
            bg.color = new Color(0.08f, 0.13f, 0.22f, 0.86f);
        }

        TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
        {
            if (!string.IsNullOrEmpty(defaultLabel))
            {
                label.text = defaultLabel;
            }
            label.fontSize = Mathf.Max(label.fontSize, 22f);
            label.fontStyle = FontStyles.Bold;
            label.color = new Color(0.92f, 0.96f, 1f);
            EnsureReadableOutline(label);
        }
    }

    private Button CreateFallbackActionButton(string objName, string labelText, Vector2 bottomRightOffset, UnityEngine.Events.UnityAction action)
    {
        Transform parentTransform = GetHUDRootTransform();
        if (parentTransform == null) return null;

        GameObject btnObj = new GameObject(objName);
        btnObj.layer = parentTransform.gameObject.layer;
        btnObj.transform.SetParent(parentTransform, false);
        btnObj.transform.SetAsLastSibling();

        RectTransform rt = btnObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = bottomRightOffset;
        rt.sizeDelta = new Vector2(160f, 36f);

        Image img = btnObj.AddComponent<Image>();
        img.color = new Color(0.15f, 0.15f, 0.15f, 0.85f);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(action);

        GameObject txtObj = new GameObject("Label");
        txtObj.layer = parentTransform.gameObject.layer;
        txtObj.transform.SetParent(btnObj.transform, false);

        RectTransform txtRt = txtObj.AddComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        if (scoreText != null && scoreText.font != null)
        {
            tmp.font = scoreText.font;
        }
        tmp.text = labelText;
        tmp.fontSize = 20f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;

        return btn;
    }

    private void UpdateMobileButtons()
    {
        if (grenadeButton != null)
        {
            bool unlockedGrenades = playerCombat != null && playerCombat.purplePerkLevel >= 2;
            if (grenadeButton.gameObject.activeSelf != unlockedGrenades)
            {
                grenadeButton.gameObject.SetActive(unlockedGrenades);
            }
        }

        if (reloadButton != null && weaponManager != null)
        {
            bool canUseReload = weaponManager.CurrentWeapon != null && !weaponManager.CurrentWeapon.isMelee;
            if (reloadButton.gameObject.activeSelf != canUseReload)
            {
                reloadButton.gameObject.SetActive(canUseReload);
            }
        }
    }

    private void UpdateWeaponHUD()
    {
        if (ammoText == null || weaponManager == null) return;

        WeaponData weapon = weaponManager.CurrentWeapon;
        if (weapon == null)
        {
            ammoText.text = "PUÑOS";
            ammoText.color = Color.white;
            return;
        }

        string nameUpper = weapon.weaponName.ToUpper();

        if (weapon.isMelee)
        {
            ammoText.text = $"{nameUpper}\nCUERPO A CUERPO";
            ammoText.color = Color.white;
            return;
        }

        int clip = weaponManager.CurrentClipAmmo;

        if (weaponManager.IsReloading)
        {
            ammoText.text = $"{nameUpper}\nRECARGANDO...";
            ammoText.color = new Color(1f, 0.85f, 0.2f);
            return;
        }

        if (weaponManager.HasInfiniteReserve)
        {
            if (clip <= 0)
            {
                ammoText.text = $"{nameUpper}\n0 / {weapon.magazineSize} (¡RECARGA!)";
                ammoText.color = new Color(1f, 0.55f, 0.15f);
            }
            else
            {
                ammoText.text = $"{nameUpper}\n{clip} / {weapon.magazineSize}";
                ammoText.color = Color.white;
            }
            return;
        }

        int reserve = weaponManager.CurrentReserveAmmo;

        if (clip <= 0 && reserve <= 0)
        {
            ammoText.text = $"{nameUpper}\n0 / 0 (SIN BALAS)";
            ammoText.color = new Color(1f, 0.3f, 0.3f);
        }
        else if (clip <= 0 && reserve > 0)
        {
            ammoText.text = $"{nameUpper}\n0 / {reserve} (¡RECARGA!)";
            ammoText.color = new Color(1f, 0.55f, 0.15f);
        }
        else if (reserve <= 0)
        {
            ammoText.text = $"{nameUpper}\n{clip} / 0 (SIN RESERVA)";
            ammoText.color = new Color(1f, 0.85f, 0.35f);
        }
        else
        {
            ammoText.text = $"{nameUpper}\n{clip} / {reserve}";
            ammoText.color = Color.white;
        }
    }

    private void UpdatePerkUI(GameObject icon, TextMeshProUGUI textComp, int level)
    {
        bool hasPerk = level > 0;
        if (icon != null)
        {
            icon.SetActive(hasPerk);
        }
        if (textComp != null)
        {
            textComp.text = GetRomanNumeral(level);
            textComp.gameObject.SetActive(hasPerk);
        }
    }

    private string GetRomanNumeral(int level)
    {
        if (level == 1) return "I";
        if (level == 2) return "II";
        if (level == 3) return "III";
        return "";
    }
}
