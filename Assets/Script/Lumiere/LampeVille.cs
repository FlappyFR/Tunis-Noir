using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Une lampe de la ville : allumée, éteinte, en panne ou cassée (docs/LUMIERE.md, partie 6). Elle n'a pas de lumière d'Unity à elle : GestionnaireLampes lui en prête une si elle compte assez.
/// Se pose à l'endroit de l'ampoule, qui regarde vers le bas. Un collider dessous, et une balle ou une pierre la casse.
/// </summary>
[DisallowMultipleComponent]
public class LampeVille : MonoBehaviour, IShotReceiver
{
    public const double JoursCassee = 3d;
    public const float SoleilDuSoir = -2f, DecalageMaximum = 6f;
    public FicheLampe fiche;
    [Tooltip("Ce qui brille : ampoule, tube, lettres.")] public Renderer[] brille = new Renderer[0];

    /// <summary>Une lampe vient de casser, ici.</summary>
    public static event Action<LampeVille, Vector3> LampeCassee;
    public static readonly List<LampeVille> Toutes = new List<LampeVille>();
    [Serializable] public class Cassure { public int numero; public double fin, quand; public bool plainte; }
    [Serializable] private class Donnees { public List<Cassure> lampes = new List<Cassure>(); }
    private static Donnees d = new Donnees();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { LampeCassee = null; Toutes.Clear(); d = new Donnees(); jourDuCalcul = int.MinValue; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Ecouter()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("lampes", d);
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>("lampes"); foreach (var l in Toutes) l.Retrouver(); }

    /// <summary>Son nombre à elle, tiré de sa place : le même à chaque partie. On finit par connaître le coin sombre.</summary>
    public int Numero { get; private set; }
    public bool EnPanne => fiche != null && fiche.publique && Numero % 25 == 0;
    public bool Hesite => fiche != null && fiche.publique && Numero % 60 == 7;
    public bool EstCassee => cassure != null && HeureJeu.Total < cassure.fin;
    public Cassure SaCassure => EstCassee ? cassure : null;
    public bool Allumee { get; private set; }
    /// <summary>Le compteur de son immeuble est baissé.</summary>
    public bool SansCourant { get; set; }
    /// <summary>De 0 à 1 : ce qu'elle donne à cette image.</summary>
    public float Niveau { get; private set; }
    public LumiereDeNuit.Lampe Lampe { get; private set; }

    private Cassure cassure;
    private double allumeeA;
    private float prochain, ecrit = -1f;
    private Color montree;
    private string quartier;
    private MaterialPropertyBlock bloc;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    public static int NumeroDe(Vector3 p) { unchecked { uint h = 2166136261; h = (h ^ (uint)Mathf.RoundToInt(p.x * 4f)) * 16777619; h = (h ^ (uint)Mathf.RoundToInt(p.y * 4f)) * 16777619; h = (h ^ (uint)Mathf.RoundToInt(p.z * 4f)) * 16777619; h ^= h >> 16; h *= 0x85ebca6b; h ^= h >> 13; h *= 0xc2b2ae35; h ^= h >> 16; return (int)(h & 0x3fffffff); } }

    private void Awake()
    {
        bloc = new MaterialPropertyBlock();
        Numero = NumeroDe(transform.position);
        Lampe = new LumiereDeNuit.Lampe { ville = this, dehors = true, groupe = GroupesLumiere.Exterieur };
        Retrouver();
        Montrer(0f, Color.black);
    }
    private void Retrouver() => cassure = d.lampes.Find(c => c.numero == Numero);
    private void OnEnable() { Toutes.Add(this); prochain = 0f; connue = false; }
    private void OnDisable() { Toutes.Remove(this); Eteindre(); }

    // ------------------------------------------------------------------
    // Le soir
    // ------------------------------------------------------------------

    private static int jourDuCalcul = int.MinValue;
    private static float soir, matin;
    /// <summary>L'heure où le soleil passe sous -2°, et celle où il repasse au-dessus.</summary>
    public static (float soir, float matin) Bornes()
    {
        if (HeureJeu.Jour == jourDuCalcul) return (soir, matin);
        jourDuCalcul = HeureJeu.Jour;
        int jour = Climat.JourDeLAnnee(jourDuCalcul);
        // Le matin il monte, l'après-midi il descend
        float Chercher(double sous, double dessus) { for (int i = 0; i < 24; i++) { double m = (sous + dessus) * 0.5; if (Astres.Place(m, jour).hauteur > SoleilDuSoir) dessus = m; else sous = m; } return (float)((sous + dessus) * 0.5); }
        matin = Chercher(0d, Astres.Midi); soir = Chercher(24d, Astres.Midi);
        return (soir, matin);
    }

    private bool Voulue()
    {
        if (fiche == null || SansCourant || EnPanne || EstCassee) return false;
        float h = HeureJeu.Heure;
        if (fiche.publique)
        {
            if (!JourEtNuit.Actif || JourEtNuit.DeLaScene == null) return false;
            if (Meteo.Actif && Meteo.Etat.lumiere < 0.6f) return true; // vent de sable, gros orage
            var (s, m) = Bornes(); float retard = Numero % 1000 * 0.001f * DecalageMaximum / 60f;
            return h >= s + retard || h < m + retard;
        }
        return Mathf.Repeat(h - fiche.horaire.x, 24f) < Mathf.Repeat(fiche.horaire.y - fiche.horaire.x, 24f);
    }

    private void Update()
    {
        if (Time.time >= prochain)
        {
            prochain = Time.time + 0.2f + Numero % 7 * 0.01f;
            bool v = Voulue();
            if (v && !fiche.publique && ReseauElectrique.ImmeubleCoupe(transform.position)) v = false; // l'éclairage public ne dépend d'aucun immeuble
            if (v && ReseauElectrique.Coupe(quartier ??= Quartier.De(transform.position), transform.position)) v = false;
            if (v != Allumee) { if (v) Allumer(); else Eteindre(); }
            connue = true;
        }
        if (Allumee) Vivre();
    }

    private bool connue; // on l'a déjà regardée une fois
    private void Allumer()
    {
        Allumee = true;
        // Déjà la nuit depuis longtemps, ou premier regard sur elle : elle est chaude
        float depuis = Mathf.Repeat(HeureJeu.Heure - Bornes().soir, 24f);
        allumeeA = Time.timeAsDouble - (Time.timeSinceLevelLoad < 2f || depuis > 0.5f && depuis < 14f && !ReseauElectrique.Coupee(quartier) && !connue ? 1000d : 0d);
        Vivre();
        LumiereDeNuit.Inscrire(Lampe);
    }
    private void Eteindre() { Allumee = false; Niveau = 0f; if (Lampe != null) LumiereDeNuit.Retirer(Lampe); Montrer(0f, Color.black); }

    private void Vivre()
    {
        float t = Time.time + Numero % 97, n = 1f; Color c = fiche.Couleur;
        if (fiche.chauffe > 0f)
        {
            // Du rose sombre à l'orange
            float chaud = Mathf.Clamp01((float)((Time.timeAsDouble - allumeeA) / fiche.chauffe));
            n *= Mathf.Lerp(0.12f, 1f, chaud * chaud);
            if (chaud < 1f) c = Color.Lerp(new Color(1f, 0.22f, 0.3f), c, Mathf.SmoothStep(0f, 1f, chaud));
        }
        if (!OptionsDuJoueur.Actuelles.lumieresFixes)
        {
            // Jamais plus de trois changements par seconde
            if (fiche.tremble > 0f) n *= 1f - fiche.tremble * Mathf.PerlinNoise(t * 2.5f, Numero % 31);
            if (Hesite) { float p = Mathf.Repeat(t, 7f); if (p < 0.12f || p > 0.7f && p < 0.95f) n *= 0.08f; }
        }
        if (fiche.tele > 0f) c = Color.Lerp(c, new Color(0.35f, 0.55f, 1f), fiche.tele * Tele(Numero));
        Niveau = n;
        var l = Lampe;
        (l.place, l.sens, l.couleur, l.intensite, l.portee, l.angle, l.force) = (transform.position, transform.rotation, c, fiche.intensite * n, fiche.portee, fiche.ouverture, fiche.force * n);
        Montrer(n, c);
    }

    /// <summary>La lueur de la télé, de 0 à 1. Un soir de match, la même partout au même instant.</summary>
    public static float Tele(int numero)
    {
        float t = Time.time * 1.1f + (NuitDeVille.Match ? 0f : numero % 211 * 3.7f); int i = Mathf.FloorToInt(t);
        float Plan(int k) => Mathf.Repeat(Mathf.Sin((k + (NuitDeVille.Match ? 0 : numero % 211)) * 127.1f) * 43758.55f, 1f);
        return OptionsDuJoueur.Actuelles.lumieresFixes ? 0.5f : Mathf.Lerp(Plan(i), Plan(i + 1), Mathf.SmoothStep(0f, 1f, (t - i) * 4f));
    }

    private void Montrer(float n, Color c)
    {
        if (Mathf.Abs(n - ecrit) < 0.01f && Mathf.Abs(c.r - montree.r) + Mathf.Abs(c.b - montree.b) < 0.02f) return;
        (ecrit, montree) = (n, c);
        foreach (var r in brille) if (r != null) { r.GetPropertyBlock(bloc); bloc.SetColor(Emission, c * (n * fiche.eclat)); r.SetPropertyBlock(bloc); }
    }

    // ------------------------------------------------------------------
    // Cassée
    // ------------------------------------------------------------------

    public bool OnShot(Vector3 point, Vector3 direction) { Casser(point); return false; }
    private void OnCollisionEnter(Collision c) { if (c.relativeVelocity.sqrMagnitude > 36f) Casser(transform.position); }

    public void Casser(Vector3 ou)
    {
        if (EstCassee) return;
        d.lampes.RemoveAll(x => x.numero == Numero || HeureJeu.Total >= x.fin);
        d.lampes.Add(cassure = new Cassure { numero = Numero, quand = HeureJeu.Total, fin = HeureJeu.Total + JoursCassee * 24d });
        Eteindre();
        LampeCassee?.Invoke(this, ou);
        // Le bruit fait lever la tête
        foreach (var q in CorpsPNJ.Tous) if (q != null && q.Debout && (q.transform.position - ou).sqrMagnitude < 20f * 20f) q.Regard.Attirer(3, ou, 2.5f);
    }

    private static readonly string[] plaintes = { "Encore une lampe cassée. On n'y voit plus rien, ici.", "Hier soir, j'ai failli tomber. Ils ont cassé la lampe.", "Ils la répareront quand, cette lampe ?" };
    /// <summary>Le lendemain, un voisin s'en plaint quand le joueur passe. Une fois par lampe.</summary>
    internal static void SePlaindre(Vector3 joueur)
    {
        if (d.lampes.Count == 0) return;
        foreach (var l in Toutes)
        {
            var c = l.SaCassure;
            if (c == null || c.plainte || Math.Floor(HeureJeu.Total / 24d) <= Math.Floor(c.quand / 24d) || (l.transform.position - joueur).sqrMagnitude > 18f * 18f) continue;
            foreach (var q in CorpsPNJ.Tous)
                if (q != null && q.Debout && (q.transform.position - l.transform.position).sqrMagnitude < 15f * 15f && (q.transform.position - joueur).sqrMagnitude < 10f * 10f && (q.transform.position - joueur).sqrMagnitude > 0.5f)
                { c.plainte = true; q.Regard.Attirer(2, l.transform.position, 2f); SousTitres.Dire("", plaintes[l.Numero % plaintes.Length], 0f, q.transform); return; }
        }
    }
}
