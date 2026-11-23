using UnityEngine;

[CreateAssetMenu(fileName = "NewPunchElement", menuName = "Arsenal/Punch Element")]
public class PunchElement : ScriptableObject
{
    [Header("General Data")]
    public string elementName;
    
    [TextArea]
    public string description;

    [Header("Combat Stats")]
    public float baseDamage = 35f;
    
    [Tooltip("Multiplier to push enemies further or closer")]
    public float forceMultiplier = 1f;

    [Tooltip("If true, hits will poison the target (DoT + Slow)")]
    public bool isPoison = false;

    [Header("Visual Effects")]
    public Color trailColor = Color.white;
    
    [Tooltip("The particle effect to spawn on hit")]
    public GameObject hitParticlePrefab;
}
