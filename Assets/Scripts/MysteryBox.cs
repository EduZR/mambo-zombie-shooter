using UnityEngine;
using System.Collections;
using Lean.Touch;

public class MysteryBox : MonoBehaviour
{
    public enum BoxState
    {
        Idle,
        Cycling,
        WeaponReady
    }

    [Header("Mystery Box Settings")]
    public WeaponData[] availableWeapons;
    public int cost = 950;
    public Transform weaponSpawnPoint; // Anchor point above the box
    public float cycleDuration = 2.5f;
    public float pickupTimeLimit = 10f;

    private BoxState currentState = BoxState.Idle;
    private WeaponData selectedWeapon;
    private GameObject currentVisualInstance;
    
    private bool isPlayerInside = false;
    private PlayerWeaponManager targetWeaponManager;
    private Coroutine activeBoxCoroutine;

    void OnEnable()
    {
        LeanTouch.OnFingerTap += HandleTap;
    }

    void OnDisable()
    {
        LeanTouch.OnFingerTap -= HandleTap;
        if (isPlayerInside && UIManager.Instance != null)
        {
            UIManager.Instance.HideInteractionPrompt(this);
        }
    }

    void OnDestroy()
    {
        CleanVisualInstance();
    }

    void Update()
    {
        if (!isPlayerInside || targetWeaponManager == null || GameMenuController.IsInputBlocked) return;

        RefreshInteractionPrompt();

        // PC Interaction: Press E key
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.eKey.wasPressedThisFrame)
        {
            Interact();
        }
    }

    void HandleTap(LeanFinger finger)
    {
        if (GameMenuController.IsInputBlocked) return;
        // Mobile Interaction: Tap right side of the screen
        if (isPlayerInside && targetWeaponManager != null && finger.StartScreenPosition.x > Screen.width / 2f)
        {
            Interact();
        }
    }

    private void Interact()
    {
        if (currentState == BoxState.Idle)
        {
            TryBuyBox();
        }
        else if (currentState == BoxState.WeaponReady)
        {
            TryEquipWeapon();
        }
    }

    private void TryBuyBox()
    {
        if (ScoreManager.Instance == null) return;

        if (availableWeapons == null || availableWeapons.Length == 0)
        {
            Debug.Log("[Mystery Box] No weapons configured in the box database!");
            return;
        }

        if (ScoreManager.Instance.SpendPoints(cost))
        {
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayPurchaseSuccess();
            }
            activeBoxCoroutine = StartCoroutine(CycleWeaponsCoroutine());
        }
        else
        {
            Debug.Log($"[Mystery Box] Insufficient points! Need {cost} PTS.");
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayPurchaseDenied();
            }
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback($"Puntos insuficientes (${cost} PTS)", new Color(1f, 0.35f, 0.35f));
            }
        }
    }

    private IEnumerator CycleWeaponsCoroutine()
    {
        currentState = BoxState.Cycling;
        Debug.Log("[Mystery Box] Cycling weapons...");

        float elapsed = 0f;
        float cycleInterval = 0.1f;
        int lastIndex = -1;

        // Fast visual cycling
        while (elapsed < cycleDuration)
        {
            // Pick a random weapon index (avoid repeating same weapon consecutive times for better visual cycle)
            int randIndex;
            do
            {
                randIndex = Random.Range(0, availableWeapons.Length);
            } while (randIndex == lastIndex && availableWeapons.Length > 1);
            
            lastIndex = randIndex;
            WeaponData tempWeapon = availableWeapons[randIndex];

            // Instantly instantiate visual prefab
            SpawnVisualPlaceholder(tempWeapon.visualPrefab);
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayBoxTick();
            }

            yield return new WaitForSeconds(cycleInterval);
            
            // Speed up cycling towards the end
            elapsed += cycleInterval;
            cycleInterval = Mathf.Lerp(0.08f, 0.25f, elapsed / cycleDuration);

            // Clean up visual for next cycle step
            CleanVisualInstance();
        }

        // Pick final weapon
        int finalIndex = Random.Range(0, availableWeapons.Length);
        selectedWeapon = availableWeapons[finalIndex];

        // Spawn final weapon visual prefab
        SpawnVisualPlaceholder(selectedWeapon.visualPrefab);
        currentState = BoxState.WeaponReady;
        Debug.Log($"[Mystery Box] Rolled: {selectedWeapon.weaponName}! Press E (PC) or Tap (Mobile) to equip.");

        // Wait for player pickup or time out
        float pickupTimer = 0f;
        while (pickupTimer < pickupTimeLimit)
        {
            pickupTimer += Time.deltaTime;
            
            // Rotate the floating weapon model slowly for visual style
            if (currentVisualInstance != null)
            {
                currentVisualInstance.transform.Rotate(Vector3.up, 45f * Time.deltaTime, Space.World);
            }
            yield return null;
        }

        // Time out, weapon sinks and disappears
        Debug.Log($"[Mystery Box] Time's up! {selectedWeapon.weaponName} disappeared.");
        CleanVisualInstance();
        selectedWeapon = null;
        currentState = BoxState.Idle;
    }

    private void TryEquipWeapon()
    {
        if (targetWeaponManager == null || selectedWeapon == null) return;

        // Stop the timeout cycle
        if (activeBoxCoroutine != null)
        {
            StopCoroutine(activeBoxCoroutine);
        }

        // Equip the weapon
        string equippedName = selectedWeapon.weaponName;
        targetWeaponManager.EquipWeapon(selectedWeapon);
        if (GameAudioManager.Instance != null)
        {
            GameAudioManager.Instance.PlayReloadComplete();
        }

        // Reset Box State
        CleanVisualInstance();
        selectedWeapon = null;
        currentState = BoxState.Idle;
        Debug.Log("[Mystery Box] Weapon equipped successfully!");

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowInteractionFeedback($"¡{equippedName} equipada!", new Color(0.35f, 1f, 0.45f));
        }
    }

    private void SpawnVisualPlaceholder(GameObject prefab)
    {
        CleanVisualInstance();

        if (prefab != null && weaponSpawnPoint != null)
        {
            // Spawn in world space so non-uniform scale on the MysteryBox root never squashes or skews rotating 3D weapons
            currentVisualInstance = Instantiate(prefab, weaponSpawnPoint.position, weaponSpawnPoint.rotation);

            // Make sure all attachments are active for the preview/cycle stage
            Transform scope = currentVisualInstance.transform.Find("Scope");
            if (scope != null) scope.gameObject.SetActive(true);

            Transform barrel = currentVisualInstance.transform.Find("Barrel");
            if (barrel != null) barrel.gameObject.SetActive(true);

            Transform grip = currentVisualInstance.transform.Find("Grip");
            if (grip != null) grip.gameObject.SetActive(true);
        }
    }

    private void CleanVisualInstance()
    {
        if (currentVisualInstance != null)
        {
            Destroy(currentVisualInstance);
            currentVisualInstance = null;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            targetWeaponManager = other.GetComponent<PlayerWeaponManager>();
            if (targetWeaponManager != null)
            {
                isPlayerInside = true;
                RefreshInteractionPrompt();
                
                if (currentState == BoxState.Idle)
                {
                    Debug.Log($"[Mystery Box] Near Box. Cost: {cost} PTS. Press E (PC) or Tap (Mobile) to buy!");
                }
                else if (currentState == BoxState.WeaponReady)
                {
                    Debug.Log($"[Mystery Box] Ready! Press E (PC) or Tap (Mobile) to equip {selectedWeapon.weaponName}!");
                }
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInside = false;
            targetWeaponManager = null;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.HideInteractionPrompt(this);
            }
        }
    }

    private void RefreshInteractionPrompt()
    {
        if (UIManager.Instance == null) return;

        string prompt;
        if (currentState == BoxState.Cycling)
        {
            prompt = "Sorteando arma...";
        }
        else if (currentState == BoxState.WeaponReady && selectedWeapon != null)
        {
            prompt = $"[E / TAP] Equipar {selectedWeapon.weaponName}";
        }
        else
        {
            prompt = $"[E / TAP] Caja Misteriosa - ${cost} PTS";
        }

        UIManager.Instance.ShowInteractionPrompt(prompt, this);
    }
}
