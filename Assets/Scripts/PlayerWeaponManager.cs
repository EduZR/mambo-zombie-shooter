using UnityEngine;
using System.Collections;
using UnityEngine.InputSystem;

public class PlayerWeaponManager : MonoBehaviour
{
    [Header("Weapon Slots")]
    public WeaponData[] weaponSlots = new WeaponData[2]; // Supports any slot count configured in Inspector
    private int currentSlotIndex = 0;

    [Header("Weapon Holder Joint")]
    public Transform weaponHolder; // Place on player's hand model
    public GameObject bulletPrefab; // Optional prefab to visualize flying bullets

    [Header("Reload Settings")]
    public float baseReloadDuration = 1.8f;
    public bool infiniteReserveAmmo = true;
    private bool isReloading = false;

    [Header("Animation")]
    public Animator animator;

    // Runtime tracking ammo for each slot
    private int[] magazineAmmo;
    private int[] reserveAmmo;

    // Instantiated 3D model of the current weapon
    private GameObject currentVisualInstance;
    private float lastShootTime = 0f;

    private PlayerCombat playerCombat;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private PlayerAnimationController animController;

    public WeaponData CurrentWeapon => (weaponSlots != null && weaponSlots.Length > 0 && currentSlotIndex >= 0 && currentSlotIndex < weaponSlots.Length)
        ? weaponSlots[currentSlotIndex]
        : null;

    public int CurrentClipAmmo => (magazineAmmo != null && magazineAmmo.Length > currentSlotIndex && currentSlotIndex >= 0)
        ? magazineAmmo[currentSlotIndex]
        : 0;

    public int CurrentReserveAmmo => (reserveAmmo != null && reserveAmmo.Length > currentSlotIndex && currentSlotIndex >= 0)
        ? reserveAmmo[currentSlotIndex]
        : 0;

    public bool IsReloading => isReloading;
    public float ReloadProgress { get; private set; } = 0f;
    public bool HasInfiniteReserve => infiniteReserveAmmo;

    private bool IsPlayerDead => playerHealth != null && playerHealth.currentHealth <= 0f;

    void Start()
    {
        playerCombat = GetComponent<PlayerCombat>();
        playerMovement = GetComponent<PlayerMovement>();
        playerHealth = GetComponent<PlayerHealth>();
        animController = PlayerAnimationController.GetOrAdd(gameObject);
        if (animator != null && animController.animator == null)
        {
            animController.animator = animator;
        }

        int slotCount = (weaponSlots != null && weaponSlots.Length > 0) ? weaponSlots.Length : 1;
        if (weaponSlots == null || weaponSlots.Length == 0)
        {
            weaponSlots = new WeaponData[slotCount];
        }

        magazineAmmo = new int[slotCount];
        reserveAmmo = new int[slotCount];
        currentSlotIndex = Mathf.Clamp(currentSlotIndex, 0, slotCount - 1);

        // Initialize ammo for any starting weapons in slots
        for (int i = 0; i < weaponSlots.Length; i++)
        {
            if (weaponSlots[i] != null)
            {
                // Clone the ScriptableObject to ensure we don't modify persistent asset files
                weaponSlots[i] = weaponSlots[i].Clone();
                magazineAmmo[i] = weaponSlots[i].magazineSize;
                reserveAmmo[i] = weaponSlots[i].maxAmmo;
            }
        }

        UpdateActiveWeaponModel();
    }

    void Update()
    {
        if (IsPlayerDead || GameMenuController.IsInputBlocked || CurrentWeapon == null || isReloading) return;

        // New Input System references
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;

        // 1. Mobile Right Joystick Aim-to-Shoot trigger (fires continuously for guns if held out)
        if (!CurrentWeapon.isMelee && playerMovement != null && playerMovement.aimJoystick != null && playerMovement.aimJoystick.Direction.magnitude > 0.2f)
        {
            TryShoot();
        }

        // 2. PC Keyboard / Mouse Shooting Input (Firearms only)
        if (!CurrentWeapon.isMelee)
        {
            if (CurrentWeapon.weaponType == WeaponData.WeaponType.Automatic || CurrentWeapon.weaponType == WeaponData.WeaponType.SMG)
            {
                // Full automatic: hold down click or hold space
                bool isShootingHeld = (mouse != null && mouse.leftButton.isPressed) || (keyboard != null && keyboard.spaceKey.isPressed);
                if (isShootingHeld)
                {
                    TryShoot();
                }
            }
            else
            {
                // Semi automatic / Burst / Sniper: single click or space tap
                bool isShootingTap = (mouse != null && mouse.leftButton.wasPressedThisFrame) || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame);
                if (isShootingTap)
                {
                    TryShoot();
                }
            }
        }

        // Manual Reload (R Key)
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
        {
            TryReload();
        }

        // Switch Weapon (Q Key)
        if (keyboard != null && keyboard.qKey.wasPressedThisFrame)
        {
            SwitchWeapon();
        }
    }

    public void TryShoot()
    {
        if (IsPlayerDead || isReloading || CurrentWeapon == null || CurrentWeapon.isMelee) return;

        // Check rate of fire
        if (Time.time - lastShootTime < CurrentWeapon.GetFireRate()) return;

        // Check ammunition
        if (magazineAmmo[currentSlotIndex] <= 0)
        {
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayEmptyClick();
            }
            Debug.Log("[Weapon] Click! Out of ammo. Press R to reload.");
            return;
        }

        lastShootTime = Time.time;
        magazineAmmo[currentSlotIndex]--;
        TriggerShootAnimation();
        if (GameAudioManager.Instance != null)
        {
            GameAudioManager.Instance.PlayWeaponShot(CurrentWeapon.weaponType);
        }

        // Trigger the appropriate fire mechanism
        switch (CurrentWeapon.weaponType)
        {
            case WeaponData.WeaponType.Shotgun:
                FireShotgun();
                break;
            case WeaponData.WeaponType.Burst:
                StartCoroutine(FireBurstCoroutine());
                break;
            case WeaponData.WeaponType.Sniper:
                FireSniper();
                break;
            default:
                FireSingleRaycast();
                break;
        }
    }

    public void TryReload()
    {
        if (IsPlayerDead || isReloading || CurrentWeapon == null || CurrentWeapon.isMelee) return;

        // Don't reload if magazine is already full
        if (magazineAmmo[currentSlotIndex] >= CurrentWeapon.magazineSize) return;
        if (!infiniteReserveAmmo && reserveAmmo[currentSlotIndex] <= 0)
        {
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayEmptyClick();
            }
            Debug.Log("[Weapon] Cannot reload! No reserve ammo remaining.");
            return;
        }

        StartCoroutine(ReloadCoroutine());
    }

    private IEnumerator ReloadCoroutine()
    {
        isReloading = true;
        ReloadProgress = 0f;
        float duration = Mathf.Max(0.05f, CurrentWeapon.GetReloadDuration(baseReloadDuration));
        TriggerReloadAnimation();
        if (GameAudioManager.Instance != null)
        {
            GameAudioManager.Instance.PlayReloadStart();
        }
        Debug.Log($"[Weapon] Reloading current weapon... ({duration}s)");

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (IsPlayerDead || CurrentWeapon == null)
            {
                isReloading = false;
                ReloadProgress = 0f;
                yield break;
            }
            elapsed += Time.deltaTime;
            ReloadProgress = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }

        if (CurrentWeapon == null)
        {
            isReloading = false;
            ReloadProgress = 0f;
            yield break;
        }

        if (infiniteReserveAmmo)
        {
            magazineAmmo[currentSlotIndex] = CurrentWeapon.magazineSize;
        }
        else
        {
            int needed = CurrentWeapon.magazineSize - magazineAmmo[currentSlotIndex];
            int toLoad = Mathf.Min(needed, reserveAmmo[currentSlotIndex]);

            magazineAmmo[currentSlotIndex] += toLoad;
            reserveAmmo[currentSlotIndex] -= toLoad;
        }

        ReloadProgress = 0f;
        isReloading = false;
        if (GameAudioManager.Instance != null)
        {
            GameAudioManager.Instance.PlayReloadComplete();
        }
        Debug.Log("[Weapon] Reload complete!");
    }

    public void TriggerShootAnimation()
    {
        if (IsPlayerDead || animController == null) return;
        animController.TriggerShoot();
    }

    private void TriggerReloadAnimation()
    {
        if (IsPlayerDead || animController == null) return;
        animController.TriggerReload();
    }

    public void SwitchWeapon()
    {
        if (isReloading || weaponSlots == null || weaponSlots.Length == 0) return;

        currentSlotIndex = (currentSlotIndex + 1) % weaponSlots.Length;
        UpdateActiveWeaponModel();
        Debug.Log($"[Weapon] Switched to Slot {currentSlotIndex + 1}: {(CurrentWeapon != null ? CurrentWeapon.weaponName : "Empty")}");
    }

    public void EquipWeapon(WeaponData newWeapon)
    {
        if (isReloading || newWeapon == null || weaponSlots == null || weaponSlots.Length == 0) return;

        // Clone the weapon to prevent asset modifications at runtime
        WeaponData instanceData = newWeapon.Clone();

        // Check if there is an empty slot first
        int targetSlot = -1;
        for (int i = 0; i < weaponSlots.Length; i++)
        {
            if (weaponSlots[i] == null)
            {
                targetSlot = i;
                break;
            }
        }

        // If all slots are full, replace the current active slot
        if (targetSlot == -1)
        {
            targetSlot = currentSlotIndex;
        }

        weaponSlots[targetSlot] = instanceData;
        magazineAmmo[targetSlot] = instanceData.magazineSize;
        reserveAmmo[targetSlot] = instanceData.maxAmmo;
        currentSlotIndex = targetSlot;

        UpdateActiveWeaponModel();
        Debug.Log($"[Weapon] Equipped {newWeapon.weaponName} in Slot {currentSlotIndex + 1}!");
    }

    public void RefillReserveAmmo()
    {
        RefillReserveAmmo(currentSlotIndex);
    }

    public void RefillReserveAmmo(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= weaponSlots.Length) return;

        WeaponData weapon = weaponSlots[slotIndex];
        if (weapon != null)
        {
            reserveAmmo[slotIndex] = weapon.maxAmmo;
            Debug.Log($"[Weapon] Ammo refilled for {weapon.weaponName} (Reserve: {reserveAmmo[slotIndex]}).");
        }
    }

    public void UpdateActiveWeaponModel()
    {
        // Destroy previous visual model
        if (currentVisualInstance != null)
        {
            Destroy(currentVisualInstance);
        }

        if (CurrentWeapon == null || weaponHolder == null) return;

        // Spawn new visual model if prefab is assigned
        if (CurrentWeapon.visualPrefab != null)
        {
            currentVisualInstance = Instantiate(CurrentWeapon.visualPrefab, weaponHolder.position, weaponHolder.rotation, weaponHolder);
            currentVisualInstance.transform.localPosition = CurrentWeapon.gripPositionOffset;
            currentVisualInstance.transform.localRotation = Quaternion.Euler(CurrentWeapon.gripRotationOffset);

            // Ensure decorative weapon colliders (e.g. Sword prefab) never collide with the player's Rigidbody
            foreach (Collider col in currentVisualInstance.GetComponentsInChildren<Collider>())
            {
                col.enabled = false;
            }

            // Sync visual attachments
            UpdateVisualAttachments();
        }
    }

    public void UpdateVisualAttachments()
    {
        if (currentVisualInstance == null || CurrentWeapon == null) return;

        // Toggle attachments 3D meshes based on upgrade state
        ToggleAttachmentMesh("Scope", CurrentWeapon.hasScope);
        ToggleAttachmentMesh("Barrel", CurrentWeapon.hasBarrel);
        ToggleAttachmentMesh("Grip", CurrentWeapon.hasGrip);
    }

    private void ToggleAttachmentMesh(string name, bool active)
    {
        Transform t = currentVisualInstance.transform.Find(name);
        if (t != null)
        {
            t.gameObject.SetActive(active);
        }
    }

    // --- FIRE MODE MECHANICS (RAYCASTS) ---

    private void FireSingleRaycast()
    {
        Vector3 fireOrigin = transform.position + transform.forward + Vector3.up * 1f;
        if (weaponHolder != null)
        {
            fireOrigin = weaponHolder.position + transform.forward * 0.5f;
        }

        if (bulletPrefab != null)
        {
            GameObject bulletObj = Instantiate(bulletPrefab, fireOrigin, Quaternion.LookRotation(transform.forward));
            Bullet bullet = bulletObj.GetComponent<Bullet>();
            if (bullet != null)
            {
                bullet.damage = CurrentWeapon.GetDamage();
                bullet.knockbackForce = CurrentWeapon.baseKnockbackForce;
                bullet.isFire = (playerCombat != null && playerCombat.redPerkLevel >= 1 && Random.value <= 0.2f);
                bullet.isPoison = (playerCombat != null && playerCombat.purplePerkLevel >= 1 && Random.value <= 0.2f);
                bullet.isElectric = (playerMovement != null && playerMovement.bluePerkLevel >= 2 && Random.value <= 0.2f);
            }
        }
        else
        {
            Vector3 fireDirection = transform.forward;
            Debug.DrawRay(fireOrigin, fireDirection * CurrentWeapon.GetRange(), Color.yellow, 0.2f);

            RaycastHit hit;
            if (Physics.Raycast(fireOrigin, fireDirection, out hit, CurrentWeapon.GetRange()))
            {
                Zombie zombie = hit.collider.GetComponent<Zombie>();
                if (zombie != null)
                {
                    ApplyBulletDamage(zombie, fireDirection);
                }
            }
        }
    }

    private void FireShotgun()
    {
        Vector3 fireOrigin = transform.position + transform.forward + Vector3.up * 1f;
        if (weaponHolder != null)
        {
            fireOrigin = weaponHolder.position + transform.forward * 0.5f;
        }

        int pellets = 5;
        float spreadAngle = 12f; // Cone dispersion angle

        for (int i = 0; i < pellets; i++)
        {
            Quaternion spreadRotation = Quaternion.Euler(
                Random.Range(-spreadAngle, spreadAngle),
                Random.Range(-spreadAngle, spreadAngle),
                0f
            );
            Vector3 fireDirection = spreadRotation * transform.forward;

            if (bulletPrefab != null)
            {
                GameObject bulletObj = Instantiate(bulletPrefab, fireOrigin, Quaternion.LookRotation(fireDirection));
                Bullet bullet = bulletObj.GetComponent<Bullet>();
                if (bullet != null)
                {
                    bullet.damage = CurrentWeapon.GetDamage();
                    bullet.knockbackForce = CurrentWeapon.baseKnockbackForce;
                    bullet.isFire = (playerCombat != null && playerCombat.redPerkLevel >= 1 && Random.value <= 0.2f);
                    bullet.isPoison = (playerCombat != null && playerCombat.purplePerkLevel >= 1 && Random.value <= 0.2f);
                    bullet.isElectric = (playerMovement != null && playerMovement.bluePerkLevel >= 2 && Random.value <= 0.2f);
                }
            }
            else
            {
                Debug.DrawRay(fireOrigin, fireDirection * CurrentWeapon.GetRange(), Color.red, 0.2f);

                RaycastHit hit;
                if (Physics.Raycast(fireOrigin, fireDirection, out hit, CurrentWeapon.GetRange()))
                {
                    Zombie zombie = hit.collider.GetComponent<Zombie>();
                    if (zombie != null)
                    {
                        ApplyBulletDamage(zombie, fireDirection);
                    }
                }
            }
        }
    }

    private IEnumerator FireBurstCoroutine()
    {
        // 3 shot burst
        for (int i = 0; i < 3; i++)
        {
            if (IsPlayerDead) yield break;
            FireSingleRaycast();
            yield return new WaitForSeconds(0.08f);
        }
    }

    private void FireSniper()
    {
        Vector3 fireOrigin = transform.position + Vector3.up * 1f;
        Vector3 fireDirection = transform.forward;

        Debug.DrawRay(fireOrigin, fireDirection * CurrentWeapon.GetRange(), Color.cyan, 0.3f);

        // RaycastAll detects all zombies in a straight line (Piercing Shot)
        RaycastHit[] hits = Physics.RaycastAll(fireOrigin, fireDirection, CurrentWeapon.GetRange());

        // Sort hits by distance so they receive damage in order
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Zombie zombie = hit.collider.GetComponent<Zombie>();
            if (zombie != null)
            {
                ApplyBulletDamage(zombie, fireDirection);
            }
        }
    }

    private void ApplyBulletDamage(Zombie zombie, Vector3 direction)
    {
        // 20% chance to trigger elemental status effects with bullets if the perk is purchased
        bool isFire = (playerCombat != null && playerCombat.redPerkLevel >= 1 && Random.value <= 0.2f);
        bool isPoison = (playerCombat != null && playerCombat.purplePerkLevel >= 1 && Random.value <= 0.2f);
        bool isElectric = (playerMovement != null && playerMovement.bluePerkLevel >= 2 && Random.value <= 0.2f);

        // Apply physical impact and damage to the zombie
        zombie.TakeHit(
            direction.normalized,
            CurrentWeapon.baseKnockbackForce,
            CurrentWeapon.GetDamage(),
            isFire,
            isElectric,
            isPoison
        );
    }
}
