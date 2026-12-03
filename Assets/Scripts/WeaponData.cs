using UnityEngine;

[CreateAssetMenu(fileName = "NewWeapon", menuName = "ZombieGame/Weapon")]
public class WeaponData : ScriptableObject
{
    public enum WeaponType
    {
        Pistol,
        Shotgun,
        Burst,
        Automatic,
        SMG,
        Sniper,
        MeleeOneHand,
        MeleeTwoHand
    }

    [Header("Weapon Identity")]
    public string weaponName = "Pistol";
    public WeaponType weaponType = WeaponType.Pistol;
    public int purchaseCost = 1000;
    public bool isMelee = false;

    [Header("Base Statistics")]
    public float baseDamage = 25f;
    public float baseFireRate = 0.4f; // Interval between shots in seconds
    public float baseKnockbackForce = 5f;
    public float baseRange = 25f;

    [Header("Ammunition")]
    public int magazineSize = 8;
    public int maxAmmo = 80;

    [Header("Visual Model")]
    public GameObject visualPrefab; // Prefab representing the weapon (must contain child shapes like Scope, Barrel, Grip)
    public Vector3 gripPositionOffset = Vector3.zero;
    public Vector3 gripRotationOffset = Vector3.zero;

    [Header("Runtime Attachments")]
    [HideInInspector] public bool hasScope = false;
    [HideInInspector] public bool hasBarrel = false;
    [HideInInspector] public bool hasGrip = false;

    // Helper functions to get attachment-adjusted stats
    public float GetDamage()
    {
        // Barrel adds 25% damage
        return baseDamage * (hasBarrel ? 1.25f : 1f);
    }

    public float GetRange()
    {
        // Scope adds 20% range
        return baseRange * (hasScope ? 1.2f : 1f);
    }

    public float GetFireRate()
    {
        // Grip reduces fire interval by 20% (faster shooting rate)
        return baseFireRate * (hasGrip ? 0.8f : 1f);
    }

    public float GetReloadDuration(float baseReload)
    {
        // Grip reduces reload duration by 20%
        return baseReload * (hasGrip ? 0.8f : 1f);
    }

    // Creates a runtime clone of this weapon data so modifications to attachments do not modify the persistent project asset files
    public WeaponData Clone()
    {
        WeaponData clone = Instantiate(this);
        clone.hasScope = false;
        clone.hasBarrel = false;
        clone.hasGrip = false;
        clone.gripPositionOffset = this.gripPositionOffset;
        clone.gripRotationOffset = this.gripRotationOffset;
        return clone;
    }
}
