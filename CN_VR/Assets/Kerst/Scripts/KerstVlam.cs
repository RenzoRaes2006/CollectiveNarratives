using UnityEngine;

/// <summary>Laat de vlamkaarten in de haard zacht flakkeren (alleen schaal, geen allocaties).</summary>
public class KerstVlam : MonoBehaviour
{
    [Tooltip("Hoe sterk de vlam beweegt.")] public float sterkte = 0.16f;
    [Tooltip("Hoe snel de vlam beweegt.")] public float snelheid = 5f;
    Vector3 basis;

    void OnEnable() { basis = transform.localScale; }
    void OnDisable() { transform.localScale = basis; }

    void Update()
    {
        float t = Time.time * snelheid;
        float h = Mathf.PerlinNoise(t, 0.3f) - 0.5f, w = Mathf.PerlinNoise(0.7f, t * 0.8f) - 0.5f;
        transform.localScale = new Vector3(basis.x * (1f + w * sterkte), basis.y * (1f + h * sterkte * 2f), basis.z);
    }
}
