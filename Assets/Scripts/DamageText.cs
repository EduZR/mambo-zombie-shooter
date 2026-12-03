using UnityEngine;
using TMPro;

public class DamageText : MonoBehaviour
{
    [Header("Settings")]
    public float floatSpeed = 1.5f;
    public float lifetime = 0.8f;
    public float fadeSpeed = 3f;
    public Vector3 randomOffset = new Vector3(0.3f, 0.1f, 0.3f);

    private TextMeshPro textMesh;
    private Color originalColor;
    
    private float age = 0f;

    void Awake()
    {
        textMesh = GetComponent<TextMeshPro>();
        if (textMesh != null)
        {
            originalColor = textMesh.color;

            // Arcade-neon look: heavy italic numbers with a glow in their own colour
            float size = textMesh.fontSize;
            NeonUI.StyleText(textMesh, true, NeonUI.WithAlpha(originalColor, 0.6f), 0.35f);
            textMesh.fontSize = size;
        }

        // Apply a small random offset so multiple damage numbers don't overlay exactly
        transform.position += new Vector3(
            Random.Range(-randomOffset.x, randomOffset.x),
            Random.Range(-randomOffset.y, randomOffset.y),
            Random.Range(-randomOffset.z, randomOffset.z)
        );

        // Make sure it looks towards the camera (facing billboard style)
        if (Camera.main != null)
        {
            transform.forward = Camera.main.transform.forward;
        }
    }

    public void Setup(float damageAmount)
    {
        if (textMesh == null) textMesh = GetComponent<TextMeshPro>();
        
        // Show as rounded integer
        textMesh.text = Mathf.RoundToInt(damageAmount).ToString();
    }

    void Update()
    {
        // Rise upward
        transform.position += Vector3.up * floatSpeed * Time.deltaTime;

        // Fade out
        age += Time.deltaTime;
        if (textMesh != null)
        {
            float alpha = Mathf.Clamp01(1f - (age / lifetime));
            textMesh.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
        }

        if (age >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
