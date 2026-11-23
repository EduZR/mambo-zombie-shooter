using UnityEngine;
using Lean.Touch;

public class VendingMachine : MonoBehaviour
{
    [Header("Machine Config")]
    public string machineName = "Juggernaut";
    public int cost = 1500; // Cost for Level 1
    public int costLvl2 = 3000; // Cost for Level 2
    public int costLvl3 = 4500; // Cost for Level 3

    [Header("Upgrades offered (Choose one)")]
    public bool isHealthUpgrade = false; // Green Perk
    public bool isBluePerk = false;      // Blue Perk (Stamin-Up / Electric)
    public bool isYellowPerk = false;    // Yellow Perk (Phoenix)
    public bool isRedPerk = false;       // Red Perk (Fire / Force)
    public bool isPurplePerk = false;    // Purple Perk (Poison / Grenades)

    private bool isPlayerInside = false;
    private PlayerHealth targetPlayerHealth;
    private PlayerCombat targetPlayerCombat;
    private PlayerMovement targetPlayerMovement;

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
        // PC Input: E key using the New Input System
        if (isPlayerInside)
        {
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryPurchase();
            }
        }
    }

    void HandleTap(LeanFinger finger)
    {
        // Mobile Input: Tap on the right side of the screen while standing near the machine
        if (isPlayerInside && finger.StartScreenPosition.x > Screen.width / 2f)
        {
            TryPurchase();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInside = true;
            targetPlayerHealth = other.GetComponent<PlayerHealth>();
            targetPlayerCombat = other.GetComponent<PlayerCombat>();
            targetPlayerMovement = other.GetComponent<PlayerMovement>();
            
            int currentLevel = GetPlayerPerkLevel();
            if (currentLevel == 0)
            {
                Debug.Log($"[Vending Machine] {machineName} - Nivel I - Costo: {cost} PTS (Press E or Tap to buy)");
            }
            else if (currentLevel == 1)
            {
                Debug.Log($"[Vending Machine] {machineName} - Nivel II - Costo: {costLvl2} PTS (Press E or Tap to upgrade)");
            }
            else if (currentLevel == 2)
            {
                Debug.Log($"[Vending Machine] {machineName} - Nivel III - Costo: {costLvl3} PTS (Press E or Tap to upgrade)");
            }
            else
            {
                Debug.Log($"[Vending Machine] {machineName} - MAX");
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInside = false;
            targetPlayerHealth = null;
            targetPlayerCombat = null;
            targetPlayerMovement = null;
        }
    }

    private void TryPurchase()
    {
        if (ScoreManager.Instance == null) return;

        int currentCost = GetCurrentCost();
        if (currentCost == -1)
        {
            Debug.Log($"[Vending Machine] {machineName} is already fully upgraded!");
            return;
        }

        // Try to spend points
        if (ScoreManager.Instance.SpendPoints(currentCost))
        {
            ApplyUpgrade();
        }
        else
        {
            Debug.Log($"[Vending Machine] Insufficient points! Need {currentCost} PTS.");
        }
    }

    private int GetPlayerPerkLevel()
    {
        if (isHealthUpgrade && targetPlayerHealth != null) return targetPlayerHealth.greenPerkLevel;
        if (isYellowPerk && targetPlayerHealth != null) return targetPlayerHealth.yellowPerkLevel;
        if (isBluePerk && targetPlayerMovement != null) return targetPlayerMovement.bluePerkLevel;
        if (isRedPerk && targetPlayerCombat != null) return targetPlayerCombat.redPerkLevel;
        if (isPurplePerk && targetPlayerCombat != null) return targetPlayerCombat.purplePerkLevel;
        return 0;
    }

    private int GetCurrentCost()
    {
        int level = GetPlayerPerkLevel();
        if (level == 0) return cost;
        if (level == 1) return costLvl2;
        if (level == 2) return costLvl3;
        return -1; // Maxed out
    }

    private void ApplyUpgrade()
    {
        int currentLevel = GetPlayerPerkLevel();
        Debug.Log($"[Vending Machine] Purchased {machineName} Level {currentLevel + 1} successfully!");

        // 1. Green Perk (Genex / Juggernog)
        if (isHealthUpgrade && targetPlayerHealth != null)
        {
            targetPlayerHealth.BuyGreenPerk();
        }
        // 2. Yellow Perk (Fénix Dorado / Phoenix)
        else if (isYellowPerk && targetPlayerHealth != null)
        {
            targetPlayerHealth.BuyYellowPerk();
        }
        // 3. Blue Perk (Voltade / Stamin-Up)
        else if (isBluePerk && targetPlayerMovement != null)
        {
            if (targetPlayerMovement.bluePerkLevel == 0)
            {
                targetPlayerMovement.bluePerkLevel = 1;
                Debug.Log("Blue Perk Lvl 1 Activated: Dash unlocked.");
            }
            else if (targetPlayerMovement.bluePerkLevel == 1)
            {
                targetPlayerMovement.bluePerkLevel = 2;
                Debug.Log("Blue Perk Lvl 2 Activated: Static shock shield unlocked.");
            }
            else if (targetPlayerMovement.bluePerkLevel == 2)
            {
                targetPlayerMovement.bluePerkLevel = 3;
                Debug.Log("Blue Perk Lvl 3 Activated: Dash electric trail unlocked.");
            }
        }
        // 4. Red Perk (Impulso Infernal / Fuerza)
        else if (isRedPerk && targetPlayerCombat != null)
        {
            if (targetPlayerCombat.redPerkLevel == 0)
            {
                targetPlayerCombat.redPerkLevel = 1;
                Debug.Log("Red Perk Lvl 1 Activated: Burning punches unlocked.");
            }
            else if (targetPlayerCombat.redPerkLevel == 1)
            {
                targetPlayerCombat.redPerkLevel = 2;
                Debug.Log("Red Perk Lvl 2 Activated: Massive knockback punches unlocked.");
            }
            else if (targetPlayerCombat.redPerkLevel == 2)
            {
                targetPlayerCombat.redPerkLevel = 3;
                Debug.Log("Red Perk Lvl 3 Activated: Volcanic explosion punches unlocked.");
            }
        }
        // 5. Purple Perk (Pestilencia / Veneno)
        else if (isPurplePerk && targetPlayerCombat != null)
        {
            if (targetPlayerCombat.purplePerkLevel == 0)
            {
                targetPlayerCombat.purplePerkLevel = 1;
                Debug.Log("Purple Perk Lvl 1 Activated: Poison slow punches unlocked.");
            }
            else if (targetPlayerCombat.purplePerkLevel == 1)
            {
                targetPlayerCombat.purplePerkLevel = 2;
                Debug.Log("Purple Perk Lvl 2 Activated: Gas grenades unlocked (Press G on PC).");
            }
            else if (targetPlayerCombat.purplePerkLevel == 2)
            {
                targetPlayerCombat.purplePerkLevel = 3;
                Debug.Log("Purple Perk Lvl 3 Activated: Patient Zero poison corpse explosions unlocked.");
            }
        }
    }
}
