using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// L'eau qui monte dans les points bas, quartier par quartier (docs/METEO.md, partie 5). Le même déluge laisse 75 cm là où les égouts sont abandonnés, et 20 cm là où ils sont entretenus.
/// Calculée au même rythme que le sol mouillé : attendre ou laisser passer le temps donne la même eau. Les zones (ZoneInondable) ne font que l'afficher.
/// </summary>
public static class Inondation
{
    public const float Maximum = 80f;
    public const int Bouches = 5;
    private const float ParBouche = 8f;

    [Serializable] public class Etat
    {
        public string quartier = "";
        /// <summary>État des égouts, de 0 à 100. Négatif : celui posé dans la scène.</summary>
        public float drainage = -1f;
        /// <summary>Hauteur d'eau au point le plus bas, en cm.</summary>
        public float eau;
        /// <summary>Un bit par bouche bouchée.</summary>
        public int bouchees;
        public bool sable;
        public int jour = -1;
    }
    [Serializable] private class Donnees { public List<Etat> quartiers = new List<Etat>(); }
    private static Donnees d = new Donnees();

    /// <summary>Une bouche vient d'être débouchée à la main par le joueur, avec tant de voisins.</summary>
    public static event Action<BoucheEgout, int> Debouchee;
    internal static void Annoncer(BoucheEgout b, int voisins) => Debouchee?.Invoke(b, voisins);

    // ------------------------------------------------------------------
    // Les calculs, sans Unity
    // ------------------------------------------------------------------

    /// <summary>En cm par minute réelle, à partir de 30 mm/h.</summary>
    public static float Montee(float pluie, float drainage) => pluie < 30f ? 0f : pluie / 80f * 20f * (1f - drainage / 100f);
    public static float Descente(float drainage) => 2f + drainage / 10f;
    public static float Suivante(float eau, float pluie, float drainage, float minutes) => Mathf.Clamp(eau + (pluie >= 30f ? Montee(pluie, drainage) : -Descente(drainage)) * minutes, 0f, Maximum);
    public static int NombreDeBouchees(int masque) { int n = 0; for (int i = 0; i < Bouches; i++) if ((masque & (1 << i)) != 0) n++; return n; }

    // ------------------------------------------------------------------
    // L'état de la ville
    // ------------------------------------------------------------------

    public static IReadOnlyList<Etat> Tous => d.quartiers;
    public static Etat De(string quartier)
    {
        foreach (var q in d.quartiers) if (q.quartier == quartier) return q;
        var e = new Etat { quartier = quartier };
        d.quartiers.Add(e);
        return e;
    }
    /// <summary>L'état réel des égouts : ce que la commune entretient, moins les bouches bouchées.</summary>
    public static float Drainage(string quartier) { var e = De(quartier); return Mathf.Max(0f, (e.drainage >= 0f ? e.drainage : Quartier.DrainageDe(quartier)) - ParBouche * NombreDeBouchees(e.bouchees)); }
    /// <summary>Hauteur d'eau aux points bas de ce quartier, en cm.</summary>
    public static float Eau(string quartier) => Meteo.Actif ? De(quartier).eau : 0f;
    public static bool Bouchee(string quartier, int numero) => (De(quartier).bouchees & (1 << numero)) != 0;
    public static void Boucher(string quartier, int numero, bool oui) { var e = De(quartier); if (oui) e.bouchees |= 1 << numero; else e.bouchees &= ~(1 << numero); }
    /// <summary>Tout est sec et débouché (essais, panneau).</summary>
    public static void Vider() => d = new Donnees();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { d = new Donnees(); Debouchee = null; noms.Clear(); prochainsNoms = 0f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Ecouter()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("inondation", d);
        EtatTelephone.Charge += () => d = EtatTelephone.Actuel.Lire<Donnees>("inondation");
        d = EtatTelephone.Actuel.Lire<Donnees>("inondation");
        SolMouille.APas += Avancer;
    }

    private static readonly List<string> noms = new List<string>();
    private static float prochainsNoms;
    private static void Avancer(double t, EtatMeteo e)
    {
        if (noms.Count == 0 || Time.unscaledTime >= prochainsNoms) { prochainsNoms = Time.unscaledTime + 5f; noms.Clear(); noms.Add(Quartier.Ailleurs); noms.AddRange(Quartier.Noms); }
        int jour = (int)Math.Floor(t / 24d);
        foreach (string n in noms)
        {
            var q = De(n);
            if (q.eau > 0f || e.pluie >= 30f) q.eau = Suivante(q.eau, e.pluie, Drainage(n), (float)(SolMouille.Pas * 150d / 60d));
            // Une tempête de sable bouche deux ou trois bouches : un orage le lendemain est la pire combinaison
            if (e.poussiere > 0.5f && !q.sable) { q.sable = true; int combien = 2 + Hasard.Entier("sable egout " + n, 2, jour); for (int i = 0; i < combien; i++) Encrasser(q, jour * 10 + i); }
            else if (e.poussiere < 0.1f) q.sable = false;
            if (q.jour == jour) continue;
            // Les déchets en bouchent une de temps en temps ; la commune en nettoie, surtout là où elle passe
            if (q.jour >= 0)
            {
                float h = Hasard.De("egout " + n, jour), soin = Quartier.DrainageDe(n) / 100f;
                if (h < 0.22f * (1.2f - soin)) Encrasser(q, jour * 10 + 7);
                else if (h > 1f - 0.45f * soin) Nettoyer(q, jour);
            }
            q.jour = jour;
        }
    }
    private static void Encrasser(Etat q, long quand) { int k = Hasard.Entier("bouche " + q.quartier, Bouches, quand); for (int i = 0; i < Bouches; i++, k = (k + 1) % Bouches) if ((q.bouchees & (1 << k)) == 0) { q.bouchees |= 1 << k; return; } }
    private static void Nettoyer(Etat q, long quand) { int k = Hasard.Entier("propre " + q.quartier, Bouches, quand); for (int i = 0; i < Bouches; i++, k = (k + 1) % Bouches) if ((q.bouchees & (1 << k)) != 0) { q.bouchees &= ~(1 << k); return; } }

    // ------------------------------------------------------------------
    // L'eau à un endroit
    // ------------------------------------------------------------------

    /// <summary>Il y a de l'eau dans une zone chargée.</summary>
    public static bool Active => ZoneInondable.Pleines.Count > 0;
    /// <summary>Profondeur au-dessus de ce point du sol, en mètres. Zéro hors des points bas.</summary>
    public static float Profondeur(Vector3 sol) => ZoneInondable.Pleines.Count == 0 ? 0f : ZoneInondable.A(sol, out _);

    /// <summary>Au-delà, personne n'entre dans l'eau de lui-même.</summary>
    public const float Refus = 0.20f;
    // Ceux qui acceptent de se mouiller : ils vont pousser une voiture, déboucher un égout
    private static readonly HashSet<Transform> courageux = new HashSet<Transform>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Oublier() => courageux.Clear();
    public static void Accepter(Transform qui, bool oui) { if (oui) courageux.Add(qui); else courageux.Remove(qui); }
    /// <summary>Un passant refuse d'aller là : trop d'eau, et plus que là où il est déjà.</summary>
    public static bool Refuse(Transform qui, Vector3 vers)
    {
        if (ZoneInondable.Pleines.Count == 0) return false;
        float la = ZoneInondable.A(vers, out _);
        return la > Refus && la > ZoneInondable.A(qui.position, out _) + 0.01f && !courageux.Contains(qui);
    }
    /// <summary>Part de sa vitesse qu'il garde : dans 50 cm d'eau, les trois quarts.</summary>
    public static float Allure(Vector3 pieds) => ZoneInondable.Pleines.Count == 0 ? 1f : Nage.FacteurEau(ZoneInondable.A(pieds, out _));
}
