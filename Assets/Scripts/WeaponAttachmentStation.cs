using UnityEngine;
using Lean.Touch;

public class WeaponAttachmentStation : MonoBehaviour
{
    public enum AttachmentType
    {
        Scope,   // Scope: +20% range
        Barrel,  // Barrel: +25% damage
        Grip     // Grip: -20% fire interval & reload time
    }

    [Header("Upgrade Settings")]
    public AttachmentType attachmentType = AttachmentType.Scope;
    public int cost = 1000;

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
                TryUpgrade();
            }
        }
    }

    void HandleTap(LeanFinger finger)
    {
        if (GameMenuController.IsInputBlocked) return;
        // Mobile Interaction: Tap right side of the screen
        if (isPlayerInside && targetWeaponManager != null && finger.StartScreenPosition.x > Screen.width / 2f)
        {
            TryUpgrade();
        }
    }

    private void TryUpgrade()
    {
        if (ScoreManager.Instance == null || targetWeaponManager == null) return;

        WeaponData weapon = targetWeaponManager.CurrentWeapon;
        if (weapon == null)
        {
            Debug.Log("[Attachment Station] No weapon equipped to upgrade!");
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback("Equipa un arma de fuego para mejorarla", new Color(1f, 0.85f, 0.3f));
            }
            return;
        }

        if (weapon.isMelee)
        {
            Debug.Log("[Attachment Station] Cannot install gun attachments on a melee weapon!");
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback("No compatible con armas cuerpo a cuerpo", new Color(1f, 0.85f, 0.3f));
            }
            return;
        }

        // Check if attachment is already installed
        bool alreadyHas = false;
        switch (attachmentType)
        {
            case AttachmentType.Scope:
                alreadyHas = weapon.hasScope;
                break;
            case AttachmentType.Barrel:
                alreadyHas = weapon.hasBarrel;
                break;
            case AttachmentType.Grip:
                alreadyHas = weapon.hasGrip;
                break;
        }

        if (alreadyHas)
        {
            Debug.Log($"[Attachment Station] Current weapon already has a {attachmentType} installed!");
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback($"{weapon.weaponName} ya tiene {GetAttachmentDisplayName()}", new Color(1f, 0.85f, 0.3f));
            }
            return;
        }

        // Purchase
        if (ScoreManager.Instance.SpendPoints(cost))
        {
            switch (attachmentType)
            {
                case AttachmentType.Scope:
                    weapon.hasScope = true;
                    Debug.Log($"[Attachment Station] Purchased Scope for {weapon.weaponName}! Range increased.");
                    break;
                case AttachmentType.Barrel:
                    weapon.hasBarrel = true;
                    Debug.Log($"[Attachment Station] Purchased Barrel for {weapon.weaponName}! Damage increased.");
                    break;
                case AttachmentType.Grip:
                    weapon.hasGrip = true;
                    Debug.Log($"[Attachment Station] Purchased Grip for {weapon.weaponName}! Fire rate & reload speed increased.");
                    break;
            }

            // Sync visual meshes (toggles Scope, Barrel, Grip 3D children on the weapon model)
            targetWeaponManager.UpdateVisualAttachments();
            RefreshInteractionPrompt();
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.PlayPurchaseSuccess();
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowInteractionFeedback($"¡{GetAttachmentDisplayName()} instalado en {weapon.weaponName}!", new Color(0.35f, 1f, 0.45f));
            }
        }
        else
        {
            Debug.Log($"[Attachment Station] Insufficient points! Need {cost} PTS.");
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

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            targetWeaponManager = other.GetComponent<PlayerWeaponManager>();
            if (targetWeaponManager != null)
            {
                isPlayerInside = true;
                RefreshInteractionPrompt();
                Debug.Log($"[Attachment Station] Near {attachmentType} Upgrade Station. Cost: {cost} PTS. Press E (PC) or Tap (Mobile) to buy!");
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

    private string GetAttachmentDisplayName()
    {
        switch (attachmentType)
        {
            case AttachmentType.Scope: return "Mira (+20% Rango)";
            case AttachmentType.Barrel: return "Cañón (+25% Daño)";
            case AttachmentType.Grip: return "Agarre (+20% Cadencia/Recarga)";
            default: return attachmentType.ToString();
        }
    }

    private void RefreshInteractionPrompt()
    {
        if (UIManager.Instance == null || targetWeaponManager == null) return;

        WeaponData weapon = targetWeaponManager.CurrentWeapon;
        string displayName = GetAttachmentDisplayName();
        string prompt;

        if (weapon == null || weapon.isMelee)
        {
            prompt = $"Estación de {displayName} (Requiere arma de fuego)";
        }
        else
        {
            bool alreadyHas = (attachmentType == AttachmentType.Scope && weapon.hasScope) ||
                              (attachmentType == AttachmentType.Barrel && weapon.hasBarrel) ||
                              (attachmentType == AttachmentType.Grip && weapon.hasGrip);

            prompt = alreadyHas
                ? $"{weapon.weaponName} ya tiene {displayName}"
                : $"[E / TAP] Instalar {displayName} - ${cost} PTS";
        }

        UIManager.Instance.ShowInteractionPrompt(prompt, this);
    }
}
