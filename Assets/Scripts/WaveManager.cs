using UnityEngine;
using UnityEngine.AI;

public class WaveManager : MonoBehaviour
{
    [Header("Wave Configuration")]
    public GameObject zombiePrefab;
    public float spawnInterval = 1.5f; 
    public float spawnRadius = 12f; 
    public float restTime = 5f; // Seconds of peace between rounds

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
            if (bossSpawnedInThisRound && activeBossInstance == null)
            {
                Debug.Log("BOSS DEFEATED! Clearing remaining minions...");
                
                // Clear all minion zombies in scene
                Zombie[] remainingZombies = FindObjectsOfType<Zombie>();
                foreach (Zombie z in remainingZombies)
                {
                    if (z != null) Destroy(z.gameObject);
                }
                
                StartRest();
                return;
            }

            // Spawn normal zombies as minions continuously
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

        // Round end verification for normal rounds
        if (zombiesSpawned >= zombiesForThisRound)
        {
            if (FindObjectsOfType<Zombie>().Length == 0)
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
