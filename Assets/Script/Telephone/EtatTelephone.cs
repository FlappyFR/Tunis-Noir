using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Les réglages du téléphone choisis par le joueur.</summary>
[Serializable]
public class ReglagesDuJoueur
{
    /// <summary>Numéro d'un fond fourni, ou « photo:nom » pour une photo du joueur.</summary>
    public string fondAccueil = "0", fondVerrou = "1";
    /// <summary>0 = claire, 1 = sombre, 2 = selon l'heure.</summary>
    public int apparence = 1;
    public int accent, coque, sonnerie, tailleDuTexte;
    /// <summary>0 = sonnerie, 1 = vibreur, 2 = silence.</summary>
    public int mode = 1;
    public int volume = 7;
    /// <summary>Hauteur de l'écran agrandi, en pourcentage de l'écran du joueur.</summary>
    public int taille = 62;
}

/// <summary>
/// Tout ce que le téléphone garde d'une partie à l'autre : réglages, heure du jeu, et un tiroir par application.
/// Fichier : dossier de sauvegarde du jeu / telephone / telephone.json. Les photos sont à côté. Jamais dans Assets.
/// </summary>
[Serializable]
public class EtatTelephone
{
    [Serializable] private class Tiroir { public string cle, json; }

    public int version = 1;
    /// <summary>Tirée une fois par partie : voir Hasard.</summary>
    public int graine;
    /// <summary>Heure du jeu (HeureJeu.Total). 0 = jamais enregistrée.</summary>
    public double heure;
    public double dernierUsage = -1000d;
    public ReglagesDuJoueur reglages = new ReglagesDuJoueur();
    [SerializeField] private List<Tiroir> tiroirs = new List<Tiroir>();

    public static EtatTelephone Actuel { get; private set; } = new EtatTelephone();
    private static string dossier;
    /// <summary>Les essais en choisissent un autre, pour ne jamais toucher à la partie du joueur.</summary>
    public static string Dossier { get => dossier ??= Path.Combine(Application.persistentDataPath, "telephone"); set => dossier = value; }
    public static string Fichier => Path.Combine(Dossier, "telephone.json");

    /// <summary>Chaque application y range ses données.</summary>
    public static event Action AvantDEnregistrer;
    /// <summary>Une sauvegarde vient d'être chargée : relire ses données.</summary>
    public static event Action Charge;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { (Actuel, dossier, AvantDEnregistrer, Charge) = (new EtatTelephone(), null, null, null); Charger(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ReglerLHeure() { if (Actuel.heure > 0d) HeureJeu.Regler((int)Math.Floor(Actuel.heure / 24d), (float)(Actuel.heure % 24d)); }

    public T Lire<T>(string cle) where T : new()
    {
        var t = tiroirs.Find(x => x.cle == cle);
        if (t == null || string.IsNullOrEmpty(t.json)) return new T();
        try { return JsonUtility.FromJson<T>(t.json) ?? new T(); }
        catch (Exception e) { Debug.LogWarning($"Téléphone : données « {cle} » illisibles, on repart à neuf. {e.Message}"); return new T(); }
    }

    public void Ecrire(string cle, object donnees)
    {
        var t = tiroirs.Find(x => x.cle == cle);
        if (t == null) tiroirs.Add(t = new Tiroir { cle = cle });
        t.json = JsonUtility.ToJson(donnees);
    }

    /// <summary>Relit la partie depuis le disque. Sans fichier : un téléphone neuf.</summary>
    public static void Charger()
    {
        Actuel = new EtatTelephone();
        try { if (File.Exists(Fichier)) Actuel = JsonUtility.FromJson<EtatTelephone>(File.ReadAllText(Fichier)) ?? new EtatTelephone(); }
        catch (Exception e) { Debug.LogWarning("Téléphone : sauvegarde illisible, on repart à neuf. " + e.Message); }
        Actuel.reglages ??= new ReglagesDuJoueur();
        if (Actuel.graine == 0) Actuel.graine = UnityEngine.Random.Range(1, int.MaxValue);
        Charge?.Invoke();
    }

    /// <summary>Écrit d'abord à côté, puis remplace : une coupure ne perd jamais l'ancienne sauvegarde.</summary>
    public static void Enregistrer()
    {
        try
        {
            AvantDEnregistrer?.Invoke();
            Actuel.heure = HeureJeu.Total;
            Directory.CreateDirectory(Dossier);
            string provisoire = Fichier + ".tmp";
            File.WriteAllText(provisoire, JsonUtility.ToJson(Actuel, true));
            if (File.Exists(Fichier)) File.Replace(provisoire, Fichier, null); else File.Move(provisoire, Fichier);
        }
        catch (Exception e) { Debug.LogWarning("Téléphone : sauvegarde impossible. " + e.Message); }
    }
}
