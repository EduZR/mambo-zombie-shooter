using UnityEngine;
using UnityEngine.AI;

public class WaveManager : MonoBehaviour
{
    [Header("Wave Configuration")]
    public GameObject zombiePrefab;
    public float spawnInterval = 1.5f;
    public float spawnRadius = 12f;
    public float minSpawnDistance = 5f;
    public float restTime = 5f; // Seconds of peace between rounds

    [Header("Arena Bounds (Fallback if walls not found)")]
    public Vector2 arenaMinXZ = new Vector2(-23f, -33.5f);
    public Vector2 arenaMaxXZ = new Vector2(23.5f, 13.5f);
    public float wallPadding = 1.5f;

    [Header("Progression")]
    public int currentRound = 1;
    public int baseZombies = 3;
    public int zombiesPerRound = 2;

    private Transform playerTransform;
    private float timer = 0f;
    private int zombiesSpawned = 0;
    private bool isResting = false;

    private NavMeshPath spawnPath;
    private Zombie activeBossInstance = null;
    private bool bossSpawnedInThisRound = false;

    public bool IsResting => isResting;
    public float RestTime => restTime;
    public float Timer => timer;

    void Start()
    {
        PlayerMovement player = FindObjectOfType<PlayerMovement>();
        if (player != null)
        {
            playerTransform = player.transform;
        }
        else
        {
            PlayerHealth playerHealth = FindObjectOfType<PlayerHealth>();
            if (playerHealth != null)
            {
                playerTransform = playerHealth.transform;
            }
        }
        
        Debug.Log($"Round {currentRound} Started!");

        DetectArenaWallBounds();

        Debug.Log($"Round {currentRound} Started! Arena bounds X:[{arenaMinXZ.x:F1}, {arenaMaxXZ.x:F1}] Z:[{arenaMinXZ.y:F1}, {arenaMaxXZ.y:F1}]");
    }

    private void DetectArenaWallBounds()
    {
        GameObject eastWall = GameObject.Find("ParedEste");
        GameObject westWall = GameObject.Find("ParedOeste");
        GameObject northWall = GameObject.Find("ParedNorte");
        GameObject southWall = GameObject.Find("ParedSur");

        if (eastWall != null)
        {
            Collider c = eastWall.GetComponent<Collider>();
            float innerX = c != null ? c.bounds.min.x : eastWall.transform.position.x - 1f;
            arenaMaxXZ.x = innerX - wallPadding;
        }

        if (westWall != null)
        {
            Collider c = westWall.GetComponent<Collider>();
            float innerX = c != null ? c.bounds.max.x : westWall.transform.position.x + 1f;
            arenaMinXZ.x = innerX + wallPadding;
        }

        if (northWall != null)
        {
            Collider c = northWall.GetComponent<Collider>();
            float innerZ = c != null ? c.bounds.min.z : northWall.transform.position.z - 1f;
            arenaMaxXZ.y = innerZ - wallPadding;
        }

        if (southWall != null)
        {
            Collider c = southWall.GetComponent<Collider>();
            float innerZ = c != null ? c.bounds.max.z : southWall.transform.position.z + 1f;
            arenaMinXZ.y = innerZ + wallPadding;
        }
    }

    void Update()
    {
        if (playerTransform == null || zombiePrefab == null) return;

        // 1. REST LOGIC
        if (isResting)
        {
            timer += Time.deltaTime;
            if (timer >= restTime)
            {
                AdvanceRound();
            }
            return;
        }

        bool isBossRound = (currentRound % 5 == 0);

        // 2. BOSS ROUND LOGIC
        if (isBossRound)
        {
            // Spawn the boss once
            if (!bossSpawnedInThisRound)
            {
                SpawnZombie(true);
            }

            // Check if boss died
            if (bossSpawnedInThisRound && (activeBossInstance == null || activeBossInstance.IsDead))
            {
                Debug.Log("BOSS DEFEATED! Clearing remaining minions...");

                // Clear all living minion zombies in scene (leave boss death animation intact)
                Zombie[] remainingZombies = FindObjectsOfType<Zombie>();
                foreach (Zombie z in remainingZombies)
                {
                    if (z != null && z != activeBossInstance && !z.IsDead)
                    {
                        Destroy(z.gameObject);
                    }
                }

                StartRest();
                return;
            }

            // Spawn normal zombies as minions continuously while boss is alive
            timer += Time.deltaTime;
            if (timer >= spawnInterval)
            {
                SpawnZombie(false);
                timer = 0f;
            }
            return;
        }

        // 3. NORMAL ROUND LOGIC
        int zombiesForThisRound = baseZombies + (currentRound * zombiesPerRound);

        // Round end verification for normal rounds (ignore corpses playing death animation)
        if (zombiesSpawned >= zombiesForThisRound)
        {
            if (!HasLivingZombies())
            {
                StartRest();
            }
            return;
        }

        // Enemy spawning for normal rounds
        timer += Time.deltaTime;
        if (timer >= spawnInterval)
        {
            SpawnZombie(false);
            timer = 0f;
        }
    }

    private bool HasLivingZombies()
    {
        Zombie[] zombies = FindObjectsOfType<Zombie>();
        foreach (Zombie z in zombies)
        {
            if (z != null && !z.IsDead)
            {
                return true;
            }
        }
        return false;
    }

    private Vector3 GetValidSpawnPosition()
    {
        Vector3 playerPos = playerTransform.position;
        float baseAngle = Random.Range(0f, Mathf.PI * 2f);
        const int attempts = 16;

        // Try evenly-spaced angles around a random start offset to find an in-bounds NavMesh position
        for (int i = 0; i < attempts; i++)
        {
            float angle = baseAngle + (i * (Mathf.PI * 2f / attempts));
            Vector3 candidate = new Vector3(
                playerPos.x + Mathf.Cos(angle) * spawnRadius,
                playerPos.y,
                playerPos.z + Mathf.Sin(angle) * spawnRadius
            );

            // Reject candidates outside the walled arena
            if (candidate.x < arenaMinXZ.x || candidate.x > arenaMaxXZ.x ||
                candidate.z < arenaMinXZ.y || candidate.z > arenaMaxXZ.y)
            {
                continue;
            }

            // Snap to NavMesh so zombies don't spawn inside obstacles
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                if (hit.position.x >= arenaMinXZ.x && hit.position.x <= arenaMaxXZ.x &&
                    hit.position.z >= arenaMinXZ.y && hit.position.z <= arenaMaxXZ.y &&
                    Vector3.Distance(new Vector3(hit.position.x, playerPos.y, hit.position.z), playerPos) >= minSpawnDistance)
                {
                    return hit.position;
                }
            }
            else
            {
                return candidate;
            }
        }

        // Safe fallback: pick point towards arena center away from the player and clamp inside walls
        Vector3 arenaCenter = new Vector3((arenaMinXZ.x + arenaMaxXZ.x) * 0.5f, playerPos.y, (arenaMinXZ.y + arenaMaxXZ.y) * 0.5f);
        Vector3 dirToCenter = (arenaCenter - playerPos);
        dirToCenter.y = 0f;
        if (dirToCenter.sqrMagnitude < 0.01f) dirToCenter = Vector3.forward;
        dirToCenter.Normalize();

        Vector3 fallback = playerPos + dirToCenter * Mathf.Max(minSpawnDistance, spawnRadius * 0.75f);
        fallback.x = Mathf.Clamp(fallback.x, arenaMinXZ.x, arenaMaxXZ.x);
        fallback.z = Mathf.Clamp(fallback.z, arenaMinXZ.y, arenaMaxXZ.y);

        if (NavMesh.SamplePosition(fallback, out NavMeshHit fallbackHit, 5f, NavMesh.AllAreas))
        {
            return fallbackHit.position;
        }

        return fallback;
    }

    void SpawnZombie(bool isBoss)
    {
        Vector3 spawnPosition = FindValidSpawnPosition();

        GameObject newEnemy = Instantiate(zombiePrefab, spawnPosition, Quaternion.identity);

        Zombie zombieScript = newEnemy.GetComponent<Zombie>();
        if (zombieScript != null)
        {
            // 10% health increase per round (accumulative)
            float hpMult = 1f + (currentRound - 1) * 0.1f;
            // 5% damage increase per round (accumulative)
            float dmgMult = 1f + (currentRound - 1) * 0.05f;
            // 5% speed increase every 3 rounds (accumulative)
            float speedMult = 1f + Mathf.FloorToInt((currentRound - 1) / 3f) * 0.05f;

            // Apply round difficulty scaling
            zombieScript.ScaleStats(hpMult, dmgMult, speedMult);

            if (isBoss)
            {
                // Double their physical scale
                newEnemy.transform.localScale = new Vector3(2f, 2f, 2f);
                // Miniboss gets 3x scaled HP
                zombieScript.ScaleStats(3f, 1f, 1f);
                zombieScript.isBoss = true;

                activeBossInstance = zombieScript;
                bossSpawnedInThisRound = true;

                Debug.Log($"WARNING! GIANT MINIBOSS ROUND {currentRound} STARTED! HP: {zombieScript.maxHealth}");
            }
            else
            {
                zombiesSpawned++;
            }
        }
    }

    private Vector3 FindValidSpawnPosition()
    {
        const float minArenaX = -22.5f;
        const float maxArenaX = 22.5f;
        const float minArenaZ = -32.5f;
        const float maxArenaZ = 12.5f;
        const float minPlayerDist = 6.5f;

        // Player's position on the NavMesh, used to make sure each spawn can actually
        // walk to the player (rejects isolated NavMesh islands such as crypt roofs)
        bool hasPlayerNavPos = NavMesh.SamplePosition(playerTransform.position, out NavMeshHit playerNavHit, 3.0f, NavMesh.AllAreas);
        if (spawnPath == null) spawnPath = new NavMeshPath();

        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(spawnRadius * 0.85f, spawnRadius * 1.2f);
            float candidateX = Mathf.Clamp(playerTransform.position.x + Mathf.Cos(angle) * dist, minArenaX, maxArenaX);
            float candidateZ = Mathf.Clamp(playerTransform.position.z + Mathf.Sin(angle) * dist, minArenaZ, maxArenaZ);
            Vector3 candidate = new Vector3(candidateX, playerTransform.position.y, candidateZ);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4.0f, NavMesh.AllAreas))
            {
                Vector2 flatDelta = new Vector2(hit.position.x - playerTransform.position.x, hit.position.z - playerTransform.position.z);
                if (flatDelta.sqrMagnitude < minPlayerDist * minPlayerDist) continue;

                if (hasPlayerNavPos)
                {
                    bool reachable = NavMesh.CalculatePath(hit.position, playerNavHit.position, NavMesh.AllAreas, spawnPath)
                                     && spawnPath.status == NavMeshPathStatus.PathComplete;
                    if (!reachable) continue;
                }

                return hit.position + Vector3.up * 0.1f;
            }
        }

        // Fallback clamped to arena bounds and snapped to NavMesh if available
        float fallbackAngle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 fallback = new Vector3(
            Mathf.Clamp(playerTransform.position.x + Mathf.Cos(fallbackAngle) * spawnRadius, minArenaX, maxArenaX),
            playerTransform.position.y,
            Mathf.Clamp(playerTransform.position.z + Mathf.Sin(fallbackAngle) * spawnRadius, minArenaZ, maxArenaZ)
        );

        if (NavMesh.SamplePosition(fallback, out NavMeshHit fallbackHit, 6.0f, NavMesh.AllAreas))
        {
            return fallbackHit.position + Vector3.up * 0.1f;
        }

        return fallback;
    }

    void StartRest()
    {
        isResting = true;
        timer = 0f;
        Debug.Log($"Round {currentRound} Cleared! Resting for {restTime} seconds...");
    }

    void AdvanceRound()
    {
        currentRound++;
        zombiesSpawned = 0;
        isResting = false;
        timer = 0f;
        bossSpawnedInThisRound = false;
        activeBossInstance = null;

        if (currentRound % 5 == 0)
        {
            Debug.Log($"ROUND {currentRound}: PREPARE FOR THE BOSS!");
        }
        else
        {
            Debug.Log($"Round {currentRound} Started!");
        }
    }
}
