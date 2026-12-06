using UnityEngine;

/// <summary>
/// Barre de vie au-dessus de la tête d'un personnage qui a un composant Health.
/// Verte, puis jaune, puis rouge ; la partie perdue reste visible un instant en clair avant de disparaître.
/// Elle suit la tête même quand le personnage est au sol (ragdoll), et disparaît quand il est mort.
/// </summary>
[RequireComponent(typeof(Health))]
public class HealthBar : MonoBehaviour
{
    [Tooltip("Distance maximale à laquelle la barre s'affiche, en mètres.")]
    [SerializeField] private float maxDistance = 30f;
    [Tooltip("Coché : la barre n'apparaît qu'après avoir perdu de la vie.")]
    [SerializeField] private bool onlyWhenDamaged = false;
    [Tooltip("Taille de la barre à 10 m, en pixels.")]
    [SerializeField] private Vector2 size = new Vector2(70f, 8f);
    [Tooltip("Hauteur au-dessus de la tête, en mètres.")]
    [SerializeField] private float heightAboveHead = 0.45f;

    /// <summary>Vrai : la barre n'apparaît qu'après avoir perdu de la vie.</summary>
    public bool OnlyWhenDamaged { get => onlyWhenDamaged; set => onlyWhenDamaged = value; }
    /// <summary>Hauteur de la barre au-dessus de l'objet quand ce n'est pas un personnage, en mètres.</summary>
    public float HeightOverride { get; set; } = -1f;

    private Health health;
    private HumanoidRagdoll ragdoll;
    private CharacterController characterController;
    private float trail = 1f; // partie perdue, qui rattrape la vraie vie après un court délai

    private void Awake()
    {
        health = GetComponent<Health>();
        ragdoll = GetComponent<HumanoidRagdoll>();
        characterController = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (Time.time - health.LastDamageTime > 0.6f)
            trail = Mathf.MoveTowards(trail, health.Normalized, 0.5f * Time.deltaTime);
        trail = Mathf.Max(trail, health.Normalized);
    }

    private Vector3 HeadPosition()
    {
        if (ragdoll != null && ragdoll.IsValid) return ragdoll.Head.position;
        float height = HeightOverride >= 0f ? HeightOverride : characterController != null ? characterController.height : 1.8f;
        return transform.position + Vector3.up * height;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (health.IsDead) return;
        if (onlyWhenDamaged && health.Normalized >= 1f) return;

        var cam = Camera.main;
        if (cam == null) return;

        Vector3 screen = cam.WorldToScreenPoint(HeadPosition() + Vector3.up * heightAboveHead);
        if (screen.z <= 0f || screen.z > maxDistance) return; // derrière la caméra ou trop loin

        float scale = Mathf.Clamp(10f / screen.z, 0.5f, 1.6f);
        float w = size.x * scale, h = Mathf.Max(3f, size.y * scale);
        float x = screen.x - w * 0.5f;
        float y = Screen.height - screen.y - h;

        Texture2D tex = Texture2D.whiteTexture;
        Color previous = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), tex);

        GUI.color = new Color(1f, 0.95f, 0.8f, 0.85f);
        GUI.DrawTexture(new Rect(x, y, w * trail, h), tex);

        float n = health.Normalized;
        GUI.color = n > 0.5f ? Color.Lerp(Color.yellow, new Color(0.2f, 0.85f, 0.2f), (n - 0.5f) * 2f)
                             : Color.Lerp(new Color(0.85f, 0.1f, 0.1f), Color.yellow, n * 2f);
        GUI.DrawTexture(new Rect(x, y, w * n, h), tex);

        GUI.color = previous;
    }
}
