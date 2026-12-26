using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// L'heure de la radio et le programme de chaque station. Aucune station ne joue en silence : on calcule seulement où elle en est.
///     position = (heure + décalage de la station) modulo durée du programme
/// À la fin d'un programme, un autre commence, dans un ordre différent. L'heure s'arrête en pause et elle est sauvegardée.
/// </summary>
[AddComponentMenu("")] // créée toute seule
[DefaultExecutionOrder(-500)]
public class HorlogeRadio : MonoBehaviour
{
    /// <summary>Deux morceaux se croisent pendant ce temps, en secondes.</summary>
    public const float Fondu = 1.5f;
    /// <summary>La musique baisse quand l'animateur parle dessus : 8 dB.</summary>
    public static readonly float SousLaVoix = Mathf.Pow(10f, -8f / 20f);
    private const float VoixApres = 0.8f, VoixSurMusiqueMaximum = 25f;

    /// <summary>Un morceau à sa place dans le programme.</summary>
    public class Passage
    {
        public MorceauRadio morceau;
        /// <summary>L'animateur parle sur le début de ce morceau.</summary>
        public MorceauRadio voix;
        public double debut;
        /// <summary>Jusqu'au début du suivant, fondu déduit.</summary>
        public double utile;
        /// <summary>Croisement avec le morceau suivant.</summary>
        public float fondu;
    }

    /// <summary>Ce qu'une station diffuse à cet instant.</summary>
    public struct Lecture
    {
        public MorceauRadio morceau, avant, voix;
        public double temps, tempsAvant, tempsVoix;
        /// <summary>Volume de chacun, fondu et voix compris, sans la correction du volume mesuré.</summary>
        public float volume, volumeAvant;
        public int numero, rang;
        public double position, duree;
    }

    private class Programme
    {
        public int numero;
        public double debut, duree;
        public List<Passage> passages;
        public Passage dernierDAvant;
    }

    [Serializable] private class EtatStation { public string station; public int numero; public double debut; }
    [Serializable] public class Reglage { public string objet, station; public int cran; public bool allumee; }
    [Serializable]
    private class Sauvegarde
    {
        public int graine;
        public double heure;
        public List<EtatStation> stations = new List<EtatStation>();
        public List<Reglage> reglages = new List<Reglage>();
    }

    private static HorlogeRadio instance;
    private static readonly Dictionary<StationRadio, Programme> programmes = new Dictionary<StationRadio, Programme>();
    private static readonly Dictionary<string, EtatStation> attendus = new Dictionary<string, EtatStation>();
    private static readonly Dictionary<string, Reglage> reglages = new Dictionary<string, Reglage>();

    /// <summary>Heure de la radio, en secondes.</summary>
    public static double Heure { get; private set; }
    /// <summary>Nombre de départ des mélanges. Une partie garde toujours le même.</summary>
    public static int Graine { get; private set; }
    /// <summary>Faux : rien n'est lu ni écrit sur le disque (tests).</summary>
    public static bool SurLeDisque { get; set; } = true;
    public static string Fichier => Path.Combine(Application.persistentDataPath, "radio.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        SurLeDisque = true;
        Remettre(Environment.TickCount & 0x7fffffff, 0);
        // On tombe toujours en cours de route, même la toute première fois
        Heure = new System.Random(Graine).NextDouble() * 20000.0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Creer()
    {
        if (instance != null) return;
        instance = new GameObject("Horloge de la radio").AddComponent<HorlogeRadio>();
        DontDestroyOnLoad(instance.gameObject);
        if (!File.Exists(Fichier)) return;
        try { Importer(File.ReadAllText(Fichier)); } catch (Exception e) { Debug.LogWarning("Radio : sauvegarde illisible, on repart de zéro. " + e.Message); }
    }

    // Le ralenti (roue des armes) ne ralentit pas la musique, donc pas l'heure non plus ; la pause l'arrête
    private void Update() { if (Time.timeScale > 0f) Heure += Time.deltaTime / Time.timeScale; }

    private void OnApplicationQuit() => Enregistrer();
    private void OnApplicationPause(bool pause) { if (pause) Enregistrer(); }
    private static void Enregistrer()
    {
        if (!SurLeDisque) return;
        try { File.WriteAllText(Fichier, Exporter()); } catch (Exception e) { Debug.LogWarning("Radio : sauvegarde impossible. " + e.Message); }
    }

    /// <summary>Repart de cette graine et de cette heure, programmes oubliés.</summary>
    public static void Remettre(int graine, double heure)
    {
        Graine = graine;
        Heure = heure;
        programmes.Clear();
        attendus.Clear();
        reglages.Clear();
    }

    public static void Avancer(double secondes) => Heure += secondes;

    // ------------------------------------------------------------------
    // Sauvegarde
    // ------------------------------------------------------------------

    public static string Exporter()
    {
        var s = new Sauvegarde { graine = Graine, heure = Heure };
        foreach (var (station, p) in programmes) if (station != null) s.stations.Add(new EtatStation { station = station.name, numero = p.numero, debut = p.debut });
        foreach (var (nom, e) in attendus) if (!s.stations.Exists(x => x.station == nom)) s.stations.Add(e);
        s.reglages.AddRange(reglages.Values);
        return JsonUtility.ToJson(s, true);
    }

    public static void Importer(string texte)
    {
        var s = JsonUtility.FromJson<Sauvegarde>(texte);
        if (s == null || double.IsNaN(s.heure) || s.heure < 0) return;
        Remettre(s.graine, s.heure);
        foreach (var e in s.stations) attendus[e.station] = e;
        foreach (var r in s.reglages) reglages[r.objet] = r;
    }

    /// <summary>Le dernier réglage d'une radio (voiture du joueur), ou null.</summary>
    public static Reglage Dernier(string objet) => reglages.TryGetValue(objet, out var r) ? r : null;
    public static void Retenir(string objet, StationRadio station, int cran, bool allumee) =>
        reglages[objet] = new Reglage { objet = objet, station = station != null ? station.name : "", cran = cran, allumee = allumee };

    // ------------------------------------------------------------------
    // Où en est une station
    // ------------------------------------------------------------------

    /// <summary>Position dans le programme en cours, en secondes.</summary>
    public static double Position(double heure, double decalage, double duree)
    {
        if (duree <= 0) return 0;
        double p = (heure + decalage) % duree;
        return p < 0 ? p + duree : p;
    }

    public static Lecture Lire(StationRadio station)
    {
        if (station == null) return default;
        var p = EnCours(station);
        double position = Heure + station.decalage - p.debut;
        int i = p.passages.Count - 1;
        while (i > 0 && p.passages[i].debut > position) i--;
        var x = p.passages[i];
        var l = new Lecture { morceau = x.morceau, temps = position - x.debut, volume = 1f, numero = p.numero, rang = i, position = position, duree = p.duree };
        // Le précédent finit encore. Les deux se croisent sans creux ni bosse : la somme des puissances reste égale
        var avant = i > 0 ? p.passages[i - 1] : p.dernierDAvant;
        if (avant != null && avant.morceau != null && l.temps < avant.fondu)
        {
            float u = Mathf.Clamp01((float)(l.temps / avant.fondu)) * Mathf.PI * 0.5f;
            (l.avant, l.tempsAvant) = (avant.morceau, avant.utile + l.temps);
            (l.volume, l.volumeAvant) = (Mathf.Sin(u), Mathf.Cos(u));
        }
        if (x.voix != null && x.voix.Jouable)
        {
            double t = l.temps - VoixApres;
            float d = x.voix.Duree;
            // La musique baisse juste avant qu'il parle et remonte après
            float baisse = Mathf.Clamp01(Mathf.Min((float)(t + 0.4) / 0.4f, (float)(d + 0.8 - t) / 0.8f));
            l.volume *= Mathf.Lerp(1f, SousLaVoix, baisse);
            if (t >= 0 && t < d) (l.voix, l.tempsVoix) = (x.voix, t);
        }
        return l;
    }

    /// <summary>Le programme en cours, dans l'ordre.</summary>
    public static IReadOnlyList<Passage> Passages(StationRadio station) => EnCours(station).passages;

    private static Programme EnCours(StationRadio station)
    {
        double maintenant = Heure + station.decalage;
        if (!programmes.TryGetValue(station, out var p))
        {
            attendus.TryGetValue(station.name, out var e);
            programmes[station] = p = Composer(station, e != null ? e.numero : 0, e != null && e.debut <= maintenant ? e.debut : 0);
        }
        if (maintenant < p.debut) programmes[station] = p = Composer(station, 0, 0);
        // Tous les programmes d'une station ont presque la même durée : après une très longue absence, on saute d'un coup
        double retard = (maintenant - p.debut) / p.duree;
        if (retard > 50) programmes[station] = p = Composer(station, p.numero + (int)Math.Min(retard, 1e8) - 1, p.debut + Math.Floor(retard - 1) * p.duree);
        while (maintenant - p.debut >= p.duree) programmes[station] = p = Composer(station, p.numero + 1, p.debut + p.duree);
        return p;
    }

    // ------------------------------------------------------------------
    // Composer un programme
    // ------------------------------------------------------------------

    private static Programme Composer(StationRadio station, int numero, double debut)
    {
        var p = new Programme { numero = numero, debut = debut, passages = new List<Passage>() };
        var hasard = new System.Random(Melanger(Graine, station.name, numero));
        var ordre = Ordre(station, numero);
        // Pas deux fois le même morceau de suite, d'un programme au suivant
        if (numero > 0 && ordre.Count > 2)
        {
            var hier = Ordre(station, numero - 1);
            if (hier[^1] == ordre[0]) (ordre[0], ordre[ordre.Count / 2]) = (ordre[ordre.Count / 2], ordre[0]);
        }
        var jingles = Tirage(station.Jouables(station.jingles), hasard);
        var voix = Tirage(station.Jouables(station.voix), hasard);
        var pubs = Tirage(station.Jouables(station.publicites), hasard);
        int j = 0, v = 0, a = 0;
        MorceauRadio parle = null;
        for (int i = 0; i < ordre.Count; i++)
        {
            p.passages.Add(new Passage { morceau = ordre[i], voix = parle });
            parle = null;
            if ((i + 1) % Mathf.Max(1, station.pauseTousLes) != 0 || i + 1 == ordre.Count) continue; // un programme finit toujours par une musique
            if (jingles.Count > 0) p.passages.Add(new Passage { morceau = jingles[j++ % jingles.Count] });
            bool pub = pubs.Count > 0 && (voix.Count == 0 || hasard.Next(2) == 0);
            if (pub) p.passages.Add(new Passage { morceau = pubs[a++ % pubs.Count] });
            else if (voix.Count > 0)
            {
                var x = voix[v++ % voix.Count];
                // Une phrase courte se dit sur les premières secondes de la musique suivante
                if (x.Duree < VoixSurMusiqueMaximum && i + 1 < ordre.Count && ordre[i + 1].Duree > x.Duree * 2f) parle = x;
                else p.passages.Add(new Passage { morceau = x });
            }
        }
        double t = 0;
        for (int i = 0; i < p.passages.Count; i++)
        {
            var x = p.passages[i];
            float d = x.morceau.Duree, suite = i + 1 < p.passages.Count ? p.passages[i + 1].morceau.Duree : d;
            x.debut = t;
            x.fondu = Mathf.Min(Fondu, Mathf.Min(d, suite) * 0.25f);
            x.utile = Math.Max(0.1, d - x.fondu);
            t += x.utile;
        }
        p.duree = Math.Max(0.1, t);
        // Le premier morceau se croise avec le dernier du programme d'avant
        if (numero > 0)
        {
            var dernier = Ordre(station, numero - 1)[^1];
            float f = Mathf.Min(Fondu, dernier.Duree * 0.25f);
            p.dernierDAvant = new Passage { morceau = dernier, fondu = f, utile = Math.Max(0.1, dernier.Duree - f) };
        }
        return p;
    }

    private static List<MorceauRadio> Tirage(List<MorceauRadio> l, System.Random hasard)
    {
        for (int i = l.Count - 1; i > 0; i--) { int k = hasard.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); }
        return l;
    }

    /// <summary>Toutes les musiques, une fois chacune, sans deux fois de suite le même artiste (ou le même dossier s'il n'y a qu'un artiste).</summary>
    public static List<MorceauRadio> Ordre(StationRadio station, int numero)
    {
        var hasard = new System.Random(Melanger(Graine ^ 0x5bd1e995, station.name, numero));
        var reste = Tirage(station.Jouables(station.musiques), hasard);
        Func<MorceauRadio, string> groupe = m => m.Principal;
        if (Compter(reste, groupe).Count < 2) groupe = m => m.album ?? "";
        var nombre = Compter(reste, groupe);
        if (nombre.Count < 2) return reste;

        var ordre = new List<MorceauRadio>(reste.Count);
        int plus = 0;
        foreach (int n in nombre.Values) plus = Mathf.Max(plus, n);
        if (plus * 2 > reste.Count + 1)
        {
            // Un groupe est trop gros pour alterner toujours : chacun est réparti régulièrement sur tout le programme
            var rang = new Dictionary<string, int>();
            var place = new Dictionary<MorceauRadio, float>();
            foreach (var m in reste)
            {
                string g = groupe(m);
                rang.TryGetValue(g, out int r);
                rang[g] = r + 1;
                place[m] = (r + 0.5f) / nombre[g];
            }
            reste.Sort((a, b) => place[a] != place[b] ? place[a].CompareTo(place[b]) : nombre[groupe(a)].CompareTo(nombre[groupe(b)]));
            return reste;
        }
        string dernier = null;
        while (reste.Count > 0)
        {
            string gros = null;
            foreach (var (g, n) in nombre) if (gros == null || n > nombre[gros]) gros = g;
            // Le groupe le plus nombreux passe maintenant, sinon il finirait par se suivre lui-même
            bool force = nombre[gros] * 2 > reste.Count && gros != dernier;
            int i = reste.FindIndex(m => force ? groupe(m) == gros : groupe(m) != dernier);
            if (i < 0) i = 0;
            dernier = groupe(reste[i]);
            nombre[dernier]--;
            ordre.Add(reste[i]);
            reste.RemoveAt(i);
        }
        return ordre;
    }

    private static Dictionary<string, int> Compter(List<MorceauRadio> l, Func<MorceauRadio, string> groupe)
    {
        var n = new Dictionary<string, int>();
        foreach (var m in l) { string g = groupe(m); n.TryGetValue(g, out int x); n[g] = x + 1; }
        return n;
    }

    // Toujours le même nombre pour la même station et le même programme, sur tous les ordinateurs
    private static int Melanger(int graine, string nom, int numero)
    {
        unchecked
        {
            uint x = 2166136261u ^ (uint)graine;
            foreach (char c in nom) x = (x ^ c) * 16777619u;
            x = (x ^ (uint)numero) * 16777619u;
            x ^= x >> 15; x *= 2246822519u; x ^= x >> 13;
            return (int)(x & 0x7fffffff);
        }
    }
}
