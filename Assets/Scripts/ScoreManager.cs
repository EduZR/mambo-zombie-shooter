using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("Points & Stats")]
    [SerializeField] private int points = 0;
    [SerializeField] private int kills = 0;

    public int Points => points;
    public int Kills => kills;

    void Awake()
    {
        // Singleton pattern: Ensure only one ScoreManager exists
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void AddPoints(int amount)
    {
        points += amount;
        Debug.Log($"Points Added: +{amount} PTS. Total Score: {points} PTS");
    }

    public bool SpendPoints(int amount)
    {
        if (points >= amount)
        {
            points -= amount;
            Debug.Log($"Points Spent: -{amount} PTS. Total Score: {points} PTS");
            return true;
        }
        
        Debug.Log($"Not enough points! Need {amount} PTS. Current: {points} PTS");
        return false;
    }

    public void RegisterKill()
    {
        kills++;
    }

    public void ResetPoints()
    {
        points = 0;
        kills = 0;
    }
}
