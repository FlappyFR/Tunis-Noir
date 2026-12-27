#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>Outil de développement : vitesse de la voiture conduite, en bas à droite. Absent du jeu final.</summary>
public class DevSpeedometer : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("Compteur (dev)") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<DevSpeedometer>();
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        foreach (var vehicle in EnterableVehicle.All)
            if (vehicle.Car != null && vehicle.Car.HasDriver)
            {
                GUI.skin.label.fontSize = 28;
                GUI.Label(new Rect(Telephone.DuJoueur != null && Telephone.DuJoueur.Vue.Montee > 0f ? 24f : Screen.width - 170f, Screen.height - 55f, 160f, 45f), $"{vehicle.Car.SpeedKmh:0} km/h");
                GUI.skin.label.fontSize = 0;
                return;
            }
    }
}
#endif
