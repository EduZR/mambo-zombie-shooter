using System.Collections.Generic;
using UnityEngine;

public class PlayerAnimationController : MonoBehaviour
{
    [Header("References")]
    public Animator animator;

    private Rigidbody rb;
    private PlayerHealth playerHealth;
    private bool isDead = false;
    private readonly HashSet<int> validParameters = new HashSet<int>();

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int ShootHash = Animator.StringToHash("Shoot");
    private static readonly int ReloadHash = Animator.StringToHash("Reload");
    private static readonly int MeleeHash = Animator.StringToHash("Melee");
    private static readonly int ThrowGrenadeHash = Animator.StringToHash("ThrowGrenade");
    private static readonly int DashHash = Animator.StringToHash("Dash");
    private static readonly int TakeDamageHash = Animator.StringToHash("TakeDamage");
    private static readonly int DieHash = Animator.StringToHash("Die");

    public static PlayerAnimationController GetOrAdd(GameObject target)
    {
        if (target == null) return null;
        PlayerAnimationController ctrl = target.GetComponent<PlayerAnimationController>();
        if (ctrl == null)
        {
            ctrl = target.AddComponent<PlayerAnimationController>();
        }
        return ctrl;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerHealth = GetComponent<PlayerHealth>();
        EnsureAnimatorInitialized();
    }

    private bool EnsureAnimatorInitialized()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator == null) return false;

        animator.applyRootMotion = false;

        if (validParameters.Count == 0 && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                validParameters.Add(param.nameHash);
            }
        }

        return true;
    }

    private bool HasParameter(int hash)
    {
        if (!EnsureAnimatorInitialized()) return false;
        if (validParameters.Count == 0) return true;
        return validParameters.Contains(hash);
    }

    void FixedUpdate()
    {
        if (!EnsureAnimatorInitialized()) return;

        if (isDead || (playerHealth != null && playerHealth.currentHealth <= 0f))
        {
            if (HasParameter(SpeedHash))
            {
                animator.SetFloat(SpeedHash, 0f);
            }
            return;
        }

        float horizontalSpeed = 0f;
        if (rb != null)
        {
            horizontalSpeed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
        }

        if (HasParameter(SpeedHash))
        {
            animator.SetFloat(SpeedHash, horizontalSpeed, 0.08f, Time.fixedDeltaTime);
        }
    }

    public void TriggerShoot()
    {
        if (isDead || !HasParameter(ShootHash)) return;
        animator.SetTrigger(ShootHash);
    }

    public void TriggerReload()
    {
        if (isDead || !HasParameter(ReloadHash)) return;
        animator.SetTrigger(ReloadHash);
    }

    public void TriggerMelee()
    {
        if (isDead || !HasParameter(MeleeHash)) return;
        animator.SetTrigger(MeleeHash);
    }

    public void TriggerThrowGrenade()
    {
        if (isDead || !HasParameter(ThrowGrenadeHash)) return;
        animator.SetTrigger(ThrowGrenadeHash);
    }

    public void TriggerDash()
    {
        if (isDead || !HasParameter(DashHash)) return;
        animator.SetTrigger(DashHash);
    }

    public void TriggerTakeDamage()
    {
        if (isDead || !HasParameter(TakeDamageHash)) return;
        animator.SetTrigger(TakeDamageHash);
    }

    public void TriggerDie()
    {
        if (isDead) return;
        isDead = true;

        if (!EnsureAnimatorInitialized()) return;

        if (HasParameter(SpeedHash))
        {
            animator.SetFloat(SpeedHash, 0f);
        }
        if (HasParameter(TakeDamageHash))
        {
            animator.ResetTrigger(TakeDamageHash);
        }
        if (HasParameter(DieHash))
        {
            animator.SetTrigger(DieHash);
        }
    }
}
