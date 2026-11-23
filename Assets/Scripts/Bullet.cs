using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Bullet : MonoBehaviour
{
    [Header("Settings")]
    public float speed = 25f;
    public float lifetime = 3f;

    [HideInInspector] public float damage = 25f;
    [HideInInspector] public float knockbackForce = 5f;
    
    // Elemental status inheritances from Player Perks
    [HideInInspector] public bool isFire = false;
    [HideInInspector] public bool isElectric = false;
    [HideInInspector] public bool isPoison = false;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false; // Bullets fly straight
        
        // Propel the bullet forward
        rb.linearVelocity = transform.forward * speed;

        // Auto destroy to prevent memory leaks
        Destroy(gameObject, lifetime);
    }

    void OnTriggerEnter(Collider other)
    {
        // Ignore colliders on the player
        if (other.CompareTag("Player")) return;

        Zombie zombie = other.GetComponent<Zombie>();
        if (zombie != null)
        {
            // Apply damage and knockback
            zombie.TakeHit(transform.forward, knockbackForce, damage, isFire, isElectric, isPoison);
            
            // Destroy bullet upon impact
            Destroy(gameObject);
        }
        else if (!other.isTrigger)
        {
            // Destroy bullet if hitting obstacles/walls (avoiding triggers)
            Destroy(gameObject);
        }
    }
}
