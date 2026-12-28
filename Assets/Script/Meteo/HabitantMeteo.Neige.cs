using UnityEngine;

/// <summary>Ce que chacun fait la nuit de la neige (docs/METEO.md, partie 8). Personne ne se fait mal.</summary>
public partial class HabitantMeteo
{
    /// <summary>Le jeune en scooter : trois chutes en dix mètres, puis il recommence à pied.</summary>
    public const int ChutesDuJeune = 3;
    public int Chutes { get; private set; }
    private float prochaineChute, relever = -1f;

    private void NuitBlanche()
    {
        if (!NuitDeNeige.EnCours) { if (Chutes > 0 && !lui.Corps.Debout) lui.Corps.SeRelever(); else Chutes = 0; return; }
        if (role != RoleDeRue.JeuneEnScooter || lui.Corps == null) return;
        var c = lui.Corps;
        if (!c.Debout) { if (relever > 0f && Time.time > relever && c.SeRelever()) relever = -1f; return; }
        if (Chutes >= ChutesDuJeune) return;
        // Dix mètres à faire, et la rue s'en va sous ses pieds
        lui.PosteImpose = (poste0 + transform.parent.forward * 10.5f, transform.parent.forward, 2.2f);
        if (prochaineChute == 0f) prochaineChute = Time.time + 2.5f;
        if (Time.time < prochaineChute || !lui.Disponible || !NuitDeNeige.Sous(transform.position) || !OeilDuJoueur.Pres(transform.position, 40f)) return;
        if (!c.Effondrer(transform.forward * 1.6f + Vector3.up * 0.4f, 0.9f, 0.2f, 0.6f)) return;
        Chutes++;
        (relever, prochaineChute) = (Time.time + 1.6f, Time.time + 6f);
    }
}
