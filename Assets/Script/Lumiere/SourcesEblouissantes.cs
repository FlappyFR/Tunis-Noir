using UnityEngine;

/// <summary>Qui est ébloui, et par quoi (docs/LUMIERE.md, partie 9) : pleins phares à 30 m, soleil bas dans le dos du joueur, sortie d'un coin sombre. Ebloui joue la réaction. Une personne sur cinq est regardée à chaque passage.</summary>
[AddComponentMenu("")] // créé tout seul
public class SourcesEblouissantes : MonoBehaviour
{
    public const float Phares = 30f, AngleLampe = 30f, AngleSoleil = 20f;
    public static bool Actif { get; set; } = true;
    /// <summary>Un conducteur a tes pleins phares dans les yeux : il devrait lever le pied et répondre d'un appel de phares. La conduite ne l'écoute pas encore.</summary>
    public static event System.Action<HabitacleAuVolant> ConducteurEbloui;
    public struct HabitacleAuVolant { public CarController voiture; public Vector3 source; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; ConducteurEbloui = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Éblouissement").AddComponent<SourcesEblouissantes>().gameObject);
    private int tour; private float prochain;

    private void Update()
    {
        if (!Actif || !Eclairement.EnMarche || Time.time < prochain) return;
        prochain = Time.time + 0.05f; tour++;
        var j = JoueurDansLaRue.Lire(); if (!j.existe) return;
        var astre = RenderSettings.sun; float h = JourEtNuit.DeLaScene.Hauteur; Vector3 vers = astre != null ? -astre.transform.forward : Vector3.up;
        var f = FeuxVehicule.DuJoueur; bool pleins = f != null && f.AuVolant && f.PleinsPhares && f.Phares;
        for (int i = tour % 5; i < PedestrianAI.All.Count; i += 5)
        {
            var p = PedestrianAI.All[i]; if (p == null || p.Corps == null || !p.Corps.Valide || !p.Corps.Debout) continue;
            var os = p.Corps.Squelette; Vector3 tete = os.Tete.position + Vector3.up * 0.06f; if ((tete - j.tete).sqrMagnitude > 45f * 45f) continue;
            Vector3 face = os.Tete.rotation * Quaternion.Inverse(os.ReposTete) * Vector3.forward;
            bool jour = Eclairement.Soleil > 0.05f, auSoleil = jour && !Physics.Raycast(tete, vers, 200f, ~0 & ~(1 << 2), QueryTriggerInteraction.Ignore);
            var e = Ebloui.De(p.Corps);
            e.Lumiere(auSoleil, jour);
            // Le soleil bas, en face, sans obstacle : tant qu'il regarde par là
            if (auSoleil && h is >= 2f and <= 20f && Vector3.Angle(face, vers) < AngleSoleil) e.ParLeSoleil(tete + vers * 5f);
            if (!pleins || Eclairement.Chez(tete, auSoleil) >= 0.3f) continue;
            Vector3 phare = f.transform.TransformPoint(0f, 0.7f, 2f), d = phare - tete;
            if (d.sqrMagnitude < Phares * Phares && Vector3.Angle(face, d) < AngleLampe && Vector3.Angle(f.transform.forward, -d) < 25f && !Physics.Linecast(tete + d.normalized * 0.5f, phare + f.transform.forward * 0.6f, ~0, QueryTriggerInteraction.Ignore)) e.Eblouir(phare, null);
        }
        if (!pleins || tour % 10 != 0) return;
        foreach (var v in EnterableVehicle.All) if (v != null && v.transform != f.transform && v.TryGetComponent<CarController>(out var c) && c.AIControlled) { Vector3 d = v.transform.position - f.transform.position; if (d.sqrMagnitude < Phares * Phares && Vector3.Angle(f.transform.forward, d) < 15f && Vector3.Angle(v.transform.forward, -d) < AngleLampe) ConducteurEbloui?.Invoke(new HabitacleAuVolant { voiture = c, source = f.transform.position }); }
    }
}
