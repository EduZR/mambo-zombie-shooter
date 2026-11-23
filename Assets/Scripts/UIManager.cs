using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UIManager : MonoBehaviour
{
    [Header("UI Components")]
    public Slider healthSlider;
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI roundText;
    public TextMeshProUGUI announcementText; // For alerts like "RESTING (3s)" or "BOSS ROUND!"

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
    private WaveManager waveManager;

    void Start()
    {
        // Automatically find game state references in the scene
        playerHealth = FindObjectOfType<PlayerHealth>();
        playerMovement = FindObjectOfType<PlayerMovement>();
        playerCombat = FindObjectOfType<PlayerCombat>();
        waveManager = FindObjectOfType<WaveManager>();
        
        if (announcementText != null)
        {
            announcementText.gameObject.SetActive(false);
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
                    // Show remaining rest time rounded to 1 decimal place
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
