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
        if (isPlayerInside && UIManager.Instance != null)
        {
            UIManager.Instance.HideInteractionPrompt(this);
        }
    }

    void Update()
    {
        // PC Interaction: Press E to buy
        if (isPlayerInside && targetWeaponManager != null && !GameMenuController.IsInputBlocked)
        {
            RefreshInteractionPrompt();

            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryPurchase();
            }
        }
    }

    void HandleTap(LeanFinger finger)
    {
        if (GameMenuController.IsInputBlocked) return;
        // Mobile Interaction: Tap right side of the screen
        if (isPlayerInside && targetWeaponManager != null && finger.StartScreenPosition.x > Screen.width / 2f)
        {
            TryPurchase();
        }
    }

    private void TryPurchase()
    {
        if (ScoreManager.Instance == null || targetWeaponManager == null || weaponToSell == null) return;

        // Check if player already owns this weapon and track its slot index
        int ownedSlotIndex = -1;
        for (int i = 0; i < targetWeaponManager.weaponSlots.Length; i++)
        {
            if (targetWeaponManager.weaponSlots[i] != null && targetWeaponManager.weaponSlots[i].weaponName == weaponToSell.weaponName)
            {
                ownedSlotIndex = i;
                break;
            }
        }

        bool alreadyOwns = ownedSlotIndex != -1;

        if (alreadyOwns && targetWeaponManager.HasInfiniteReserve)
        {
            Debug.Log($"[Wall Buy] Player already owns {weaponToSell.weaponName} (infinite reserve ammo active).");
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback($"Ya tienes {weaponToSell.weaponName}", new Color(1f, 0.85f, 0.3f));
            }
            return;
        }

        int finalCost = alreadyOwns ? Mathf.RoundToInt(cost * 0.5f) : cost; // Ammo refill is 50% cheaper

        if (ScoreManager.Instance.SpendPoints(finalCost))
        {
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayPurchaseSuccess();
            }
            if (alreadyOwns)
            {
                targetWeaponManager.RefillReserveAmmo(ownedSlotIndex);
                Debug.Log($"[Wall Buy] Refilled ammunition for {weaponToSell.weaponName}!");
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowInteractionFeedback($"¡Munición de {weaponToSell.weaponName} recargada!", new Color(0.35f, 1f, 0.45f));
                }
            }
            else
            {
                targetWeaponManager.EquipWeapon(weaponToSell);
                Debug.Log($"[Wall Buy] Purchased and equipped {weaponToSell.weaponName} successfully!");
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowInteractionFeedback($"¡{weaponToSell.weaponName} equipada!", new Color(0.35f, 1f, 0.45f));
                }
            }
            RefreshInteractionPrompt();
        }
        else
        {
            Debug.Log($"[Wall Buy] Insufficient points! Need {finalCost} PTS.");
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayPurchaseDenied();
            }
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback($"Puntos insuficientes (${finalCost} PTS)", new Color(1f, 0.35f, 0.35f));
            }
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

            if (UIManager.Instance != null)
            {
                UIManager.Instance.HideInteractionPrompt(this);
            }
        }
    }

    private void RefreshInteractionPrompt()
    {
        if (UIManager.Instance == null || targetWeaponManager == null || weaponToSell == null) return;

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
        string prompt;
        if (alreadyOwns && targetWeaponManager.HasInfiniteReserve)
        {
            prompt = $"{weaponToSell.weaponName} ya adquirida";
        }
        else if (alreadyOwns)
        {
            prompt = $"[E / TAP] Munición {weaponToSell.weaponName} - ${finalCost} PTS";
        }
        else
        {
            prompt = $"[E / TAP] Comprar {weaponToSell.weaponName} - ${finalCost} PTS";
        }

        UIManager.Instance.ShowInteractionPrompt(prompt, this);
    }
}
