using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NavMeshAgent))]
public class Zombie : MonoBehaviour
{
    [Header("Health Settings")]
    public float maxHealth = 100f;
    private float currentHealth;

    [Header("AI Settings")]
    public float moveSpeed = 3f;

    [Header("Attack Settings")]
    public float damage = 10f;
    public float attackInterval = 1f; // Time in seconds between attacks
    public bool isBoss = false;

    [Header("Animation Settings")]
    public float deathDestroyDelay = 2.5f; // Tiempo para que termine la animación Die antes de destruir

    private Rigidbody rb;
    private NavMeshAgent agent;
    private Animator animator;
    private PlayerMovement player;

    private bool isDead = false;

    // Variables for handling the knockback so the zombie doesn't walk while flying
    private bool isKnockedBack = false;
    private float knockbackTimer = 0f;

    // Immobilization variables (e.g. companion bite)
    private float stunTimer = 0f;
    private float lastAttackTime = 0f;

    // Poison status variables (DoT + Slow)
    private bool isPoisoned = false;
    private float poisonTimer = 0f;
    private float poisonTickTimer = 0f;

    // Burning status variables (DoT)
    private bool isBurning = false;
    private float burnTimer = 0f;
    private float burnTickTimer = 0f;

    [Header("Visual Feedback")]
    public GameObject damageTextPrefab;

    private float electricStunCooldown = 0f;

    // Static Shield (Blue Lvl 2) and Dash trail (Blue Lvl 3) variables
    private float staticShockCooldown = 0f;
    private bool isShocked = false;
    private float shockSlowTimer = 0f;

    // Hashes de parámetros del Animator para mejor rendimiento
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsKnockedBackHash = Animator.StringToHash("IsKnockedBack");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int TakeDamageHash = Animator.StringToHash("TakeDamage");
    private static readonly int DieHash = Animator.StringToHash("Die");

    public bool IsImmobilized => stunTimer > 0f;

    void Start()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
        }

        // Adjust the NavMeshAgent height offset automatically based on local scale
        if (agent != null)
        {
            agent.baseOffset = transform.localScale.y / 2f;
        }

        // Find the player automatically in the scene
        player = FindObjectOfType<PlayerMovement>();

        // We freeze X and Y rotations so it doesn't roll like a ball.
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
    }

    void FixedUpdate()
    {
        if (isDead) return;

        // Decrement stun cooldown
        if (electricStunCooldown > 0f)
        {
            electricStunCooldown -= Time.fixedDeltaTime;
        }

        // Decrement static shield cooldown
        if (staticShockCooldown > 0f)
        {
            staticShockCooldown -= Time.fixedDeltaTime;
        }

        // Decrement dash shock slow timer
        if (isShocked)
        {
            shockSlowTimer -= Time.fixedDeltaTime;
            if (shockSlowTimer <= 0f)
            {
                isShocked = false;
            }
        }

        // Killzone: If the zombie falls off the map, destroy it instantly
        if (transform.position.y < -5f)
        {
            Die(true);
            return;
        }

        // 0. POISON STATUS LOGIC (DoT + Slow)
        if (isPoisoned)
        {
            poisonTimer -= Time.fixedDeltaTime;
            poisonTickTimer -= Time.fixedDeltaTime;

            if (poisonTickTimer <= 0f)
            {
                currentHealth -= 5f; // Deal 5 poison damage
                Debug.Log($"Zombie taking Poison DoT. Health remaining: {currentHealth}");

                if (currentHealth <= 0)
                {
                    Die();
                    return;
                }

                poisonTickTimer = 1f; // Tick every 1 second
            }

            if (poisonTimer <= 0f)
            {
                isPoisoned = false;
            }
        }

        // 0.1 BURNING STATUS LOGIC (DoT)
        if (isBurning)
        {
            burnTimer -= Time.fixedDeltaTime;
            burnTickTimer -= Time.fixedDeltaTime;

            if (burnTickTimer <= 0f)
            {
                currentHealth -= 8f; // Deal 8 burn damage (stronger than poison)
                Debug.Log($"Zombie taking Burning DoT. Health remaining: {currentHealth}");

                if (currentHealth <= 0)
                {
                    Die();
                    return;
                }

                burnTickTimer = 1f; // Tick every 1 second
            }

            if (burnTimer <= 0f)
            {
                isBurning = false;
            }
        }

        // 1. IMMOBILIZATION LOGIC (e.g. companion stun or electric perk)
        if (stunTimer > 0f)
        {
            stunTimer -= Time.fixedDeltaTime;

            // Disable agent so NavMesh doesn't fight physics/gravity
            if (agent != null && agent.enabled)
            {
                agent.enabled = false;
            }

            UpdateAnimatorMovement(0f, isKnockedBack);

            // Stop X and Z movement but keep gravity (Y) - ONLY if not currently flying in knockback!
            if (!isKnockedBack)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
            return;
        }

        // 2. KNOCKBACK LOGIC (Stunned by punch) -> Reproduce WalkBWD mientras retrocede
        if (isKnockedBack)
        {
            knockbackTimer -= Time.fixedDeltaTime;

            // Disable agent so Rigidbody physics can throw the zombie
            if (agent != null && agent.enabled)
            {
                agent.enabled = false;
            }

            UpdateAnimatorMovement(0f, true);

            // Only end knockback state if the timer is done AND the zombie has stopped sliding (low horizontal velocity)
            float horizontalSpeed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
            if (knockbackTimer <= 0 && horizontalSpeed < 0.5f)
            {
                isKnockedBack = false;
                UpdateAnimatorMovement(0f, false);
            }
            return;
        }

        // 3. NORMAL CHASE LOGIC (Using NavMesh)
        if (player != null && agent != null)
        {
            if (!agent.enabled)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(transform.position, out hit, 1.0f, NavMesh.AllAreas))
                {
                    agent.enabled = true;
                }
                else
                {
                    UpdateAnimatorMovement(0f, false);
                    return;
                }
            }

            if (agent.enabled && agent.isOnNavMesh)
            {
                // Multiplicative slow calculation
                float activeSpeed = moveSpeed;
                if (isPoisoned) activeSpeed *= 0.7f; // 30% slow
                if (isShocked) activeSpeed *= 0.85f; // 15% slow (Voltade Level 3)

                agent.speed = activeSpeed;
                agent.SetDestination(player.transform.position);

                UpdateAnimatorMovement(agent.velocity.magnitude, false);
            }
        }
    }

    private void UpdateAnimatorMovement(float speed, bool knockedBack)
    {
        if (animator == null) return;
        animator.SetFloat(SpeedHash, speed);
        animator.SetBool(IsKnockedBackHash, knockedBack);
    }

    // --- ATTACK SYSTEM BY PHYSICAL CONTACT ---
    void OnCollisionEnter(Collision col)
    {
        TryToAttack(col.gameObject);
    }

    void OnCollisionStay(Collision col) // Executed if zombie stays glued to the player
    {
        TryToAttack(col.gameObject);
    }

    void TryToAttack(GameObject target)
    {
        // If the zombie is dead, immobilized or knocked back, it cannot attack
        if (isDead || IsImmobilized || isKnockedBack) return;

        // Check attack cooldown
        if (Time.time - lastAttackTime >= attackInterval)
        {
            // Verify if target is Player
            if (target.CompareTag("Player"))
            {
                PlayerHealth playerHealth = target.GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    // Static Shield Defense (Voltade/Blue Perk Level 2)
                    PlayerMovement pm = target.GetComponent<PlayerMovement>();
                    if (pm != null && pm.bluePerkLevel >= 2 && staticShockCooldown <= 0f)
                    {
                        Immobilize(1.5f); // Stun zombie for 1.5s
                        staticShockCooldown = 10f; // 10s cooldown per zombie
                        Debug.Log("[Voltade Lvl 2] Static shock defense triggered! Zombie stunned.");

                        // Spawn electric particles
                        PlayerCombat pc = target.GetComponent<PlayerCombat>();
                        if (pc != null && pc.electricParticlePrefab != null)
                        {
                            GameObject p = Instantiate(pc.electricParticlePrefab, transform.position, Quaternion.identity);
                            Destroy(p, 2f);
                        }

                        lastAttackTime = Time.time; // Consume attack attempt
                        return; // Blocks dealing damage to player
                    }

                    // Disparar animación de ataque (Attack1 o Attack2 al azar)
                    if (animator != null)
                    {
                        animator.SetInteger(AttackIndexHash, Random.Range(0, 2));
                        animator.SetTrigger(AttackHash);
                    }

                    playerHealth.TakeDamage(damage);
                    lastAttackTime = Time.time; // Reset attack timer
                }
            }
        }
    }

    public void ScaleStats(float healthMult, float damageMult, float speedMult)
    {
        maxHealth *= healthMult;
        currentHealth = maxHealth;
        damage *= damageMult;
        moveSpeed *= speedMult;
    }

    // Called by companion or static shield to freeze this zombie
    public void Immobilize(float duration)
    {
        if (isDead) return;
        stunTimer = duration;
    }

    // Called by gas grenades/DoT areas to poison the zombie without physical knockback
    public void ApplyPoison()
    {
        if (isDead) return;
        isPoisoned = true;
        poisonTimer = 5f;
        poisonTickTimer = 1f;
    }

    // Called by Dash electric trail (Voltade/Blue Perk Level 3)
    public void ApplyShock(float damage, float duration)
    {
        if (isDead) return;
        isShocked = true;
        shockSlowTimer = duration;

        TakeDamage(damage);
    }

    // Called by DoT areas to apply pure damage without knockback
    public void TakeDamage(float amount)
    {
        if (isDead) return;

        // Instantiate damage text (minimum threshold of 0.5 to avoid spamming tiny floats)
        if (damageTextPrefab != null && amount > 0.5f)
        {
            GameObject textObj = Instantiate(damageTextPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
            DamageText dt = textObj.GetComponent<DamageText>();
            if (dt != null) dt.Setup(amount);
        }

        currentHealth -= amount;
        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        if (animator != null && amount > 0.5f)
        {
            animator.SetTrigger(TakeDamageHash);
        }
    }

    // Main TakeHit method supporting the new 3-Level Perk system
    public void TakeHit(Vector3 hitDirection, float hitForce, float damage, bool isFire, bool isElectric, bool isPoison)
    {
        if (isDead) return;

        // 1. Apply fire status effect
        if (isFire)
        {
            isBurning = true;
            burnTimer = 3f;      // Burn DoT lasts 3 seconds
            burnTickTimer = 1f;  // Tick every 1 second
        }

        // 2. Apply poison status effect
        if (isPoison)
        {
            isPoisoned = true;
            poisonTimer = 5f;      // Poison DoT lasts 5 seconds
            poisonTickTimer = 1f;  // Tick every 1 second
        }

        // 3. Apply electric status effect (Stun/Immobilize) with a 3-second immunity cooldown
        if (isElectric && electricStunCooldown <= 0f)
        {
            Immobilize(2f); // Electrocute and stun for 2 seconds
            electricStunCooldown = 3f; // Set electric stun cooldown
        }

        // Instantiate floating damage text
        if (damageTextPrefab != null && damage > 0.5f)
        {
            GameObject textObj = Instantiate(damageTextPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
            DamageText dt = textObj.GetComponent<DamageText>();
            if (dt != null) dt.Setup(damage);
        }

        // Award points for hitting a zombie
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddPoints(10);
        }

        // Subtract health and check for death BEFORE applying physics
        currentHealth -= damage;

        if (currentHealth <= 0)
        {
            Die();
            return; // Stop doing physics if dead
        }

        // Disparar animación de recibir daño
        if (animator != null)
        {
            animator.SetTrigger(TakeDamageHash);
        }

        // Stun the zombie for half a second so the physics force can push it
        isKnockedBack = true;
        knockbackTimer = 0.5f;
        UpdateAnimatorMovement(0f, true);

        // Reset velocity so if it gets hit in mid-air, it reacts instantly to the new force
        rb.linearVelocity = Vector3.zero;

        // Apply physical impulse
        rb.AddForce(hitDirection * hitForce, ForceMode.Impulse);
    }

    // Legacy overload for compatibility with older scripts (like CompanionAI.cs)
    public void TakeHit(Vector3 hitDirection, float hitForce, float damage, PunchElement element)
    {
        bool isFire = element != null && !element.isPoison;
        bool isPoison = element != null && element.isPoison;
        TakeHit(hitDirection, hitForce, damage, isFire, false, isPoison);
    }

    private void Die(bool instantDestroy = false)
    {
        if (isDead) return;
        isDead = true;

        Debug.Log("Zombie destroyed! Memory freed.");

        // Desactivar navegación, físicas y colisiones para que el cadáver no bloquee ni ataque
        if (agent != null) agent.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
        }

        // Heal player on kill if Green Perk Lvl 2 is active
        if (player != null)
        {
            PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                if (playerHealth.greenPerkLevel >= 2)
                {
                    playerHealth.Heal(2f); // +2 HP on kill
                }

                // Patient Zero: corpse release gas cloud (Purple Perk Lvl 3)
                if (isPoisoned && playerHealth.GetComponent<PlayerCombat>() != null)
                {
                    PlayerCombat pc = playerHealth.GetComponent<PlayerCombat>();
                    if (pc.purplePerkLevel >= 3)
                    {
                        // Limit to 4 corpse gas clouds in scene to prevent lag
                        TemporaryGasCloud[] clouds = FindObjectsOfType<TemporaryGasCloud>();
                        if (clouds.Length < 4)
                        {
                            SpawnCorpseGasCloud(pc);
                        }
                    }
                }
            }
        }

        // Propagate fire on death (Red Perk Lvl 2)
        if (isBurning)
        {
            PropagateFire();
        }

        // Award points for killing a zombie
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddPoints(100);
        }

        if (instantDestroy || animator == null)
        {
            Destroy(gameObject);
        }
        else
        {
            animator.SetBool(IsKnockedBackHash, false);
            animator.SetTrigger(DieHash);
            Destroy(gameObject, deathDestroyDelay);
        }
    }

    private void PropagateFire()
    {
        Collider[] colliders = Physics.OverlapSphere(transform.position, 2f);
        Zombie nearestZombie = null;
        float nearestDist = Mathf.Infinity;

        foreach (Collider col in colliders)
        {
            Zombie otherZombie = col.GetComponent<Zombie>();
            if (otherZombie != null && otherZombie != this && !otherZombie.isDead && !otherZombie.isBurning)
            {
                float dist = Vector3.Distance(transform.position, otherZombie.transform.position);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearestZombie = otherZombie;
                }
            }
        }

        if (nearestZombie != null)
        {
            nearestZombie.isBurning = true;
            nearestZombie.burnTimer = 3f;
            nearestZombie.burnTickTimer = 1f;
            Debug.Log("[Impulso Infernal Lvl 2] Fire propagated to nearest zombie!");

            PlayerCombat pc = FindObjectOfType<PlayerCombat>();
            if (pc != null && pc.fireParticlePrefab != null)
            {
                GameObject p = Instantiate(pc.fireParticlePrefab, nearestZombie.transform.position, Quaternion.identity);
                Destroy(p, 2f);
            }
        }
    }

    private void SpawnCorpseGasCloud(PlayerCombat pc)
    {
        GameObject gasObj = new GameObject("CorpseGasCloud");
        gasObj.transform.position = transform.position;

        SphereCollider sc = gasObj.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 2.5f;

        TemporaryGasCloud tgc = gasObj.AddComponent<TemporaryGasCloud>();
        tgc.lifetime = 2f;
        tgc.damagePerSecond = 8f;

        if (pc.poisonParticlePrefab != null)
        {
            GameObject p = Instantiate(pc.poisonParticlePrefab, transform.position, Quaternion.identity, gasObj.transform);
            Destroy(p, 2f);
        }

        Debug.Log("[Pestilencia Morada Lvl 3] Corpse gas cloud spawned!");
    }
}