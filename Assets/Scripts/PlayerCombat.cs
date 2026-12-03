using UnityEngine;
using UnityEngine.InputSystem;
using Lean.Touch;

public class PlayerCombat : MonoBehaviour
{
    [Header("Combat Settings")]
    public float attackRange = 2f;
    public float basePunchForce = 2f; // Much lower base force
    public float upwardLift = 0.15f; // Lower lift to prevent launching high

    [Header("Perk Levels")]
    public int redPerkLevel = 0;    // Lvl 1: Fire DoT. Lvl 2: High knockback.
    public int purplePerkLevel = 0; // Lvl 1: Poison DoT. Lvl 2: Grenades.

    [Header("Perk Particles & Prefabs")]
    public GameObject fireParticlePrefab;
    public GameObject poisonParticlePrefab;
    public GameObject electricParticlePrefab;
    public GameObject grenadePrefab;

    private PlayerMovement playerMovement;
    private PlayerWeaponManager weaponManager;
    private PlayerHealth playerHealth;
    private PlayerAnimationController animController;
    private GameObject activeGrenade = null;

    void Start()
    {
        playerMovement = GetComponent<PlayerMovement>();
        weaponManager = GetComponent<PlayerWeaponManager>();
        playerHealth = GetComponent<PlayerHealth>();
        animController = PlayerAnimationController.GetOrAdd(gameObject);
    }

    void OnEnable()
    {
        LeanTouch.OnFingerSwipe += DetectStrike;
    }

    void OnDisable()
    {
        LeanTouch.OnFingerSwipe -= DetectStrike;
    }

    void Update()
    {
        if ((playerHealth != null && playerHealth.currentHealth <= 0f) || GameMenuController.IsInputBlocked) return;

        // PC Melee / Punch Input (Right Click)
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            PerformMeleeStrike();
        }

        // Grenade Throw Input (Purple Perk Level 2)
        if (purplePerkLevel >= 2 && Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
        {
            TryThrowGrenade();
        }
    }

    public void PerformMeleeStrike()
    {
        Vector3 strikeDirection = new Vector3(transform.forward.x, upwardLift, transform.forward.z).normalized;

        float damage = 35f;
        float totalForce = basePunchForce;
        float activeRange = attackRange;

        if (weaponManager != null && weaponManager.CurrentWeapon != null && weaponManager.CurrentWeapon.isMelee)
        {
            WeaponData w = weaponManager.CurrentWeapon;
            damage = w.GetDamage();
            totalForce = w.baseKnockbackForce;
            activeRange = w.GetRange();
        }

        if (redPerkLevel >= 2)
        {
            totalForce *= 3f;
        }

        ExecuteStrike(strikeDirection, totalForce, damage, activeRange);
    }

    private void DetectStrike(LeanFinger finger)
    {
        // 1. SCREEN FILTER: Ignore left-side swipes (joystick area), when dead, or in menus
        if ((playerHealth != null && playerHealth.currentHealth <= 0f) || GameMenuController.IsInputBlocked) return;
        if (finger.StartScreenPosition.x < Screen.width / 2f)
        {
            return;
        }

        // 2. GESTURE DATA
        Vector2 swipeDelta = finger.SwipeScreenDelta; 
        float strikeForce = swipeDelta.magnitude; 
        Vector2 swipeDirection2D = swipeDelta.normalized;

        // 3. TRANSLATE TO 3D ISOMETRIC
        Vector3 physicsForceDirection = new Vector3(
            swipeDirection2D.x, 
            upwardLift, 
            swipeDirection2D.y
        ).normalized;

        // 4. CALCULATE FORCE AND DAMAGE (Check if Melee Weapon equipped)
        float damage = 35f;
        float totalForce = basePunchForce;
        float activeRange = attackRange;

        if (weaponManager != null && weaponManager.CurrentWeapon != null && weaponManager.CurrentWeapon.isMelee)
        {
            WeaponData w = weaponManager.CurrentWeapon;
            damage = w.GetDamage();
            totalForce = w.baseKnockbackForce;
            activeRange = w.GetRange();
            
            // Melee weapons don't use swipe magnitude for force (they are solid)
        }
        else
        {
            // Base punch force calculation with a strict cap on swipe contribution
            float extraForce = Mathf.Min(strikeForce * 0.005f, 2f);
            totalForce += extraForce;
        }
        
        // Red Perk Level 2 multiplies force moderately (enough to throw far, but not launch out)
        if (redPerkLevel >= 2)
        {
            totalForce *= 3f; 
        }

        // 5. EXECUTE ATTACK
        ExecuteStrike(physicsForceDirection, totalForce, damage, activeRange);
    }

    private void ExecuteStrike(Vector3 forceDirection, float totalForce, float damage, float activeRange)
    {
        if (animController != null)
        {
            animController.TriggerMelee();
        }

        Collider[] hitColliders = Physics.OverlapSphere(transform.position, activeRange);
        bool triggeredExplosion = false;

        foreach (Collider hitCollider in hitColliders)
        {
            Zombie zombie = hitCollider.GetComponent<Zombie>();
            
            if (zombie != null)
            {
                // Elemental attacks are 100% on close quarters melee/punch hits
                bool isFire = redPerkLevel >= 1;
                bool isPoison = purplePerkLevel >= 1;
                bool isElectric = playerMovement != null && playerMovement.bluePerkLevel >= 2;

                // Call TakeHit on zombie with active status effects
                zombie.TakeHit(forceDirection, totalForce, damage, isFire, isElectric, isPoison);

                // Volcanic Explosion (Red Perk Level 3) - Triggered once per swipe
                if (redPerkLevel >= 3 && !triggeredExplosion)
                {
                    triggeredExplosion = true;
                    TriggerVolcanicExplosion(zombie.transform.position);
                }

                // Spawn feedback particles at the zombie's position
                if (isFire && fireParticlePrefab != null)
                {
                    GameObject p = Instantiate(fireParticlePrefab, zombie.transform.position, Quaternion.identity);
                    Destroy(p, 2f);
                }
                if (isPoison && poisonParticlePrefab != null)
                {
                    GameObject p = Instantiate(poisonParticlePrefab, zombie.transform.position, Quaternion.identity);
                    Destroy(p, 2f);
                }
                if (isElectric && electricParticlePrefab != null)
                {
                    GameObject p = Instantiate(electricParticlePrefab, zombie.transform.position, Quaternion.identity);
                    Destroy(p, 2f);
                }
            }
        }
    }

    private void TriggerVolcanicExplosion(Vector3 center)
    {
        Debug.Log("[Red Perk Lvl 3] Volcanic explosion triggered!");

        // Spawn fire particles at the explosion center
        if (fireParticlePrefab != null)
        {
            GameObject explosionVisual = Instantiate(fireParticlePrefab, center, Quaternion.identity);
            Destroy(explosionVisual, 2f);
        }

        // Deal damage and push nearby zombies slightly
        Collider[] colliders = Physics.OverlapSphere(center, 3f);
        foreach (Collider col in colliders)
        {
            Zombie zombie = col.GetComponent<Zombie>();
            // Ignore the primary zombie to avoid double-hitting it during the same frame
            if (zombie != null && Vector3.Distance(zombie.transform.position, center) > 0.2f)
            {
                Vector3 pushDirection = (zombie.transform.position - center).normalized;
                pushDirection.y = 0.2f; // Slight upward lift
                
                // Deal 50 volcanic damage and push slightly (force = 8)
                zombie.TakeHit(pushDirection.normalized, 8f, 50f, true, false, false);
            }
        }
    }

    public void TryThrowGrenade()
    {
        if (playerHealth != null && playerHealth.currentHealth <= 0f) return;
        if (purplePerkLevel < 2) return;
        ThrowGrenade();
    }

    private void ThrowGrenade()
    {
        if (grenadePrefab == null) return;

        if (animController != null)
        {
            animController.TriggerThrowGrenade();
        }

        // Destroy previous active grenade if any
        if (activeGrenade != null)
        {
            Destroy(activeGrenade);
        }

        Vector3 throwPos = transform.position + transform.forward + Vector3.up * 0.5f;
        GameObject grenade = Instantiate(grenadePrefab, throwPos, Quaternion.identity);
        activeGrenade = grenade; // Record as the active grenade

        Rigidbody grenadeRb = grenade.GetComponent<Rigidbody>();
        if (grenadeRb != null)
        {
            Vector3 throwForce = (transform.forward + Vector3.up * 0.5f).normalized * 12f;
            grenadeRb.AddForce(throwForce, ForceMode.Impulse);
        }
        
        Debug.Log("Gas Grenade Thrown!");
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}