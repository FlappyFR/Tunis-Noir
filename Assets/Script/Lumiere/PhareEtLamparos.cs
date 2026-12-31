using UnityEngine;

/// <summary>Le port la nuit (docs/LUMIERE.md, partie 10) : le phare balaie la ville en 10 s, sans aucune vraie lumière, et les lamparos des pêcheurs font une ligne au large. À poser en haut du phare ; son vrai emplacement viendra avec la carte.</summary>
public class PhareEtLamparos : MonoBehaviour
{
    public const float Tour = 10f;
    [Tooltip("Longueur du cône, en mètres.")] public float portee = 400f;
    [Tooltip("Vers le large, et à quelle distance.")] public float capDuLarge = 90f, large = 700f;
    [Tooltip("Hauteur de la mer.")] public float mer;
    /// <summary>L'angle du phare, en degrés, et le nombre de lamparos dehors.</summary>
    public float Angle { get; private set; }
    public int Lamparos { get; private set; }

    private void LateUpdate()
    {
        Lamparos = 0;
        var jour = JourEtNuit.DeLaScene; if (!JourEtNuit.Actif || jour == null) return;
        float nuit = Mathf.InverseLerp(0f, -6f, jour.Hauteur); if (nuit <= 0f) return;
        Angle = OptionsDuJoueur.Actuelles.lumieresFixes ? 0f : Mathf.Repeat(Time.time * 360f / Tour, 360f);
        var sens = Quaternion.Euler(0f, Angle, 0f); var teinte = new Color(1f, 0.96f, 0.86f);
        ConesDeLumiere.Ajouter(transform.position, sens, portee, 0.6f, portee * 0.045f, teinte, 0.06f * nuit * ConesDeLumiere.Air, 40f, true);
        // Quand il regarde l'œil, un éclat
        var cam = OeilDuJoueur.Camera; if (cam == null) return;
        float face = Mathf.Clamp01(1f - Vector3.Angle(sens * Vector3.forward, Vector3.ProjectOnPlane(cam.transform.position - transform.position, Vector3.up)) / 12f);
        HalosFeux.Ajouter(transform.position, sens * Vector3.forward, teinte * ((0.6f + 4f * face * face) * nuit), 1.2f + 3f * face, -1f);
        // Les lamparos partent au coucher, rentrent avant l'aube, et restent au port quand la mer est agitée
        float h = HeureJeu.Heure; var (lever, coucher) = JourEtNuit.LeverEtCoucher(HeureJeu.Jour);
        if (h < coucher && h > lever - 1.5f || Meteo.Actif && (Meteo.Etat.vent > 35f || Meteo.Etat.orage)) return;
        int soir = (int)System.Math.Floor((HeureJeu.Total - 12d) / 24d), n = 8 + Hasard.Entier("lamparos", 8, soir); Lamparos = n; var vers = Quaternion.Euler(0f, capDuLarge, 0f);
        for (int i = 0; i < n; i++)
        {
            float x = (i - n * 0.5f + Hasard.De("lamparo x", soir, i)) * 55f, z = large + Hasard.De("lamparo z", soir, i) * 160f, t = Time.time * 0.25f + i * 1.7f;
            Vector3 p = transform.position + vers * new Vector3(x + Mathf.Sin(t * 0.3f) * 1.5f, 0f, z); p.y = mer + 1.6f + Mathf.Sin(t) * 0.25f;
            HalosFeux.Ajouter(p, Vector3.up, new Color(1f, 0.85f, 0.6f) * (0.7f * nuit), 0.5f, -1f);
        }
    }
}
