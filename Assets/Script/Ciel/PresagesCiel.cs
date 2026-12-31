using UnityEngine;

/// <summary>
/// Le ciel annonce le temps (docs/CIEL.md, partie 6). Lit le vrai calendrier, jamais l'application : ces signes ne mentent pas. L'horizon jaune du sable est fait par MurDeSable.
/// </summary>
[AddComponentMenu("")] // créé avec CielMeteo
public class PresagesCiel : MonoBehaviour
{
    /// <summary>Voile haut et halo : de la pluie dans les six heures. Nuages qui montent : un orage dans les trois heures. De 0 à 1.</summary>
    public float Pluie { get; private set; } public float Orage { get; private set; }
    /// <summary>L'enclume qui approche : place (x, z), rayon, force. Force nulle : aucune.</summary>
    public Vector4 Enclume { get; private set; }
    /// <summary>Le soir : beau temps demain, le couchant est rouge. Vent fort demain : les étoiles tremblent.</summary>
    public float SoirRouge { get; private set; } public float VentDemain { get; private set; }
    /// <summary>D'ici à la pluie et à l'orage, en heures de jeu. Infini : rien en vue.</summary>
    public float AvantLaPluie { get; private set; } = float.PositiveInfinity; public float AvantLOrage { get; private set; } = float.PositiveInfinity;

    private float prochaine; private double vu, pluie = double.PositiveInfinity, orage = double.PositiveInfinity; private bool beau, vent, neuf = true;

    internal void Suivre(Vector3 ici, float hauteurSoleil, bool toutDeSuite)
    {
        double t = HeureJeu.Total; if (toutDeSuite) neuf = true;
        if (neuf || Time.unscaledTime >= prochaine || System.Math.Abs(t - vu) > 0.5) { prochaine = Time.unscaledTime + 2f; vu = t; Lire(t); }
        AvantLaPluie = (float)(pluie - t); AvantLOrage = (float)(orage - t);
        bool oui = CouchesCiel.Signes; float dt = neuf ? 1f : Time.deltaTime / 6f * Mathf.Clamp(HeureJeu.Vitesse / 24f, 1f, 50f); var e = Meteo.Etat; neuf = false;
        bool sec = e.pluie < 0.1f && !e.orage;
        Pluie = Mathf.MoveTowards(Pluie, oui && sec && AvantLaPluie > 0f && AvantLaPluie <= 6f ? 1f - EtatMeteo.Passage(4.5f, 6f, AvantLaPluie) * 0.6f : 0f, dt);
        Orage = Mathf.MoveTowards(Orage, oui && sec && AvantLOrage > 0f && AvantLOrage <= 3f ? 1f - EtatMeteo.Passage(1.2f, 3.1f, AvantLOrage) : 0f, dt);
        // À une heure de l'orage, elle est à 22 km du côté du vent, puis elle avance vraiment ; sur place, les nuages de l'orage prennent la suite
        float loin = Mathf.Lerp(3000f, 22000f, Mathf.Clamp01(AvantLOrage)), la = !oui || float.IsInfinity(AvantLOrage) || AvantLOrage > 1.1f || e.orage ? 0f : EtatMeteo.Passage(1.1f, 0.95f, AvantLOrage);
        Vector3 v = -e.VersOu * loin; Enclume = new Vector4(ici.x + v.x, ici.z + v.z, 5200f, la);
        bool soir = hauteurSoleil is < 14f and > -12f && HeureJeu.Heure > 12f;
        SoirRouge = oui && soir && beau && e.nuages < 40f ? EtatMeteo.Passage(14f, 5f, hauteurSoleil) : 0f; VentDemain = oui && vent ? 1f : 0f;
    }

    private void Lire(double t)
    {
        pluie = orage = double.PositiveInfinity;
        for (double h = 0.1; h <= 6.2 && double.IsInfinity(pluie); h += 0.2) if (Meteo.A(t + h).pluie > 0.5f) pluie = t + h;
        for (double h = 0.1; h <= 3.2 && double.IsInfinity(orage); h += 0.1) if (Meteo.A(t + h).orage) orage = t + h;
        beau = vent = false; if (HeureJeu.Heure < 12f) return;
        beau = true; double demain = (HeureJeu.Jour + 1) * 24d;
        for (int h = 7; h <= 19; h += 2) { var e = Meteo.A(demain + h); if (e.pluie > 0.1f || e.nuages > 60f || e.poussiere > 0.1f) beau = false; if (e.vent > 50f) vent = true; }
    }
}
