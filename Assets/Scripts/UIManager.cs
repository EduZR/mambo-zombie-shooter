using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("UI Components")]
    public Slider healthSlider;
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

    [Header("Neon HUD")]
    [Tooltip("Rescales the HUD canvas to 1920x1080 reference so it looks the same on every screen.")]
    public bool scaleHudWithScreen = true;

    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private PlayerCombat playerCombat;
    private PlayerWeaponManager weaponManager;
    private WaveManager waveManager;

    // Interaction prompt & temporary feedback state
    private UnityEngine.Object activePromptSource;
    private string currentStationPrompt = "";
    private float feedbackTimer = 0f;
    private string feedbackMessage = "";
    private Color feedbackColor = Color.white;

    // Neon HUD pieces built at runtime
    private Image healthFill;
    private RectTransform healthFillRect;
    private RectTransform healthTrailRect;
    private TextMeshProUGUI healthValueText;
    private Image healthOutline;
    private float healthTrailPct = 1f;
    private float healthTrailDelay;
    private float lastHealth = -1f;
    private float hitFlash;
    private Image damageVignette;

    private GameObject announcementPill;
    private Image announcementOutline;
    private GameObject interactionPill;
    private Image interactionOutline;

    private TextMeshProUGUI weaponNameText;
    private RectTransform ammoBarFill;
    private Image ammoBarImage;
    private Image ammoOutline;

    private Image dashFrame;
    private TextMeshProUGUI dashLabel;

    private int lastPoints = int.MinValue;
    private float scorePunch;
    private int lastRound = int.MinValue;
    private string lastAnnouncement;
    private int lastHealthShown = int.MinValue;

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
    }

    void Start()
    {
        // Automatically find game state references in the scene
        playerHealth = FindObjectOfType<PlayerHealth>();
        playerMovement = FindObjectOfType<PlayerMovement>();
        playerCombat = FindObjectOfType<PlayerCombat>();
        weaponManager = FindObjectOfType<PlayerWeaponManager>();
        waveManager = FindObjectOfType<WaveManager>();

        if (scoreText != null && NeonUI.FallbackFont == null)
        {
            NeonUI.FallbackFont = scoreText.font;
        }

        EnsureAmmoTextExists();
        EnsureInteractionPromptExists();
        EnsureMobileActionButtons();
        GameMenuController.EnsureExists(scoreText != null ? scoreText.font : null);

        ApplyNeonHUD();

        if (announcementText != null)
        {
            SetAnnouncementVisible(false);
        }

        if (interactionPromptText != null)
        {
            SetPromptVisible(false);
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
        // 1. UPDATE HEALTH BAR
        UpdateHealthHUD();

        // 2. UPDATE SCORE
        UpdateScoreHUD();

        // 2.2 UPDATE WEAPON & AMMO HUD
        UpdateWeaponHUD();

        // 2.3 UPDATE MOBILE BUTTON VISIBILITY
        UpdateMobileButtons();

        // 2.4 UPDATE INTERACTION PROMPT / FEEDBACK
        UpdateInteractionHUD();

        // 2.5 UPDATE DASH COOLDOWN HUD
        if (dashCooldownImage != null && playerMovement != null)
        {
            float pct = playerMovement.DashCooldownPct;
            dashCooldownImage.fillAmount = pct;

            bool ready = pct <= 0.001f;
            if (dashFrame != null)
            {
                float pulse = ready ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f) : 0.35f;
                dashFrame.color = NeonUI.WithAlpha(NeonUI.Cyan, pulse);
            }
            if (dashLabel != null)
            {
                dashLabel.color = ready ? NeonUI.Cyan : NeonUI.TextDim;
            }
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
            if (roundText != null && waveManager.currentRound != lastRound)
            {
                lastRound = waveManager.currentRound;
                roundText.text = $"<size=34%><color={NeonUI.Html(NeonUI.TextDim)}><cspace=0.45em>RONDA</cspace></color></size>\n{lastRound}";
            }

            if (announcementText != null)
            {
                if (waveManager.IsResting)
                {
                    float remainingTime = Mathf.Max(0f, waveManager.RestTime - waveManager.Timer);
                    ShowAnnouncement($"SIGUIENTE RONDA EN <color={NeonUI.Html(NeonUI.TextMain)}>{remainingTime:F1}s</color>", NeonUI.Cyan, false);
                }
                else if (waveManager.currentRound % 5 == 0)
                {
                    ShowAnnouncement("⚠  RONDA DE MINIJEFE GIGANTE  ⚠", NeonUI.Red, true);
                }
                else
                {
                    SetAnnouncementVisible(false);
                }
            }
        }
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

    // =========================================================================
    // PER-FRAME HUD UPDATES
    // =========================================================================

    private void UpdateHealthHUD()
    {
        if (playerHealth == null || healthSlider == null) return;

        float max = Mathf.Max(1f, playerHealth.maxHealth);
        float cur = Mathf.Clamp(playerHealth.currentHealth, 0f, max);
        float pct = cur / max;

        healthSlider.maxValue = playerHealth.maxHealth;
        healthSlider.value = playerHealth.currentHealth;

        float dt = Time.unscaledDeltaTime;

        // Damage flash + delayed "trail" segment that shows how much was just lost
        if (lastHealth >= 0f && cur < lastHealth - 0.01f)
        {
            hitFlash = 1f;
            healthTrailDelay = 0.35f;
        }
        lastHealth = cur;

        if (pct >= healthTrailPct)
        {
            healthTrailPct = pct;
        }
        else if (healthTrailDelay > 0f)
        {
            healthTrailDelay -= dt;
        }
        else
        {
            healthTrailPct = Mathf.MoveTowards(healthTrailPct, pct, dt * 0.6f);
        }

        if (healthTrailRect != null)
        {
            healthTrailRect.anchorMax = new Vector2(healthTrailPct, 1f);
        }

        Color barColor = pct > 0.6f
            ? Color.Lerp(NeonUI.Yellow, NeonUI.Green, (pct - 0.6f) / 0.4f)
            : Color.Lerp(NeonUI.Red, NeonUI.Yellow, Mathf.Clamp01((pct - 0.25f) / 0.35f));

        if (healthFill != null) healthFill.color = barColor;
        if (healthOutline != null) healthOutline.color = NeonUI.WithAlpha(barColor, 0.75f);

        int shown = Mathf.CeilToInt(cur);
        if (healthValueText != null && shown != lastHealthShown)
        {
            lastHealthShown = shown;
            healthValueText.text = $"{shown}<size=55%><color={NeonUI.Html(NeonUI.TextDim)}> / {Mathf.CeilToInt(max)}</color></size>";
        }
        if (healthValueText != null)
        {
            healthValueText.color = barColor;
        }

        // Red screen-edge vignette: flash on hit, heartbeat pulse when low
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 2.8f);
        if (damageVignette != null)
        {
            float low = pct < 0.35f && cur > 0f ? (0.35f - pct) / 0.35f : 0f;
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f)), 6f);
            float a = Mathf.Max(hitFlash * 0.6f, low * (0.35f + 0.4f * beat));
            damageVignette.color = NeonUI.WithAlpha(NeonUI.Red, a);
        }
    }

    private void UpdateScoreHUD()
    {
        if (ScoreManager.Instance == null || scoreText == null) return;

        int pts = ScoreManager.Instance.Points;
        if (pts != lastPoints)
        {
            if (lastPoints != int.MinValue && pts > lastPoints) scorePunch = 1f;
            lastPoints = pts;
            scoreText.text = $"<size=65%>$</size>{pts}<size=40%><color={NeonUI.Html(NeonUI.TextDim)}> PTS</color></size>";
        }

        scorePunch = Mathf.MoveTowards(scorePunch, 0f, Time.unscaledDeltaTime * 4f);
        float s = 1f + scorePunch * scorePunch * 0.18f;
        scoreText.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    private void ShowAnnouncement(string message, Color accent, bool urgent)
    {
        SetAnnouncementVisible(true);

        if (message != lastAnnouncement)
        {
            lastAnnouncement = message;
            announcementText.text = message;
        }

        float pulse = urgent ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f;
        announcementText.color = Color.Lerp(NeonUI.TextMain, accent, urgent ? pulse : 0.15f);
        if (announcementOutline != null)
        {
            announcementOutline.color = NeonUI.WithAlpha(accent, urgent ? pulse : 0.8f);
        }
    }

    private void SetAnnouncementVisible(bool visible)
    {
        GameObject target = announcementPill != null ? announcementPill : (announcementText != null ? announcementText.gameObject : null);
        if (target != null && target.activeSelf != visible)
        {
            target.SetActive(visible);
        }
        if (announcementText != null && !announcementText.gameObject.activeSelf)
        {
            announcementText.gameObject.SetActive(true);
        }
        if (!visible) lastAnnouncement = null;
    }

    private void SetPromptVisible(bool visible)
    {
        GameObject target = interactionPill != null ? interactionPill : (interactionPromptText != null ? interactionPromptText.gameObject : null);
        if (target != null && target.activeSelf != visible)
        {
            target.SetActive(visible);
        }
        if (interactionPromptText != null && !interactionPromptText.gameObject.activeSelf)
        {
            interactionPromptText.gameObject.SetActive(true);
        }
    }

    private void UpdateInteractionHUD()
    {
        if (interactionPromptText == null) return;

        if (feedbackTimer > 0f)
        {
            feedbackTimer -= Time.deltaTime;
            SetPromptVisible(true);
            SetPromptContent(feedbackMessage, feedbackColor);
            return;
        }

        if (activePromptSource != null && !string.IsNullOrEmpty(currentStationPrompt))
        {
            SetPromptVisible(true);
            SetPromptContent(currentStationPrompt, NeonUI.Yellow);
        }
        else
        {
            SetPromptVisible(false);
        }
    }

    private void SetPromptContent(string message, Color color)
    {
        if (interactionPromptText.text != message)
        {
            interactionPromptText.text = message;
        }
        interactionPromptText.color = Color.Lerp(color, Color.white, 0.15f);
        if (interactionOutline != null)
        {
            interactionOutline.color = NeonUI.WithAlpha(color, 0.85f);
        }
    }

    // =========================================================================
    // AUTO-CREATED ELEMENTS
    // =========================================================================

    private Transform GetHUDRootTransform()
    {
        if (scoreText != null && scoreText.transform.parent != null)
        {
            return scoreText.transform.parent;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        return canvas != null ? canvas.transform : transform.parent;
    }

    private void EnsureAmmoTextExists()
    {
        if (ammoText != null) return;

        Transform parentTransform = GetHUDRootTransform();
        if (parentTransform == null) return;

        GameObject ammoObj = new GameObject("AmmoText");
        ammoObj.layer = parentTransform.gameObject.layer;
        ammoObj.transform.SetParent(parentTransform, false);

        RectTransform rt = ammoObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-15f, -75f);
        rt.sizeDelta = new Vector2(340f, 75f);

        ammoText = ammoObj.AddComponent<TextMeshProUGUI>();
        if (scoreText != null && scoreText.font != null)
        {
            ammoText.font = scoreText.font;
        }
        ammoText.fontSize = 26f;
        ammoText.alignment = TextAlignmentOptions.TopRight;
        ammoText.raycastTarget = false;
        ammoText.color = Color.white;
    }

    private void EnsureInteractionPromptExists()
    {
        if (interactionPromptText != null) return;

        Transform parentTransform = GetHUDRootTransform();
        if (parentTransform == null) return;

        GameObject promptObj = new GameObject("InteractionPromptText");
        promptObj.layer = parentTransform.gameObject.layer;
        promptObj.transform.SetParent(parentTransform, false);

        RectTransform rt = promptObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 75f);
        rt.sizeDelta = new Vector2(780f, 80f);

        interactionPromptText = promptObj.AddComponent<TextMeshProUGUI>();
        if (scoreText != null && scoreText.font != null)
        {
            interactionPromptText.font = scoreText.font;
        }
        interactionPromptText.fontSize = 28f;
        interactionPromptText.alignment = TextAlignmentOptions.Bottom;
        interactionPromptText.raycastTarget = false;
        interactionPromptText.color = new Color(1f, 0.95f, 0.6f);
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
                    rt.anchoredPosition = switchRt.anchoredPosition + new Vector2(0f, 80f);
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
                grenadeButton = CreateFallbackActionButton("ThrowGrenadeButton", "Granada", new Vector2(-130f, 300f), playerCombat.TryThrowGrenade);
            }
        }

        // Fallback creation if Reload / Switch buttons were removed from the scene
        if (switchWeaponButton == null && weaponManager != null)
        {
            switchWeaponButton = CreateFallbackActionButton("SwitchWeaponButton", "Cambiar arma", new Vector2(-130f, 220f), weaponManager.SwitchWeapon);
        }

        if (reloadButton == null && weaponManager != null)
        {
            reloadButton = CreateFallbackActionButton("ReloadButton", "Recargar", new Vector2(-130f, 140f), weaponManager.TryReload);
        }

        if (grenadeButton != null)
        {
            grenadeButton.gameObject.SetActive(false);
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

        string dim = NeonUI.Html(NeonUI.TextDim);
        WeaponData weapon = weaponManager.CurrentWeapon;

        if (weapon == null)
        {
            SetWeaponHUD("PUÑOS", "∞", NeonUI.TextMain, NeonUI.Cyan, 1f);
            return;
        }

        string nameUpper = weapon.weaponName.ToUpper();

        if (weapon.isMelee)
        {
            SetWeaponHUD(nameUpper, $"<size=50%>CUERPO A CUERPO</size>", NeonUI.TextMain, NeonUI.Cyan, 1f);
            return;
        }

        int clip = weaponManager.CurrentClipAmmo;
        int mag = Mathf.Max(1, weapon.magazineSize);
        float clipPct = Mathf.Clamp01((float)clip / mag);

        if (weaponManager.IsReloading)
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
            SetWeaponHUD(nameUpper, "<size=52%>RECARGANDO...</size>", Color.Lerp(NeonUI.Yellow, Color.white, blink * 0.4f), NeonUI.Yellow, clipPct);
            return;
        }

        Color clipColor = clip <= 0 ? NeonUI.Red : (clipPct <= 0.25f ? NeonUI.Orange : NeonUI.TextMain);
        Color accent = clip <= 0 ? NeonUI.Red : (clipPct <= 0.25f ? NeonUI.Orange : NeonUI.Cyan);

        if (weaponManager.HasInfiniteReserve)
        {
            string hint = clip <= 0 ? $"\n<size=36%><color={NeonUI.Html(NeonUI.Orange)}>¡RECARGA!</color></size>" : "";
            SetWeaponHUD(nameUpper, $"{clip}<size=50%><color={dim}> / {weapon.magazineSize}</color></size>{hint}", clipColor, accent, clipPct);
            return;
        }

        int reserve = weaponManager.CurrentReserveAmmo;

        if (clip <= 0 && reserve <= 0)
        {
            SetWeaponHUD(nameUpper, $"0<size=50%><color={dim}> / 0</color></size>\n<size=36%><color={NeonUI.Html(NeonUI.Red)}>SIN BALAS</color></size>", NeonUI.Red, NeonUI.Red, 0f);
        }
        else if (clip <= 0)
        {
            SetWeaponHUD(nameUpper, $"0<size=50%><color={dim}> / {reserve}</color></size>\n<size=36%><color={NeonUI.Html(NeonUI.Orange)}>¡RECARGA!</color></size>", NeonUI.Red, NeonUI.Orange, 0f);
        }
        else if (reserve <= 0)
        {
            SetWeaponHUD(nameUpper, $"{clip}<size=50%><color={NeonUI.Html(NeonUI.Orange)}> / 0</color></size>", clipColor, NeonUI.Orange, clipPct);
        }
        else
        {
            SetWeaponHUD(nameUpper, $"{clip}<size=50%><color={dim}> / {reserve}</color></size>", clipColor, accent, clipPct);
        }
    }

    private void SetWeaponHUD(string weaponName, string ammoLine, Color ammoColor, Color accent, float fillPct)
    {
        if (weaponNameText != null)
        {
            if (weaponNameText.text != weaponName) weaponNameText.text = weaponName;
            if (ammoText.text != ammoLine) ammoText.text = ammoLine;
            weaponNameText.color = accent;
        }
        else
        {
            // Unstyled fallback: keep everything in one text like before
            string combined = weaponName + "\n" + ammoLine;
            if (ammoText.text != combined) ammoText.text = combined;
        }

        ammoText.color = ammoColor;

        if (ammoBarFill != null)
        {
            ammoBarFill.anchorMax = new Vector2(Mathf.Clamp01(fillPct), 1f);
        }
        if (ammoBarImage != null)
        {
            ammoBarImage.color = accent;
        }
        if (ammoOutline != null)
        {
            ammoOutline.color = NeonUI.WithAlpha(accent, 0.55f);
        }
    }

    private void UpdatePerkUI(GameObject icon, TextMeshProUGUI textComp, int level)
    {
        bool hasPerk = level > 0;
        if (icon != null && icon.activeSelf != hasPerk)
        {
            icon.SetActive(hasPerk);
        }
        if (textComp != null)
        {
            string roman = GetRomanNumeral(level);
            if (textComp.text != roman) textComp.text = roman;
            if (textComp.gameObject.activeSelf != hasPerk) textComp.gameObject.SetActive(hasPerk);
        }
    }

    private string GetRomanNumeral(int level)
    {
        if (level == 1) return "I";
        if (level == 2) return "II";
        if (level == 3) return "III";
        return "";
    }

    // =========================================================================
    // NEON HUD STYLING (runs once at Start, restyles the scene's HUD objects)
    // =========================================================================

    private void ApplyNeonHUD()
    {
        Transform hudRoot = GetHUDRootTransform();

        if (scaleHudWithScreen && hudRoot != null)
        {
            CanvasScaler scaler = hudRoot.GetComponentInParent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
        }

        if (hudRoot != null)
        {
            damageVignette = NeonUI.VignetteLayer(hudRoot, Color.clear);
            damageVignette.transform.SetAsFirstSibling();
        }

        StyleHealthBar(hudRoot);
        StylePerks();
        StyleRoundAndScore();
        StyleAnnouncement(hudRoot);
        StyleAmmoPanel(hudRoot);
        StyleInteractionPrompt(hudRoot);
        StyleDashIcon();
        StyleMobileControls();
    }

    private void StyleHealthBar(Transform hudRoot)
    {
        if (healthSlider == null || hudRoot == null) return;

        // Card that holds the label, the numbers and the bar
        RectTransform panel = NeonUI.CreateRect("NeonHealthPanel", hudRoot);
        NeonUI.Place(panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(440f, 82f));
        NeonUI.Layer(panel, "Body", NeonUI.RoundedFill, new Color(0.03f, 0.02f, 0.07f, 0.72f));
        NeonUI.Layer(panel, "Outline", NeonUI.RoundedOutline, NeonUI.WithAlpha(NeonUI.Green, 0.25f));

        TextMeshProUGUI label = NeonUI.Text(panel, "Label", "VIDA", 17f, NeonUI.TextDim, false, null, 0f, TextAlignmentOptions.Left);
        label.characterSpacing = 14f;
        NeonUI.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -10f), new Vector2(200f, 26f));

        healthValueText = NeonUI.Text(panel, "Value", "", 30f, NeonUI.Green, true, NeonUI.WithAlpha(NeonUI.Green, 0.45f), 0.35f, TextAlignmentOptions.Right);
        NeonUI.Place(healthValueText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -4f), new Vector2(220f, 38f));

        // Re-home the scene slider inside the card
        RectTransform sliderRt = healthSlider.GetComponent<RectTransform>();
        sliderRt.SetParent(panel, false);
        NeonUI.Place(sliderRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(408f, 22f));
        healthSlider.interactable = false;
        healthSlider.transition = Selectable.Transition.None;

        if (healthSlider.handleRect != null)
        {
            healthSlider.handleRect.gameObject.SetActive(false);
            healthSlider.handleRect = null;
        }

        Image bg = null;
        Transform bgT = sliderRt.Find("Background");
        if (bgT != null)
        {
            RectTransform bgRt = (RectTransform)bgT;
            NeonUI.Stretch(bgRt);
            bg = bgT.GetComponent<Image>();
        }
        if (bg != null)
        {
            bg.sprite = NeonUI.RoundedFill;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 2f;
            bg.color = new Color(1f, 1f, 1f, 0.07f);
            bg.raycastTarget = false;
        }

        if (healthSlider.fillRect != null)
        {
            healthFillRect = healthSlider.fillRect;
            RectTransform fillArea = healthFillRect.parent as RectTransform;
            if (fillArea != null && fillArea != sliderRt)
            {
                NeonUI.Stretch(fillArea);

                // Trail segment (behind the fill) that drains slowly after taking damage
                GameObject trail = NeonUI.CreateUI("DamageTrail", fillArea);
                healthTrailRect = trail.GetComponent<RectTransform>();
                healthTrailRect.anchorMin = Vector2.zero;
                healthTrailRect.anchorMax = Vector2.one;
                healthTrailRect.offsetMin = Vector2.zero;
                healthTrailRect.offsetMax = Vector2.zero;
                Image trailImg = NeonUI.AddImage(trail, NeonUI.RoundedFill, new Color(1f, 1f, 1f, 0.55f));
                trailImg.pixelsPerUnitMultiplier = 2f;
                trail.transform.SetAsFirstSibling();
            }

            healthFillRect.sizeDelta = new Vector2(0f, healthFillRect.sizeDelta.y);
            healthFill = healthFillRect.GetComponent<Image>();
            if (healthFill != null)
            {
                healthFill.sprite = NeonUI.RoundedFill;
                healthFill.type = Image.Type.Sliced;
                healthFill.pixelsPerUnitMultiplier = 2f;
                healthFill.raycastTarget = false;
            }
        }

        // Segment ticks every 10%
        RectTransform ticks = NeonUI.CreateRect("Ticks", sliderRt);
        NeonUI.Stretch(ticks);
        for (int i = 1; i < 10; i++)
        {
            GameObject tick = NeonUI.CreateUI("Tick" + i, ticks);
            RectTransform trt = tick.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(i / 10f, 0f);
            trt.anchorMax = new Vector2(i / 10f, 1f);
            trt.sizeDelta = new Vector2(2f, -6f);
            Image ti = tick.AddComponent<Image>();
            ti.color = new Color(0f, 0f, 0f, 0.4f);
            ti.raycastTarget = false;
        }

        healthOutline = NeonUI.Layer(sliderRt, "Outline", NeonUI.RoundedOutline, NeonUI.WithAlpha(NeonUI.Green, 0.75f));
        healthOutline.pixelsPerUnitMultiplier = 2f;
    }

    private void StylePerks()
    {
        Transform perksRoot = null;
        GameObject[] icons = { greenIcon, blueIcon, yellowIcon, redIcon, purpleIcon };
        TextMeshProUGUI[] levels = { greenLevelText, blueLevelText, yellowLevelText, redLevelText, purpleLevelText };
        Color[] colors = { NeonUI.Green, NeonUI.Cyan, NeonUI.Yellow, NeonUI.Red, NeonUI.Violet };

        for (int i = 0; i < icons.Length; i++)
        {
            GameObject icon = icons[i];
            if (icon == null) continue;
            if (perksRoot == null) perksRoot = icon.transform.parent;

            RectTransform rt = icon.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(56f, 56f);

            Image frame = NeonUI.Layer(rt, "NeonFrame", NeonUI.RoundedOutline, colors[i], -3f);
            frame.pixelsPerUnitMultiplier = 1.4f;

            TextMeshProUGUI lvl = levels[i];
            if (lvl != null)
            {
                // Small dark badge in the bottom-right corner holding the roman numeral
                GameObject badge = NeonUI.CreateUI("LevelBadge", rt);
                RectTransform brt = badge.GetComponent<RectTransform>();
                NeonUI.Place(brt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(8f, -8f), new Vector2(34f, 22f));
                Image bImg = NeonUI.AddImage(badge, NeonUI.RoundedFill, new Color(0.03f, 0.02f, 0.07f, 0.92f));
                bImg.pixelsPerUnitMultiplier = 2f;
                Image bOut = NeonUI.Layer(brt, "Outline", NeonUI.RoundedOutline, colors[i]);
                bOut.pixelsPerUnitMultiplier = 2f;

                lvl.transform.SetParent(brt, false);
                NeonUI.Stretch(lvl.rectTransform);
                NeonUI.StyleText(lvl, true, NeonUI.WithAlpha(colors[i], 0.6f), 0.3f);
                lvl.fontSize = 16f;
                lvl.enableAutoSizing = false;
                lvl.color = colors[i];
                lvl.alignment = TextAlignmentOptions.Center;
                lvl.raycastTarget = false;
            }
        }

        if (perksRoot != null)
        {
            RectTransform prt = perksRoot as RectTransform;
            if (prt != null)
            {
                NeonUI.Place(prt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -124f), new Vector2(420f, 64f));
            }

            HorizontalLayoutGroup layout = perksRoot.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = 16f;
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
            }
        }
    }

    private void StyleRoundAndScore()
    {
        if (roundText != null)
        {
            NeonUI.StyleText(roundText, true, NeonUI.WithAlpha(NeonUI.Magenta, 0.85f), 0.55f);
            NeonUI.Place(roundText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(360f, 120f));
            roundText.enableAutoSizing = false;
            roundText.fontSize = 72f;
            roundText.lineSpacing = -30f;
            roundText.color = NeonUI.TextMain;
            roundText.alignment = TextAlignmentOptions.Top;
            roundText.raycastTarget = false;
        }

        if (scoreText != null)
        {
            NeonUI.StyleText(scoreText, true, NeonUI.WithAlpha(NeonUI.Green, 0.8f), 0.5f);
            NeonUI.Place(scoreText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-112f, -18f), new Vector2(420f, 72f));
            scoreText.enableAutoSizing = false;
            scoreText.fontSize = 54f;
            scoreText.color = NeonUI.Green;
            scoreText.alignment = TextAlignmentOptions.Right;
            scoreText.raycastTarget = false;
        }
    }

    private void StyleAnnouncement(Transform hudRoot)
    {
        if (announcementText == null || hudRoot == null) return;

        announcementPill = CreatePill(hudRoot, "AnnouncementPill", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -134f), NeonUI.Cyan, out announcementOutline);
        AttachToPill(announcementText, announcementPill.transform, 24f);
        NeonUI.StyleText(announcementText, false, NeonUI.WithAlpha(NeonUI.Cyan, 0.5f), 0.3f);
        announcementText.characterSpacing = 6f;
    }

    private void StyleInteractionPrompt(Transform hudRoot)
    {
        if (interactionPromptText == null || hudRoot == null) return;

        interactionPill = CreatePill(hudRoot, "InteractionPill", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), NeonUI.Yellow, out interactionOutline);
        AttachToPill(interactionPromptText, interactionPill.transform, 26f);
        NeonUI.StyleText(interactionPromptText, false);
        interactionPromptText.characterSpacing = 2f;
    }

    /// <summary>Auto-sizing rounded pill (dark body + neon outline) that wraps a single text.</summary>
    private GameObject CreatePill(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Color accent, out Image outline)
    {
        RectTransform rt = NeonUI.CreateRect(name, parent);
        NeonUI.Place(rt, anchor, pivot, pos, new Vector2(300f, 52f));

        HorizontalLayoutGroup layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(30, 30, 10, 12);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = rt.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Image body = NeonUI.Layer(rt, "Body", NeonUI.RoundedFill, new Color(0.03f, 0.02f, 0.07f, 0.82f));
        body.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        outline = NeonUI.Layer(rt, "Outline", NeonUI.RoundedOutline, NeonUI.WithAlpha(accent, 0.8f));
        outline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        return rt.gameObject;
    }

    private void AttachToPill(TextMeshProUGUI text, Transform pill, float fontSize)
    {
        text.transform.SetParent(pill, false);
        text.transform.SetAsLastSibling();
        text.enableAutoSizing = false;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.gameObject.SetActive(true);
    }

    private void StyleAmmoPanel(Transform hudRoot)
    {
        if (ammoText == null || hudRoot == null) return;

        RectTransform panel = NeonUI.CreateRect("NeonAmmoPanel", hudRoot);
        NeonUI.Place(panel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -104f), new Vector2(320f, 118f));
        NeonUI.Layer(panel, "Body", NeonUI.RoundedFill, new Color(0.03f, 0.02f, 0.07f, 0.72f));
        ammoOutline = NeonUI.Layer(panel, "Outline", NeonUI.RoundedOutline, NeonUI.WithAlpha(NeonUI.Cyan, 0.55f));

        weaponNameText = NeonUI.Text(panel, "WeaponName", "", 17f, NeonUI.Cyan, false, null, 0f, TextAlignmentOptions.Right);
        weaponNameText.characterSpacing = 10f;
        NeonUI.Place(weaponNameText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -10f), new Vector2(290f, 24f));

        ammoText.transform.SetParent(panel, false);
        NeonUI.Place(ammoText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -34f), new Vector2(290f, 70f));
        NeonUI.StyleText(ammoText, true);
        ammoText.enableAutoSizing = false;
        ammoText.fontSize = 48f;
        ammoText.lineSpacing = -18f;
        ammoText.alignment = TextAlignmentOptions.TopRight;
        ammoText.raycastTarget = false;

        // Magazine bar along the bottom edge
        RectTransform barBg = NeonUI.CreateRect("MagBar", panel);
        NeonUI.Place(barBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(284f, 5f));
        Image barBgImg = barBg.gameObject.AddComponent<Image>();
        barBgImg.color = new Color(1f, 1f, 1f, 0.08f);
        barBgImg.raycastTarget = false;

        ammoBarFill = NeonUI.CreateRect("Fill", barBg);
        ammoBarFill.anchorMin = Vector2.zero;
        ammoBarFill.anchorMax = Vector2.one;
        ammoBarFill.offsetMin = Vector2.zero;
        ammoBarFill.offsetMax = Vector2.zero;
        ammoBarImage = ammoBarFill.gameObject.AddComponent<Image>();
        ammoBarImage.color = NeonUI.Cyan;
        ammoBarImage.raycastTarget = false;
    }

    private void StyleDashIcon()
    {
        if (dashCooldownImage == null) return;

        dashCooldownImage.color = new Color(0.02f, 0.01f, 0.06f, 0.72f);
        dashCooldownImage.raycastTarget = false;

        RectTransform icon = dashCooldownImage.transform.parent as RectTransform;
        if (icon == null || icon.GetComponent<Image>() == null) icon = dashCooldownImage.rectTransform;

        icon.sizeDelta = new Vector2(76f, 76f);
        if (icon != dashCooldownImage.rectTransform)
        {
            NeonUI.Stretch(dashCooldownImage.rectTransform);
        }

        GameObject frameObj = NeonUI.CreateUI("NeonRing", icon);
        NeonUI.Place(frameObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
        dashFrame = NeonUI.AddImage(frameObj, NeonUI.RingSprite, NeonUI.Cyan, false);

        dashLabel = NeonUI.Text(icon, "DashLabel", "DASH", 15f, NeonUI.Cyan, false, null, 0f);
        dashLabel.characterSpacing = 14f;
        NeonUI.Place(dashLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(120f, 22f));
    }

    private void StyleMobileControls()
    {
        Vector2 size = new Vector2(214f, 62f);

        NeonUI.RestyleButton(reloadButton, NeonUI.Yellow, size, 21f);
        NeonUI.RestyleButton(switchWeaponButton, NeonUI.Cyan, size, 21f);
        NeonUI.RestyleButton(grenadeButton, NeonUI.Magenta, size, 21f);

        // Tint the virtual joysticks to match the palette
        Joystick[] sticks = FindObjectsOfType<Joystick>(true);
        foreach (Joystick stick in sticks)
        {
            foreach (Image img in stick.GetComponentsInChildren<Image>(true))
            {
                string n = img.gameObject.name.ToLowerInvariant();
                if (n.Contains("handle"))
                {
                    img.color = NeonUI.WithAlpha(NeonUI.Cyan, 0.9f);
                }
                else if (n.Contains("background"))
                {
                    img.color = NeonUI.WithAlpha(NeonUI.Cyan, 0.32f);
                }
            }
        }
    }
}
