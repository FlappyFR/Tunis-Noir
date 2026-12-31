using UnityEngine;

/// <summary>Panneau de test de la lumière (touche F10) : heure, soleil, lampes par niveau, éclairement, coût, et chaque effet avec et sans (docs/LUMIERE.md).</summary>
[AddComponentMenu("")] // créé tout seul
public class PanneauLumiere : PanneauBase
{
    protected override string Touche => "f10";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Panneau de la lumière").AddComponent<PanneauLumiere>().gameObject);

    protected override void Awake()
    {
        base.Awake();
        Ajouter("Heure", () => { var j = JourEtNuit.DeLaScene; var (s, m) = LampeVille.Bornes(); return $"{HeureJeu.Texte}, soleil à {(j != null ? j.Hauteur : 0f):0.0}°, lampes de {HeureJeu.Ecrire(s)} à {HeureJeu.Ecrire(m)}"; });
        Ajouter("Lampes", () => $"{GestionnaireLampes.Reelles} vraies + {GestionnaireLampes.Prioritaires} prioritaires ({GestionnaireLampes.AvecOmbres} ombres), {GestionnaireLampes.Simulees} simulées, {GestionnaireLampes.Lointaines} lointaines");
        Ajouter("Joueur", () => $"éclairement {Eclairement.Valeur:0.00} (soleil {Eclairement.PartSoleil:0.00}), reconnu à × {Eclairement.Facteur:0.00}, ombre {(OmbrePortee.Existe ? OmbrePortee.Longueur.ToString("0.0") + " m" : "trop courte ou absente")}");
        Ajouter("Exposition", () => $"{ExpositionJeu.Total:+0.00;-0.00;0} = heure {ExpositionJeu.Base:0.00} + lieu {ExpositionJeu.Lieu:0.00} + yeux {ExpositionJeu.Yeux:0.00}");
        Ajouter("Image", () => $"{LumiereDuJeu.Niveau}, calculée à {TailleImage.Taille * 100f:0} %, carte {TailleImage.Carte:0.0} ms, processeur {TailleImage.Processeur:0.0} ms, budget {LumiereDuJeu.Qualite.Budget:0.0} ms");
        Ajouter("Air", () => $"{ConesDeLumiere.Nombre} cônes, {RefletsDObjectif.Allumes} reflets d'objectif, sonde de voiture {(SondesDeReflet.SondeVoitureActive ? "oui" : "non")}");
        Ajouter("Unity", () => CapacitesRendu.Resume);
        AjouterInterrupteur("Exposition et couleurs", () => ExpositionJeu.Actif, v => ExpositionJeu.Actif = v);
        AjouterInterrupteur("Vraies lampes et taches", () => GestionnaireLampes.Actif, v => GestionnaireLampes.Actif = v);
        AjouterInterrupteur("Taches au sol", () => GestionnaireLampes.Taches, v => GestionnaireLampes.Taches = v);
        AjouterInterrupteur("Sonde de la voiture", () => SondesDeReflet.Voiture, v => SondesDeReflet.Voiture = v);
        AjouterInterrupteur("Cônes", () => ConesDeLumiere.Actif, v => ConesDeLumiere.Actif = v);
        AjouterInterrupteur("Reflets d'objectif", () => RefletsDObjectif.Actif, v => RefletsDObjectif.Actif = v);
        AjouterInterrupteur("Image réduite puis reconstruite", () => TailleImage.Actif, v => TailleImage.Actif = v);
        AjouterInterrupteur("Éclairement du joueur", () => Eclairement.Actif, v => Eclairement.Actif = v);
        AjouterInterrupteur("Ombre des trottoirs", () => OmbreTrottoir.Actif, v => OmbreTrottoir.Actif = v);
        AjouterInterrupteur("Lumières fixes", () => OptionsDuJoueur.Actuelles.lumieresFixes, v => OptionsDuJoueur.Actuelles.lumieresFixes = v);
        AjouterInterrupteur("Soir de match", () => NuitDeVille.Match, v => NuitDeVille.Match = v);
        AjouterBouton("Une demi-heure plus tard", () => HeureJeu.Avancer(0.5d));
        AjouterBouton("Une demi-heure plus tôt", () => HeureJeu.Regler(HeureJeu.Jour, Mathf.Repeat(HeureJeu.Heure - 0.5f, 24f)));
        AjouterBouton("Qualité automatique", () => (OptionsDuJoueur.Actuelles.qualiteLumiere, OptionsDuJoueur.Actuelles.qualiteMesuree) = (0, 0));
        foreach (NiveauLumiere n in System.Enum.GetValues(typeof(NiveauLumiere))) { var k = n; AjouterBouton("Qualité " + k, () => { OptionsDuJoueur.Actuelles.qualiteLumiere = 1 + (int)k; LumiereDuJeu.Choisir(k); }); }
        AjouterBouton("Plus lumineux", () => OptionsDuJoueur.Actuelles.luminosite = Mathf.Min(10, OptionsDuJoueur.Actuelles.luminosite + 1));
        AjouterBouton("Moins lumineux", () => OptionsDuJoueur.Actuelles.luminosite = Mathf.Max(-10, OptionsDuJoueur.Actuelles.luminosite - 1));
    }
}
