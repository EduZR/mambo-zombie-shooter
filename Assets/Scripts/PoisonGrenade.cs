using UnityEngine;

public class PoisonGrenade : MonoBehaviour
{
    [Header("Grenade Settings")]
    public float explodeDelay = 1.5f;
    public float gasCloudDuration = 5f;
    public float damagePerSecond = 10f;
    public float gasRadius = 4f;

    [Header("Visual Effects")]
    public GameObject gasParticlesPrefab; // Optional: Particle system for the green gas cloud

    private Rigidbody rb;
    private SphereCollider triggerCollider;
    private bool hasExploded = false;
    private float activeTimer = 0f;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }
        
        // Schedule explosion
        Invoke(nameof(Explode), explodeDelay);
    }

    void Update()
    {
        if (hasExploded)
        {
            activeTimer += Time.deltaTime;
            if (activeTimer >= gasCloudDuration)
            {
                Destroy(gameObject);
            }
        }
    }

    void Explode()
    {
        hasExploded = true;
        
        // Stop movement and make it kinematic so it stays in place
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // Hide the grenade body mesh if any (assuming it has a Renderer)
        Renderer r = GetComponent<Renderer>();
        if (r != null) r.enabled = false;

        // Add/Enable a large SphereCollider as the gas cloud trigger
        triggerCollider = gameObject.AddComponent<SphereCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.radius = gasRadius;

        // Spawn visual gas particles if assigned
        if (gasParticlesPrefab != null)
        {
            GameObject gasParticles = Instantiate(gasParticlesPrefab, transform.position, Quaternion.identity, transform);
            Destroy(gasParticles, gasCloudDuration);
        }

        Debug.Log("Gas Grenade Exploded! Creating poison cloud area.");
    }

    void OnTriggerStay(Collider other)
    {
        if (!hasExploded) return;

        // Damaging and slowing any zombie inside the gas cloud
        Zombie zombie = other.GetComponent<Zombie>();
        if (zombie != null)
        {
            // Apply poison status (DoT + Slow) and damage without knockback loop
            zombie.ApplyPoison();
            zombie.TakeDamage(damagePerSecond * Time.deltaTime);
        }
    }
}
