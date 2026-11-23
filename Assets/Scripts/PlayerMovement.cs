using UnityEngine;
using UnityEngine.InputSystem;
using Lean.Touch;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Configuration")]
    public float moveSpeed = 5f;
    public FloatingJoystick joystick; 
    public FloatingJoystick aimJoystick; // Right joystick for aiming/shooting 

    [Header("Perk Azul (Stamin-Up)")]
    public int bluePerkLevel = 0;
    public bool hasBluePerk => bluePerkLevel >= 1;
    public float dashSpeed = 18f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 4f; // Increased cooldown to 4 seconds

    public float DashCooldownPct => Mathf.Clamp01(cooldownTimer / dashCooldown);

    private Rigidbody rb;
    private Vector3 currentMoveInput = Vector3.zero;

    // Dash state controls
    private bool isDashing = false;
    private float dashTimer = 0f;
    private float cooldownTimer = 0f;
    private Vector3 dashDirection = Vector3.zero;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        // Ensure Z axis is NOT frozen anymore for 3D Isometric movement
        rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    void OnEnable()
    {
        LeanTouch.OnFingerTap += HandleTap;
    }

    void OnDisable()
    {
        LeanTouch.OnFingerTap -= HandleTap;
    }

    void Update()
    {
        if (Mouse.current != null)
{
    Debug.Log(
        "Mouse Position: " + Mouse.current.position.ReadValue() +
        " | Mouse Delta: " + Mouse.current.delta.ReadValue()
    );
}
        // 1. Cooldown Management
        if (cooldownTimer > 0)
        {
            cooldownTimer -= Time.deltaTime;
        }

        // 2. Dash Duration Management
        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0)
            {
                isDashing = false;
            }
            return; // Skip reading normal input during dash
        }

        // 3. Capture movement input (PC Keyboard + Mobile Joystick fallback)
        Vector3 keyboardMove = Vector3.zero;
        if (Keyboard.current != null)
        {
            float x = 0f;
            float z = 0f;

            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) z += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) z -= 1f;

            keyboardMove = new Vector3(x, 0f, z);
        }

        if (keyboardMove.sqrMagnitude > 0.01f)
        {
            currentMoveInput = keyboardMove.normalized;
        }
        else if (joystick != null)
        {
            currentMoveInput = new Vector3(joystick.Horizontal, 0f, joystick.Vertical);
            if (currentMoveInput.magnitude > 1f)
            {
                currentMoveInput.Normalize();
            }
        }
        else
        {
            currentMoveInput = Vector3.zero;
        }

        // 4. Trigger Dash via PC Shift Key
        if (hasBluePerk && Keyboard.current != null && Keyboard.current.shiftKey.wasPressedThisFrame)
        {
            TriggerDash();
        }
    }

    void FixedUpdate()
    {
        // Rotate player to face aiming direction (Twin-Stick or PC Mouse), movement or dash direction
        Vector3 moveDir = isDashing ? dashDirection : currentMoveInput;
        bool isAiming = false;

        // 1. Mobile Right Joystick Aiming
        if (aimJoystick != null && aimJoystick.Direction.magnitude > 0.1f)
        {
            Vector3 aimDir = new Vector3(aimJoystick.Horizontal, 0f, aimJoystick.Vertical);
            Quaternion targetRotation = Quaternion.LookRotation(aimDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * 15f);
            isAiming = true;
        }
        // 2. PC Mouse Aiming (fallback if mouse is active and we aren't moving the right joystick)
       
// 2. PC Mouse Aiming - DIAGNOSTIC
else if (Mouse.current != null &&
         (aimJoystick == null || aimJoystick.Direction.magnitude <= 0.1f))
{
    Vector2 mousePos = Mouse.current.position.ReadValue();

    if (Camera.main == null)
    {
        Debug.LogWarning("ERROR: No se encontró una cámara con tag MainCamera");
        return;
    }

    Ray ray = Camera.main.ScreenPointToRay(mousePos);

    // Línea amarilla: dirección del rayo de la cámara
    Debug.DrawRay(ray.origin, ray.direction * 50f, Color.yellow, 2f, false);

    Plane groundPlane = new Plane(
        Vector3.up,
        new Vector3(0f, transform.position.y, 0f)
    );

    if (groundPlane.Raycast(ray, out float rayDistance))
    {
        Vector3 lookPoint = ray.GetPoint(rayDistance);

        Vector3 lookDir = lookPoint - transform.position;
        Debug.Log($"Mouse: {mousePos} | " +$"LookPoint: {lookPoint} | " +$"Player: {transform.position} | " +$"LookDir: {lookDir}");
        lookDir.y = 0f;

        // Línea roja: dirección hacia donde debe mirar el personaje
        Debug.DrawRay(transform.position,lookDir.normalized * 3f,Color.red,2f,false);

        Debug.Log("MOUSE AIMING FUNCIONANDO");

        if (lookDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDir);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                Time.fixedDeltaTime * 15f
            );

            isAiming = true;
        }
    }
    else
    {
        Debug.LogWarning("ERROR: El rayo no intersecta el plano del suelo");
    }
}
else
{
    if (Mouse.current == null)
        Debug.LogWarning("ERROR: Mouse.current es NULL");
}


        // 3. Fallback to Movement direction if not aiming
        if (!isAiming && moveDir.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(new Vector3(moveDir.x, 0f, moveDir.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * 15f);
        }

        if (isDashing)
        {
            // Override velocity for the dash duration (preserving vertical gravity velocity)
            rb.linearVelocity = new Vector3(dashDirection.x * dashSpeed, rb.linearVelocity.y, dashDirection.z * dashSpeed);

            // Dash electric trail (Blue Perk Level 3)
            if (bluePerkLevel >= 3)
            {
                ApplyDashElectricTrail();
            }
        }
        else
        {
            // Apply normal joystick movement
            rb.linearVelocity = new Vector3(currentMoveInput.x * moveSpeed, rb.linearVelocity.y, currentMoveInput.z * moveSpeed);
        }

        // Anti-launch glitch: Clamp upward Y velocity to prevent being launched high into the air
        if (rb.linearVelocity.y > 6f)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 6f, rb.linearVelocity.z);
        }
    }

    private void ApplyDashElectricTrail()
    {
        // Find zombies within 2 meters of the player
        Collider[] colliders = Physics.OverlapSphere(transform.position, 2f);
        foreach (Collider col in colliders)
        {
            Zombie zombie = col.GetComponent<Zombie>();
            if (zombie != null)
            {
                // Apply 10 damage/sec and 15% slow for 3s
                zombie.ApplyShock(10f * Time.fixedDeltaTime, 3f);
            }
        }
    }

    // Trigger Dash via Mobile Double Tap
    private void HandleTap(LeanFinger finger)
    {
        if (hasBluePerk && finger.TapCount == 2)
        {
            TriggerDash();
        }
    }

    private void TriggerDash()
    {
        if (cooldownTimer > 0 || isDashing) return;

        // Dash in movement direction, or forward if standing still
        dashDirection = currentMoveInput.magnitude > 0.1f ? currentMoveInput.normalized : transform.forward;
        
        isDashing = true;
        dashTimer = dashDuration;
        cooldownTimer = dashCooldown;
        
        Debug.Log("DASH EXECUTED!");
    }
}