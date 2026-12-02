using UnityEngine;

public class PlayerAnimationController : MonoBehaviour
{
    [Header("References")]
    public Animator animator;

    private Rigidbody rb;
    private bool isDead = false;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int ShootHash = Animator.StringToHash("Shoot");
    private static readonly int ReloadHash = Animator.StringToHash("Reload");
    private static readonly int TakeDamageHash = Animator.StringToHash("TakeDamage");
    private static readonly int DieHash = Animator.StringToHash("Die");

    void Awake()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        rb = GetComponent<Rigidbody>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
        }
    }

    void FixedUpdate()
    {
        if (animator == null || isDead) return;

        float horizontalSpeed = 0f;
        if (rb != null)
        {
            horizontalSpeed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
        }

        animator.SetFloat(SpeedHash, horizontalSpeed, 0.08f, Time.fixedDeltaTime);
    }

    public void TriggerShoot()
    {
        if (animator == null || isDead) return;
        animator.SetTrigger(ShootHash);
    }

    public void TriggerReload()
    {
        if (animator == null || isDead) return;
        animator.SetTrigger(ReloadHash);
    }

    public void TriggerTakeDamage()
    {
        if (animator == null || isDead) return;
        animator.SetTrigger(TakeDamageHash);
    }

    public void TriggerDie()
    {
        if (animator == null || isDead) return;
        isDead = true;
        animator.SetFloat(SpeedHash, 0f);
        animator.SetTrigger(DieHash);
    }
}