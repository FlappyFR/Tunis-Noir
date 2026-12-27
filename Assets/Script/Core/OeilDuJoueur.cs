using UnityEngine;

/// <summary>
/// La caméra que le joueur regarde vraiment : allumée, qui dessine à l'écran, celle du dessus. Camera.main ne suffit pas :
/// la caméra du joueur n'a pas forcément l'étiquette « MainCamera ». Cherchée deux fois par seconde au plus.
/// </summary>
public static class OeilDuJoueur
{
    private static readonly Camera[] toutes = new Camera[16];
    private static Camera vue;
    private static float prochaine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() { vue = imposee = null; prochaine = 0f; }

    private static Camera imposee;
    /// <summary>À moins de tant de mètres de la caméra du joueur.</summary>
    public static bool Pres(Vector3 point, float metres) { var c = Camera; return c != null && (c.transform.position - point).sqrMagnitude < metres * metres; }
    /// <summary>Pour les essais : cette caméra est celle du joueur, même si elle dessine dans une image. null = de nouveau automatique.</summary>
    public static void Imposer(Camera c) { imposee = c; prochaine = 0f; }

    /// <summary>Null s'il n'y a aucune caméra à l'écran.</summary>
    public static Camera Camera
    {
        get
        {
            if (imposee != null) return imposee;
            if (Time.unscaledTime < prochaine && (vue == null || vue.isActiveAndEnabled)) return vue;
            prochaine = Time.unscaledTime + 0.5f;
            vue = null;
            int n = UnityEngine.Camera.GetAllCameras(toutes); // seulement celles qui sont allumées
            for (int i = 0; i < n; i++)
            {
                var c = toutes[i];
                toutes[i] = null;
                if (c.targetTexture != null || c.cameraType != CameraType.Game) continue; // un rétroviseur, une photo
                if (vue == null || c.depth > vue.depth || c.depth == vue.depth && c.CompareTag("MainCamera")) vue = c;
            }
            return vue;
        }
    }
}
