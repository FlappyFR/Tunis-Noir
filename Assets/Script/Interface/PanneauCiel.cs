using System.Collections;
using UnityEngine;

/// <summary>Panneau de test du ciel (touche F6) : heure, saison, temps, âge de la lune, lueur de la ville, chaque couche avec et sans, et deux séries de photos (docs/CIEL.md).</summary>
[AddComponentMenu("")] // créé tout seul
public class PanneauCiel : PanneauBase
{
    protected override string Touche => "f6";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Panneau du ciel").AddComponent<PanneauCiel>().gameObject);
    private bool enPhoto;

    protected override void Awake()
    {
        base.Awake();
        Ajouter("Soleil et lune", () => { var j = JourEtNuit.DeLaScene; return j == null ? "aucun soleil" : $"{HeureJeu.Texte}, soleil {j.Hauteur:0.0}°, lune {j.HauteurLune:0.0}° ({Lune.PartEclairee * 100f:0} %, {Lune.Age:0.0} j)"; });
        Ajouter("Étoiles", () => $"{Etoiles.Visibles:0} visibles, Voie lactée {Etoiles.VoieLactee:0.00}, lueur {LueurVille.Force:0.000}, ville allumée {LueurVille.Reste:0.00}");
        Ajouter("Nuages", () => { var c = CielMeteo.Instance; return c == null || c.Nuages == null ? "–" : $"{Meteo.Etat.de} → {Meteo.Etat.vers} ({CarteNuages.Arrivee * 100f:0} %), image {c.Nuages.Taille}, {c.Nuages.Carreaux} carreaux, soleil sur le joueur {CarteNuages.Passe:0.00}"; });
        Ajouter("Air", () => $"poussière {Etoiles.FicheAerosols:0.0}, voile de brume jusqu'à {HorizonCiel.HauteurDuVoile(Meteo.Etat.visibilite):0.0}°, qualité {QualiteCiel.Actuelle.niveau}");
        Ajouter("Signes", () => { var p = CielMeteo.Presages; return p == null ? "–" : $"pluie {p.Pluie:0.00} ({p.AvantLaPluie:0.0} h), orage {p.Orage:0.00}, enclume {p.Enclume.w:0.00}, soir rouge {p.SoirRouge:0.00}, vent demain {p.VentDemain:0}"; });
        AjouterInterrupteur("Nuages", () => CouchesCiel.Nuages, v => CouchesCiel.Nuages = v);
        AjouterInterrupteur("Ombre des nuages", () => CouchesCiel.Ombre, v => CouchesCiel.Ombre = v);
        AjouterInterrupteur("Voile haut", () => CouchesCiel.VoileHaut, v => CouchesCiel.VoileHaut = v);
        AjouterInterrupteur("Disque du soleil", () => CouchesCiel.Soleil, v => CouchesCiel.Soleil = v);
        AjouterInterrupteur("Lune", () => CouchesCiel.Lune, v => CouchesCiel.Lune = v);
        AjouterInterrupteur("Étoiles et Voie lactée", () => CouchesCiel.Etoiles, v => CouchesCiel.Etoiles = v);
        AjouterInterrupteur("Lueur de la ville", () => CouchesCiel.Lueur, v => CouchesCiel.Lueur = v);
        AjouterInterrupteur("Brume d'horizon", () => CouchesCiel.Brume, v => CouchesCiel.Brume = v);
        AjouterInterrupteur("Signes avant le temps", () => CouchesCiel.Signes, v => CouchesCiel.Signes = v);
        AjouterInterrupteur("Avions et étoiles filantes", () => CouchesCiel.Details, v => CouchesCiel.Details = v);
        AjouterInterrupteur("Le quartier n'a plus de courant (ciel seulement)", () => Etoiles.Panne, v => Etoiles.Panne = v);
        AjouterBouton("Une demi-heure plus tard", () => HeureJeu.Avancer(0.5d));
        AjouterBouton("Une demi-heure plus tôt", () => HeureJeu.Regler(HeureJeu.Jour, Mathf.Repeat(HeureJeu.Heure - 0.5f, 24f)));
        AjouterBouton("Saison suivante", () => { var d = Climat.Calendrier.D; d.saison = d.depart = (Saison)(((int)d.saison + 1) % 4); d.passages.Clear(); Climat.Recaler(); });
        AjouterBouton("Temps suivant", () => Installer((Ciel)(((int)Meteo.Etat.vers + 1) % 12), HeureJeu.Heure));
        AjouterBouton("Rendre le temps au calendrier", () => Meteo.LibererMeteo());
        AjouterBouton("Lune : trois jours de plus", () => Lune.Imposer((Lune.Age + 3d) % Astres.Lunaison));
        AjouterBouton("Lune : la vraie", () => Lune.Imposer(null));
        AjouterBouton("Lueur × 2, puis × 0, puis normale", () => LueurVille.Reglage = LueurVille.Reglage == 1f ? 2f : LueurVille.Reglage > 1f ? 0f : 1f);
        AjouterBouton("Un avion", () => CielMeteo.Instance?.Details?.FairePasserUnAvion());
        AjouterBouton("Une étoile filante", () => CielMeteo.Instance?.Details?.EtoileFilante());
        AjouterBouton("Qualité du ciel suivante (0 : comme la lumière)", () => OptionsDuJoueur.Actuelles.qualiteCiel = (OptionsDuJoueur.Actuelles.qualiteCiel + 1) % 4);
        AjouterBouton("12 photos : une par temps", () => { if (!enPhoto) StartCoroutine(Photos(true)); });
        AjouterBouton("8 photos : toutes les 3 h", () => { if (!enPhoto) StartCoroutine(Photos(false)); });
    }

    private static void Installer(Ciel c, float heure) { HeureJeu.Regler(HeureJeu.Jour, heure); Meteo.VerrouillerMeteo(c, "panneau du ciel"); HeureJeu.Regler(HeureJeu.Jour, heure + 1f); HeureJeu.Regler(HeureJeu.Jour, Mathf.Min(23.99f, heure + 1f)); }

    private IEnumerator Photos(bool temps)
    {
        enPhoto = true; int jour = HeureJeu.Jour; float heure = HeureJeu.Heure; bool ouvert = Meteo.Verrouillee; System.IO.Directory.CreateDirectory("Logs/Photos/Ciel");
        for (int i = 0; i < (temps ? 12 : 8); i++)
        {
            string nom; if (temps) { var c = (Ciel)i; Installer(c, c == Ciel.Neige ? 22f : 16f); nom = c.ToString(); } else { HeureJeu.Regler(jour, i * 3f); nom = $"{i * 3:00}h"; }
            yield return new WaitForSecondsRealtime(3f); ScreenCapture.CaptureScreenshot($"Logs/Photos/Ciel/{(temps ? "temps" : "heure")}_{nom}.png"); yield return null; yield return null;
        }
        if (temps && !ouvert) Meteo.LibererMeteo(); HeureJeu.Regler(jour, heure); enPhoto = false;
    }
}
