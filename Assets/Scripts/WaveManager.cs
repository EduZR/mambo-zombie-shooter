using UnityEngine;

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
        float angle = Random.Range(0f, Mathf.PI * 2);
        float x = Mathf.Cos(angle) * spawnRadius;
        float z = Mathf.Sin(angle) * spawnRadius;
        Vector3 spawnPosition = new Vector3(playerTransform.position.x + x, playerTransform.position.y, playerTransform.position.z + z);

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
