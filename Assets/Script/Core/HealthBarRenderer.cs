using UnityEngine;

/// <summary>
/// Objet invisible créé automatiquement : met à jour et dessine toutes les barres de vie en une seule fois.
/// Rien à mettre dans la scène.
/// </summary>
[AddComponentMenu("")] // pas dans le menu Add Component : il se crée tout seul
public class HealthBarRenderer : MonoBehaviour
{
    private static HealthBarRenderer instance;

    public static void EnsureExists()
    {
        if (instance != null || !Application.isPlaying) return;
        var go = new GameObject("HealthBarRenderer") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HealthBarRenderer>();
    }

    private void Update() => HealthBar.TickAll(Time.deltaTime);

    private void OnGUI()
    {
        if (Event.current.type == EventType.Repaint) HealthBar.DrawAll();
    }
}
