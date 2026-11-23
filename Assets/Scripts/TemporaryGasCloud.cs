using UnityEngine;

public class TemporaryGasCloud : MonoBehaviour
{
    public float lifetime = 2f;
    public float damagePerSecond = 8f;

    private float timer = 0f;

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= lifetime)
        {
            Destroy(gameObject);
        }
    }

    void OnTriggerStay(Collider other)
    {
        Zombie zombie = other.GetComponent<Zombie>();
        if (zombie != null)
        {
            zombie.ApplyPoison();
            zombie.TakeDamage(damagePerSecond * Time.deltaTime);
        }
    }
}
