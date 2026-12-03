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

        EnsureAmmoTextExists();
        EnsureInteractionPromptExists();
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
        // 1. UPDATE HEALTH BAR
        if (playerHealth != null && healthSlider != null)
        {
            healthSlider.maxValue = playerHealth.maxHealth;
            healthSlider.value = playerHealth.currentHealth;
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
                }
                else if (waveManager.currentRound % 5 == 0)
                {
                    announcementText.gameObject.SetActive(true);
                    announcementText.text = "WARNING! GIANT MINIBOSS ROUND";
                }
                else
                {
                    announcementText.gameObject.SetActive(false);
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
