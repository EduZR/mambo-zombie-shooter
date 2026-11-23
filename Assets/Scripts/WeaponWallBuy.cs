using UnityEngine;
using Lean.Touch;

public class WeaponWallBuy : MonoBehaviour
{
    [Header("Wall Buy Settings")]
    public WeaponData weaponToSell;
    public int cost = 1000;
    public string wallMessage = "Buy M1911 Pistol";

    private bool isPlayerInside = false;
    private PlayerWeaponManager targetWeaponManager;

    void OnEnable()
    {
        LeanTouch.OnFingerTap += HandleTap;
    }

    void OnDisable()
    {
        LeanTouch.OnFingerTap -= HandleTap;
    }

    void Update()
    {
        // PC Interaction: Press E to buy
        if (isPlayerInside && targetWeaponManager != null)
        {
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryPurchase();
            }
        }
    }

    void HandleTap(LeanFinger finger)
    {
        // Mobile Interaction: Tap right side of the screen
        if (isPlayerInside && targetWeaponManager != null && finger.StartScreenPosition.x > Screen.width / 2f)
        {
            TryPurchase();
        }
    }

    private void TryPurchase()
    {
        if (ScoreManager.Instance == null || targetWeaponManager == null || weaponToSell == null) return;

        // Check if player already owns this weapon
        bool alreadyOwns = false;
        for (int i = 0; i < targetWeaponManager.weaponSlots.Length; i++)
        {
            if (targetWeaponManager.weaponSlots[i] != null && targetWeaponManager.weaponSlots[i].weaponName == weaponToSell.weaponName)
            {
                alreadyOwns = true;
                break;
            }
        }

        int finalCost = alreadyOwns ? Mathf.RoundToInt(cost * 0.5f) : cost; // Ammo refill is 50% cheaper

        if (ScoreManager.Instance.SpendPoints(finalCost))
        {
            if (alreadyOwns)
            {
                targetWeaponManager.RefillReserveAmmo();
                Debug.Log($"[Wall Buy] Refilled ammunition for {weaponToSell.weaponName}!");
            }
            else
            {
                targetWeaponManager.EquipWeapon(weaponToSell);
                Debug.Log($"[Wall Buy] Purchased and equipped {weaponToSell.weaponName} successfully!");
            }
        }
        else
        {
            Debug.Log($"[Wall Buy] Insufficient points! Need {finalCost} PTS.");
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
                
                // Show console prompt
                bool alreadyOwns = false;
                for (int i = 0; i < targetWeaponManager.weaponSlots.Length; i++)
                {
                    if (targetWeaponManager.weaponSlots[i] != null && targetWeaponManager.weaponSlots[i].weaponName == weaponToSell.weaponName)
                    {
                        alreadyOwns = true;
                        break;
                    }
                }

                int finalCost = alreadyOwns ? Mathf.RoundToInt(cost * 0.5f) : cost;
                string prompt = alreadyOwns ? "Buy Ammo Refill" : wallMessage;
                Debug.Log($"[Wall Buy] Near {prompt}. Cost: {finalCost} PTS. Press E (PC) or Tap (Mobile) to buy!");
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInside = false;
            targetWeaponManager = null;
        }
    }
}
