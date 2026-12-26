using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Barre de vie au-dessus de la tête d'un personnage qui a un composant Sante.
/// Verte, puis jaune, puis rouge ; la partie perdue reste visible un instant en clair avant de disparaître.
/// Elle suit la tête même quand le personnage est au sol (ragdoll), et disparaît quand il est mort.
/// </summary>
[RequireComponent(typeof(Sante))]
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

    private Sante health;
    private HumanoidRagdoll ragdoll;
    private CharacterController characterController;
    private float trail = 1f; // partie perdue, qui rattrape la vraie vie après un court délai

    // Toutes les barres actives. Elles sont mises à jour et dessinées par un seul objet (HealthBarRenderer) :
    // un OnGUI et un Update par personnage coûtent cher dès qu'il y a beaucoup de passants et de voitures.
    private static readonly List<HealthBar> active = new List<HealthBar>();

    private void Awake()
    {
        health = GetComponent<Sante>();
        ragdoll = GetComponent<HumanoidRagdoll>();
        characterController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        active.Add(this);
        HealthBarRenderer.EnsureExists();
    }

    private void OnDisable() => active.Remove(this);

    private void Tick(float dt)
    {
        if (Time.time - health.DernierDegat > 0.6f)
            trail = Mathf.MoveTowards(trail, health.Proportion, 0.5f * dt);
        trail = Mathf.Max(trail, health.Proportion);
    }

    /// <summary>Met à jour toutes les barres (appelé une fois par image par HealthBarRenderer).</summary>
    internal static void TickAll(float dt)
    {
        for (int i = 0; i < active.Count; i++) active[i].Tick(dt);
    }

    /// <summary>Dessine toutes les barres (appelé par HealthBarRenderer, pendant l'événement Repaint).</summary>
    internal static void DrawAll()
    {
        if (active.Count == 0) return;
        var cam = Camera.main;
        if (cam == null) return;
        Color previous = GUI.color;
        for (int i = 0; i < active.Count; i++) active[i].Draw(cam);
        GUI.color = previous;
    }

    private Vector3 HeadPosition()
    {
        if (ragdoll != null && ragdoll.IsValid) return ragdoll.Head.position;
        float height = HeightOverride >= 0f ? HeightOverride : characterController != null ? characterController.height : 1.8f;
        return transform.position + Vector3.up * height;
    }

    private void Draw(Camera cam)
    {
        if (health.EstHorsDeCombat) return;
        if (onlyWhenDamaged && health.Proportion >= 1f) return;

        Vector3 screen = cam.WorldToScreenPoint(HeadPosition() + Vector3.up * heightAboveHead);
        if (screen.z <= 0f || screen.z > maxDistance) return; // derrière la caméra ou trop loin

        float scale = Mathf.Clamp(10f / screen.z, 0.5f, 1.6f);
        float w = size.x * scale, h = Mathf.Max(3f, size.y * scale);
        float x = screen.x - w * 0.5f;
        float y = Screen.height - screen.y - h;

        Texture2D tex = Texture2D.whiteTexture;

        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), tex);

        GUI.color = new Color(1f, 0.95f, 0.8f, 0.85f);
        GUI.DrawTexture(new Rect(x, y, w * trail, h), tex);

        float n = health.Proportion;
        GUI.color = n > 0.5f ? Color.Lerp(Color.yellow, new Color(0.2f, 0.85f, 0.2f), (n - 0.5f) * 2f)
                             : Color.Lerp(new Color(0.85f, 0.1f, 0.1f), Color.yellow, n * 2f);
        GUI.DrawTexture(new Rect(x, y, w * n, h), tex);
    }
}
