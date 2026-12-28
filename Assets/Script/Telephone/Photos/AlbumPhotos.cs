using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Ce que la photo sait : où, quand, qui, quoi. Servira de preuve plus tard, sans rien recoder.</summary>
[Serializable]
public class PhotoPrise
{
    public string nom = "";
    public double quand;
    public string quartier = "";
    public Vector3 place;
    /// <summary>Direction de l'appareil : gauche-droite, puis haut-bas, en degrés.</summary>
    public Vector2 direction;
    public float zoom = 1f;
    public bool selfie;
    /// <summary>Clé du contact s'il est dans le répertoire, sinon nom de la personne dans la scène.</summary>
    public List<string> personnes = new List<string>();
    public List<string> vehicules = new List<string>();
    /// <summary>L'acte en cours, ou Aucun.</summary>
    public Acte acte;
    /// <summary>Une ancienne photo du même endroit, pour comparer. Vide = aucune.</summary>
    public string avant = "";
}

/// <summary>Les photos du joueur : images dans le dossier de sauvegarde (telephone/photos), informations dans la sauvegarde du téléphone.</summary>
public static class AlbumPhotos
{
    [Serializable] private class Donnees { public List<PhotoPrise> photos = new List<PhotoPrise>(); public int numeros; }
    private const string Cle = "photos";
    public const int Maximum = 200;

    private static Donnees donnees = new Donnees();
    private static readonly Dictionary<string, Texture2D> petites = new Dictionary<string, Texture2D>();
    private static readonly List<(string nom, Texture2D image)> grandes = new List<(string, Texture2D)>();
    public static event Action Change;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Demarrer()
    {
        Change = null;
        petites.Clear(); grandes.Clear();
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, donnees);
        EtatTelephone.Charge += Relire;
        Relire();
    }

    private static void Relire()
    {
        foreach (var t in petites.Values) UnityEngine.Object.Destroy(t);
        foreach (var (_, t) in grandes) UnityEngine.Object.Destroy(t);
        petites.Clear(); grandes.Clear();
        donnees = EtatTelephone.Actuel.Lire<Donnees>(Cle);
        Change?.Invoke();
    }

    /// <summary>De la plus ancienne à la plus récente.</summary>
    public static IReadOnlyList<PhotoPrise> Toutes => donnees.photos;
    public static bool Pleine => donnees.photos.Count >= Maximum;
    public static PhotoPrise Trouver(string nom) => donnees.photos.Find(p => p.nom == nom);
    private static string Chemin(string nom, bool petite) => Path.Combine(EtatTelephone.Dossier, "photos", nom + (petite ? "_petite.jpg" : ".jpg"));
    internal static string NouveauNom() => $"photo_{++donnees.numeros:0000}";

    internal static void Ajouter(PhotoPrise p, byte[] image, byte[] petite)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(EtatTelephone.Dossier, "photos"));
            File.WriteAllBytes(Chemin(p.nom, false), image);
            File.WriteAllBytes(Chemin(p.nom, true), petite);
        }
        catch (Exception e) { Debug.LogWarning("Photo impossible à enregistrer. " + e.Message); return; }
        donnees.photos.Add(p);
        Change?.Invoke();
    }

    /// <summary>Garde une copie de cette photo sous un autre nom : elle survit même si le joueur l'efface de son album.</summary>
    public static bool Encadrer(string nom, string cle)
    {
        try { if (!File.Exists(Chemin(nom, false))) return false; File.Copy(Chemin(nom, false), Chemin(cle, false), true); return true; }
        catch (IOException e) { Debug.LogWarning("Cadre : " + e.Message); return false; }
    }
    /// <summary>L'image encadrée, ou null. À détruire par celui qui la demande.</summary>
    public static Texture2D Encadree(string cle)
    {
        if (!File.Exists(Chemin(cle, false))) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = cle, wrapMode = TextureWrapMode.Clamp };
        if (t.LoadImage(File.ReadAllBytes(Chemin(cle, false)), true)) return t;
        UnityEngine.Object.Destroy(t); return null;
    }

    public static void Supprimer(string nom)
    {
        if (donnees.photos.RemoveAll(p => p.nom == nom) == 0) return;
        foreach (var p in donnees.photos) if (p.avant == nom) p.avant = "";
        if (petites.Remove(nom, out var t)) UnityEngine.Object.Destroy(t);
        for (int i = grandes.Count - 1; i >= 0; i--) if (grandes[i].nom == nom) { UnityEngine.Object.Destroy(grandes[i].image); grandes.RemoveAt(i); }
        foreach (bool petite in new[] { false, true }) try { File.Delete(Chemin(nom, petite)); } catch (IOException e) { Debug.LogWarning("Photo : " + e.Message); }
        Change?.Invoke();
    }

    /// <summary>L'image, ou null si elle n'existe plus. petite : pour la galerie. Les trois dernières grandes restent en mémoire.</summary>
    public static Texture2D Image(string nom, bool petite = false)
    {
        if (string.IsNullOrEmpty(nom) || Trouver(nom) == null) return null;
        if (petite && petites.TryGetValue(nom, out var deja)) return deja;
        int i = petite ? -1 : grandes.FindIndex(g => g.nom == nom);
        if (i >= 0) { var g = grandes[i]; grandes.RemoveAt(i); grandes.Add(g); return g.image; }
        if (!File.Exists(Chemin(nom, petite))) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGB24, !petite) { name = nom, wrapMode = TextureWrapMode.Clamp };
        if (!t.LoadImage(File.ReadAllBytes(Chemin(nom, petite)), true)) { UnityEngine.Object.Destroy(t); return null; }
        if (petite) petites[nom] = t;
        else
        {
            grandes.Add((nom, t));
            // Les fonds d'écran ne sont jamais jetés : ils sont affichés
            var r = EtatTelephone.Actuel.reglages;
            for (int k = 0; grandes.Count > 4 && k < grandes.Count - 1; k++)
                if (r.fondAccueil != "photo:" + grandes[k].nom && r.fondVerrou != "photo:" + grandes[k].nom) { UnityEngine.Object.Destroy(grandes[k].image); grandes.RemoveAt(k); break; }
        }
        return t;
    }

    /// <summary>La plus vieille photo prise à moins de 5 m, dans la même direction à 20° près, au moins 6 h de jeu plus tôt.</summary>
    internal static PhotoPrise MemeEndroit(PhotoPrise p)
    {
        if (p.selfie) return null;
        foreach (var a in donnees.photos)
            if (!a.selfie && p.quand - a.quand >= 6d && (a.place - p.place).sqrMagnitude < 25f && Mathf.Abs(Mathf.DeltaAngle(a.direction.x, p.direction.x)) < 20f && Mathf.Abs(a.direction.y - p.direction.y) < 20f) return a;
        return null;
    }
}
