using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NavMeshAgent))]
public class CompanionAI : MonoBehaviour
{
    [Header("Companion Stats")]
    public float moveSpeed = 4f;
    public float followDistance = 2f;
    public float detectionRadius = 15f;
    public float biteRange = 1.5f;
    public float biteCooldown = 3f;
    public float biteDamage = 25f;

    private Transform player;
    private Rigidbody rb;
    private NavMeshAgent agent;
    private float cooldownTimer = 0f;
    private Transform targetZombie;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        agent = GetComponent<NavMeshAgent>();
        
        // Freeze rotations so the companion doesn't fall over
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        // Configure NavMeshAgent parameters
        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.updateRotation = true; // Let NavMesh handle rotation towards target
        }

        PlayerMovement p = FindObjectOfType<PlayerMovement>();
        if (p != null)
        {
            player = p.transform;
            
            // Ignore collisions between companion and player to prevent physical interference
            Collider companionCollider = GetComponent<Collider>();
            Collider playerCollider = p.GetComponent<Collider>();
            if (companionCollider != null && playerCollider != null)
            {
                Physics.IgnoreCollision(companionCollider, playerCollider);
            }
        }
    }

    void FixedUpdate()
    {
        if (player == null) return;

        // Update agent speed dynamically in case it gets changed in editor
        if (agent != null && agent.enabled)
        {
            agent.speed = moveSpeed;
        }

        // 1. COOLDOWN STATE (Returns to player after biting)
        if (cooldownTimer > 0)
        {
            cooldownTimer -= Time.fixedDeltaTime;
            FollowPlayer();
            return;
        }

        // 2. SEARCH FOR THREATS
        SearchForClosestZombie();

        // 3. ATTACK OR FOLLOW STATE
        if (targetZombie != null)
        {
            AttackZombie();
        }
        else
        {
            FollowPlayer();
        }
    }

    void SearchForClosestZombie()
    {
        Zombie[] zombies = FindObjectsOfType<Zombie>();
        float minDistance = detectionRadius;
        targetZombie = null;

        foreach (Zombie z in zombies)
        {
            // Ignore zombies that are dead or already immobilized
            if (z != null && !z.IsDead && !z.IsImmobilized)
            {
                float dist = Vector3.Distance(transform.position, z.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    targetZombie = z.transform;
                }
            }
        }
    }

    void AttackZombie()
    {
        if (targetZombie == null) return;

        Zombie scriptZombie = targetZombie.GetComponent<Zombie>();
        if (scriptZombie == null || scriptZombie.IsDead)
        {
            targetZombie = null;
            return;
        }
        
        float distance = Vector3.Distance(transform.position, targetZombie.position);

        if (distance <= biteRange)
        {
            // Bite the zombie! (deal damage instead of stunning)
            scriptZombie.TakeHit(Vector3.zero, 0f, biteDamage, null);
            Debug.Log($"Companion bit a zombie for {biteDamage} damage!");
            
            // Stop movement, start cooldown, and return to player
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }
            cooldownTimer = biteCooldown;
            targetZombie = null;
        }
        else
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(targetZombie.position);
            }
        }
    }

    void FollowPlayer()
    {
        float distanceToPlayer = Vector3.Distance(transform.position, player.position);
        
        if (distanceToPlayer > followDistance)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(player.position);
            }
        }
        else
        {
            // Stop moving if close enough to player
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }
        }
    }
}
