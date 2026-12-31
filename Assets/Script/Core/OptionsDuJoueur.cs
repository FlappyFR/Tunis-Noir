using System;

/// <summary>Les choix de confort du joueur en voiture : ce que certaines personnes ne supportent pas doit pouvoir se couper.</summary>
[Serializable]
public class OptionsDuJoueur
{
    /// <summary>Flou de vitesse, de 0 (coupé, gratuit) à 100 %.</summary>
    public int flou = 70;
    /// <summary>Garder un peu de flou quand la caméra tourne vite.</summary>
    public bool flouEnTournant;
    /// <summary>Mouvements de la caméra en voiture, de 0 à 100 %.</summary>
    public int mouvements = 100;
    /// <summary>Vibration de la caméra et de la manette, de 0 à 100 %.</summary>
    public int vibration = 100;
    /// <summary>Traînées des lumières, la nuit.</summary>
    public bool trainees = true;
    /// <summary>De 0 à 10.</summary>
    public int moteur = 10, pneus = 10;
    public bool eblouissementReduit;
    public bool airChaud = true;
    /// <summary>Une lueur douce à la place des éclairs.</summary>
    public bool eclairsReduits;
    /// <summary>Gouttes et sable montrés, de 30 à 100 %. L'image seulement.</summary>
    public int densiteMeteo = 100;
    /// <summary>De 0 à 10.</summary>
    public int volumeMeteo = 10;
    /// <summary>Luminosité de l'image, de -10 à 10.</summary>
    public int luminosite;
    /// <summary>Néons, lampes fatiguées et gyrophares ne clignotent plus.</summary>
    public bool lumieresFixes;
    /// <summary>Qualité de la lumière : 0 automatique, 1 basse, 2 moyenne, 3 haute.</summary>
    public int qualiteLumiere;
    /// <summary>Qualité du ciel : 0 comme la lumière, 1 basse, 2 moyenne, 3 haute.</summary>
    public int qualiteCiel;
    /// <summary>Ce que l'automatique a trouvé la première fois, de 1 à 3. 0 : pas encore mesuré.</summary>
    public int qualiteMesuree;
    /// <summary>Taille calculée avant reconstruction : 0 automatique, 100 coupée, sinon le pourcentage.</summary>
    public int tailleDeLImage;
    /// <summary>Le reflet qui suit la voiture.</summary>
    public bool reflets = true;

    private const string Cle = "conduite";
    public static OptionsDuJoueur Actuelles { get; private set; } = new OptionsDuJoueur();

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, Actuelles);
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() => Actuelles = EtatTelephone.Actuel.Lire<OptionsDuJoueur>(Cle);
}
