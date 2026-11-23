using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    [Header("Player Health")]
    public float maxHealth = 100f;
    [HideInInspector] public float currentHealth;

    [Header("Green Perk (Genex) Levels")]
    public int greenPerkLevel = 0; 
    public float regenDelay = 8f;   // Seconds before regen starts (Lvl 2)
    public float regenRate = 5f;    // HP regenerated per second (Lvl 2)
    
    [Header("Yellow Perk (Fénix) Levels")]
    public int yellowPerkLevel = 0; 
    public float reviveInvulnDuration = 3f;
    public float revivePushForce = 15f;
    public float revivePushRadius = 8f;
    
    private float lastDamageTime = 0f;
    private bool isInvulnerable = false;
    private float invulnerableTimer = 0f;

    // Emergency Shield (Green Lvl 3) variables
    private bool isEmergencyShieldActive = false;
    private float emergencyShieldTimer = 0f;
    private float emergencyShieldCooldown = 0f;

    void Start()
    {
        currentHealth = maxHealth;
    }

    void Update()
    {
        // 1. Passive regeneration logic (Green Perk Level 2) - Regenerates up to 50% of Max Health
        if (greenPerkLevel >= 2 && currentHealth < (maxHealth / 2f))
        {
            if (Time.time - lastDamageTime >= regenDelay)
            {
                currentHealth += regenRate * Time.deltaTime;
                currentHealth = Mathf.Min(currentHealth, maxHealth / 2f); // Cap at 50% of max health
            }
        }

        // 2. Invulnerability Timer management
        if (isInvulnerable)
        {
            invulnerableTimer -= Time.deltaTime;
            if (invulnerableTimer <= 0)
            {
                isInvulnerable = false;
            }
        }

        // 3. Emergency Shield Duration management (Green Perk Lvl 3)
        if (isEmergencyShieldActive)
        {
            emergencyShieldTimer -= Time.deltaTime;
            if (emergencyShieldTimer <= 0f)
            {
                isEmergencyShieldActive = false;
                Debug.Log("[Genex] Emergency shield expired.");
            }
        }

        // 4. Emergency Shield Cooldown management (Green Perk Lvl 3)
        if (emergencyShieldCooldown > 0f)
        {
            emergencyShieldCooldown -= Time.deltaTime;
        }
    }

    public void Heal(float amount)
    {
        currentHealth += amount;
        currentHealth = Mathf.Min(currentHealth, maxHealth);
        Debug.Log($"Player healed! HP: {currentHealth}/{maxHealth}");
    }

    public void TakeDamage(float amount)
    {
        if (isInvulnerable) return;

        // Apply emergency shield (Green Perk Lvl 3): 50% damage reduction
        if (isEmergencyShieldActive)
        {
            amount *= 0.5f;
        }

        // Apply passive damage resistance (Yellow Perk Lvl 3): 10% damage reduction
        if (yellowPerkLevel >= 3)
        {
            amount *= 0.9f;
        }

        currentHealth -= amount;
        lastDamageTime = Time.time; // Track last hit time
        Debug.Log($"Player took damage! Amount: {amount}, Remaining: {currentHealth}");

        // Trigger Emergency Shield if health drops below 30% of maxHealth
        if (greenPerkLevel >= 3 && currentHealth > 0f && currentHealth < (maxHealth * 0.3f) && emergencyShieldCooldown <= 0f && !isEmergencyShieldActive)
        {
            isEmergencyShieldActive = true;
            emergencyShieldTimer = 3f;
            emergencyShieldCooldown = 45f;
            Debug.Log("[Genex] EMERGENCY SHIELD TRIGGERED! 50% damage reduction active for 3 seconds.");
        }

        if (currentHealth <= 0)
        {
            if (yellowPerkLevel >= 1)
            {
                TriggerRevive();
            }
            else
            {
                Die();
            }
        }
    }

    public void BuyGreenPerk()
    {
        if (greenPerkLevel == 0)
        {
            greenPerkLevel = 1;
            maxHealth = 150f; // Increase max health
            currentHealth = maxHealth; // Heal to full
            Debug.Log("Genex Level 1: Max Health increased to 150.");
        }
        else if (greenPerkLevel == 1)
        {
            greenPerkLevel = 2;
            currentHealth = maxHealth; // Heal to full
            Debug.Log("Genex Level 2: Passive health regeneration (up to 50% max HP) active.");
        }
        else if (greenPerkLevel == 2)
        {
            greenPerkLevel = 3;
            currentHealth = maxHealth; // Heal to full
            Debug.Log("Genex Level 3: Emergency Iron Skin shield (50% reduction under 30% health) unlocked.");
        }
    }

    public void BuyYellowPerk()
    {
        if (yellowPerkLevel == 0)
        {
            yellowPerkLevel = 1;
            Debug.Log("Fénix Dorado Level 1: Self-revive unlocked.");
        }
        else if (yellowPerkLevel == 1)
        {
            yellowPerkLevel = 2;
            Debug.Log("Fénix Dorado Level 2: Self-revive upgraded (Combustion/Ignite shockwave).");
        }
        else if (yellowPerkLevel == 2)
        {
            yellowPerkLevel = 3;
            Debug.Log("Fénix Dorado Level 3: 10% passive damage resistance unlocked. Revives at 75% HP.");
        }
    }

    private void TriggerRevive()
    {
        // Level 3 revives with 75% HP, levels 1 & 2 revive with 50% HP
        currentHealth = (yellowPerkLevel >= 3) ? (maxHealth * 0.75f) : (maxHealth * 0.5f);

        isInvulnerable = true;
        invulnerableTimer = reviveInvulnDuration;

        // Epic slow motion: time slows to 0.2f for 0.3s real-time
        Time.timeScale = 0.2f;
        StartCoroutine(RestoreTimeScale(0.3f));

        Debug.Log("PHOENIX REVIVE ACTIVATED! Emitting defensive shockwave...");

        // Determine shockwave power
        float shockwaveDamage = (yellowPerkLevel >= 2) ? 100f : 0f;
        bool shockwaveIgnites = (yellowPerkLevel >= 2);

        // Emit defensive shockwave: Find all zombies in radius and push them away
        Collider[] colliders = Physics.OverlapSphere(transform.position, revivePushRadius);
        foreach (Collider col in colliders)
        {
            Zombie zombie = col.GetComponent<Zombie>();
            if (zombie != null)
            {
                Vector3 pushDirection = (zombie.transform.position - transform.position).normalized;
                pushDirection.y = 0.5f; // Lift slightly
                
                // Deal massive damage + ignite if Lvl 2+
                zombie.TakeHit(pushDirection.normalized, revivePushForce, shockwaveDamage, shockwaveIgnites, false, false);
            }
        }

        // Consume the perk on use
        yellowPerkLevel = 0;
    }

    private System.Collections.IEnumerator RestoreTimeScale(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        Time.timeScale = 1.0f;
        Debug.Log("Phoenix Time scale restored.");
    }

    void Die()
    {
        Debug.Log("GAME OVER! Reloading scene...");
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetPoints();
        }
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
