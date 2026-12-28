using UnityEngine;

/// <summary>Panneau de test de la météo (touche F9) : choisir un temps, passer un jour, remplir une flaque, changer le drainage, déclencher un éclair. Affiche toutes les valeurs d'EtatMeteo.</summary>
[AddComponentMenu("")] // créé tout seul
public partial class PanneauMeteo : PanneauBase
{
    protected override string Touche => "f9";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Panneau de la météo").AddComponent<PanneauMeteo>().gameObject);

    protected override void Awake()
    {
        base.Awake();
        Ajouter("Jour", () => $"{HeureJeu.Jour}, {HeureJeu.Texte}, {Climat.SaisonDu(HeureJeu.Jour)}{(Meteo.Verrouillee ? $", verrouillée ({Meteo.RaisonDuVerrou})" : "")}");
        Ajouter("Temps", () => { var e = Meteo.Etat; return $"{e.ciel} : nuages {e.nuages:0} %, pluie {e.pluie:0.0} mm/h, neige {e.neige:0.00}{(e.orage ? ", orage" : "")}"; });
        Ajouter("Vent", () => { var e = Meteo.Etat; return $"{e.vent:0} km/h de {e.direction:0}°, poussière {e.poussiere:0.00}, brume {e.brume:0.00}"; });
        Ajouter("Air", () => { var e = Meteo.Etat; return $"{e.temperature:0.0}° (ressenti {e.Ressenti:0.0}°), humidité {e.humidite:0} %, visibilité {e.visibilite:0} m, lumière {e.lumiere:0.00}"; });
        Ajouter("Gens", () => { var e = Meteo.Etat; return $"piétons × {e.pietons:0.00}, voitures × {e.voitures:0.00}, vue × {e.vue:0.00}, ouïe × {e.ouie:0.00}, gêne {e.gene:0}"; });
        Ajouter("Sol", () => $"humidité {SolMouille.Humidite:0.00}, nappe {SolMouille.EauSurLaRoute:0.0} mm, creux remplis à {SolMouille.D.plein:0.0} mm (- {SolMouille.D.evapore:0.0}), sable {SolMouille.Sable:0.00}, grêle {SolMouille.Grele:0.00}{(SolMouille.Savonneux ? ", première pluie" : "")}");
        Ajouter("Ici", () => { var j = JoueurDansLaRue.Lire(); return !j.existe ? "–" : $"{(CarteAbri.Abrite(j.tete) ? "abrité" : "dehors")}, eau sous les pieds {CarteFlaques.Profondeur(j.racine.position):0.0} mm"; });
        AjouterInterrupteur("Météo", () => Meteo.Actif, v => Meteo.Actif = v);
        AjouterInterrupteur("Gouttes et grains", () => Precipitations.Actif, v => Precipitations.Actif = v);
        AjouterInterrupteur("Sol mouillé", () => SolAffiche.Actif, v => SolAffiche.Actif = v);
        AjouterInterrupteur("Sons", () => SonMeteo.Actif, v => SonMeteo.Actif = v);
        foreach (Ciel c in System.Enum.GetValues(typeof(Ciel))) { var k = c; AjouterBouton(FicheMeteo.De(k).nom, () => Meteo.VerrouillerMeteo(k, "panneau F9")); }
        AjouterBouton("Rendre au calendrier", Meteo.LibererMeteo);
        AjouterBouton("Un jour plus tard", () => HeureJeu.Avancer(24d));
        AjouterBouton("Une heure plus tard", () => HeureJeu.Avancer(1d));
        AjouterBouton("Remplir les flaques", () => { SolMouille.D.plein = Mathf.Min(60f, SolMouille.D.plein + 8f); SolMouille.D.evapore = 0f; SolMouille.D.humidite = 1f; });
        AjouterBouton("Tout sécher", SolMouille.Secher);
        AjouterBouton("Arc-en-ciel", () => { if (CielMeteo.Instance != null) CielMeteo.Instance.MontrerLArc(); });
        Route(); Orage(); Eau(); LeVent(); Corps(); LeParapluie(); LesSuites(); Neige();
    }

    partial void Route();
    partial void Orage();
    partial void Eau();
    partial void LeVent();
    partial void Corps();
    partial void LeParapluie();
    partial void LesSuites();
    partial void Neige();
}
