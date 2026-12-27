using UnityEngine;

/// <summary>
/// Fait arriver la prédiction du jour, quand elle doit arriver : un objet dans la rue, ou une petite scène. Sans jamais le dire au joueur.
/// Ajouté au joueur par ApplicationHoroscope. Aucun effet pendant un combat, ni en voiture. Rien n'apparaît sous ses yeux.
/// </summary>
[DisallowMultipleComponent]
public class ScenesDHoroscope : MonoBehaviour
{
    private float prochain;
    private GameObject pose;
    private HommeEnClaquettes homme;

    /// <summary>L'objet du clin d'œil, s'il est là (essais).</summary>
    public GameObject Pose => pose;
    public HommeEnClaquettes Homme => homme;

    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1.5f;
        // Celui d'hier s'en va quand personne ne regarde
        if (pose != null && jourDePose != Horoscope.Journee && !Discretion.Vue(pose.transform.position, transform, pose.transform, 0.4f, 40f)) Destroy(pose);
        if (!Horoscope.Commence || Horoscope.Fait) return;
        var f = Horoscope.Aujourdhui;
        var suite = Horoscope.SuiteDe(Horoscope.Journee);
        if (f == null || suite == Horoscope.Suite.Rien) { Horoscope.Fait = true; return; }
        // À une heure de la journée qui change : entre 8 h et 20 h, et jusqu'à minuit s'il n'était pas disponible
        double heure = HeureJeu.Total - Horoscope.Journee * 24d;
        if (heure > 24d) { Horoscope.Fait = true; return; }
        if (heure < 8f + 12f * Hasard.De("horoscope heure", Horoscope.Journee)) return;
        if (Affrontement.EnCours || Affrontement.Calme < 20f || !TryGetComponent<ThirdPersonController>(out var p) || !p.isActiveAndEnabled) return;
        if (suite == Horoscope.Suite.ClinDOeil ? f.clinDOeil == null : f.scene == "") { Horoscope.Fait = true; return; }
        Horoscope.Fait = suite == Horoscope.Suite.ClinDOeil ? Poser(f.clinDOeil) : Jouer(f.scene);
    }

    /// <summary>Pose l'objet à 25 à 60 m, sur un sol plat et libre, là où le joueur ne regarde pas.</summary>
    public bool Poser(GameObject modele)
    {
        for (int i = 0; i < 24; i++)
        {
            float a = Random.value * 360f, l = Random.Range(25f, 60f);
            Vector3 la = transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * l;
            if (!Physics.Raycast(la + Vector3.up * 3f, Vector3.down, out var sol, 7f, ~0, QueryTriggerInteraction.Ignore) || sol.normal.y < 0.995f || sol.rigidbody != null) continue;
            if (Physics.CheckBox(sol.point + Vector3.up * 0.75f, new Vector3(0.9f, 0.6f, 0.9f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.Raycast(sol.point + Vector3.up * 0.3f, Vector3.up, 20f, ~0, QueryTriggerInteraction.Ignore)) continue; // à ciel ouvert
            if (Discretion.Vue(sol.point, transform, null, 0.4f)) continue;
            if (pose != null) Destroy(pose);
            pose = Instantiate(modele, sol.point, Quaternion.Euler(0f, Random.value * 360f, 0f));
            pose.name = "Clin d'œil : " + modele.name;
            jourDePose = Horoscope.Journee;
            return true;
        }
        return false;
    }
    private int jourDePose;

    /// <summary>Lance une scène par son nom. Faux : pas possible maintenant, il réessaiera.</summary>
    public bool Jouer(string nom)
    {
        if (nom != "claquettes") return true; // pas encore écrite
        if (homme != null) return false;
        homme = HommeEnClaquettes.Choisir(gameObject);
        return homme != null;
    }
}
