using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// L'horoscope du jour (docs/TELEPHONE.md, partie 15). Chaque matin à 6 h : une phrase, une couleur, trois notes, et parfois quelque chose dans la rue.
/// Tout est tiré avec Hasard : le même jour d'une même partie donne toujours la même chose, même après un rechargement ou une attente.
/// </summary>
public static class Horoscope
{
    public enum Suite { Rien, ClinDOeil, ArriveVraiment }
    [Serializable] public class Passee { public string cle = ""; public int jour; }
    [Serializable]
    public class Donnees
    {
        public int naissance, mois; // jour et mois. 0 : pas encore choisis
        public int journee = -1;    // celle de la phrase affichée
        public string cle = "";
        public bool lu, fait;
        public List<Passee> passees = new List<Passee>();
    }

    public static readonly string[] Signes = { "Capricorne", "Verseau", "Poissons", "Bélier", "Taureau", "Gémeaux", "Cancer", "Lion", "Vierge", "Balance", "Scorpion", "Sagittaire" };
    // Dernier jour de chaque signe, mois par mois
    private static readonly int[] finDuSigne = { 19, 18, 20, 19, 20, 20, 22, 22, 22, 22, 21, 21 };
    public static readonly (string nom, int couleur)[] Couleurs =
    {
        ("Bleu volet", 0x2C6FB3), ("Harissa", 0xD5432E), ("Citron de Menzel", 0xE9C63A), ("Vert olive", 0x76963B), ("Blanc chaux", 0xEFE8D8), ("Jasmin", 0xF6E9B8), ("Rose laurier", 0xD9628E), ("Gris lundi", 0x858A94), ("Orange de Nabeul", 0xE8892B),
    };

    private const string Cle = "horoscope";
    private const int Repos = 30;
    private static Donnees d = new Donnees();
    private static List<FichePrediction> fiches;
    public static event Action Change;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); fiches = null; Change = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, d);
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>(Cle); Change?.Invoke(); }

    public static IReadOnlyList<FichePrediction> Fiches => fiches ??= Resources.LoadAll<FichePrediction>("Telephone/Horoscope").Where(f => f.cle != "").OrderBy(f => f.cle, StringComparer.Ordinal).ToList();

    public static bool Commence => d.mois > 0;
    public static int Signe => SigneDe(d.naissance, d.mois);
    public static (int jour, int mois) Naissance => (d.naissance, d.mois);
    public static int SigneDe(int jour, int mois) => mois < 1 ? 0 : (jour <= finDuSigne[mois - 1] ? mois - 1 : mois) % 12;

    /// <summary>La journée de l'horoscope change à 6 h du matin.</summary>
    public static int Journee => (int)Math.Floor((HeureJeu.Total - 6d) / 24d);

    public static void Naitre(int jour, int mois) { (d.naissance, d.mois) = (jour, mois); Jour(); Change?.Invoke(); }

    /// <summary>La phrase d'aujourd'hui, tirée au besoin. Null : pas encore de date de naissance.</summary>
    public static FichePrediction Aujourdhui { get { Jour(); return Fiches.FirstOrDefault(f => f.cle == d.cle); } }
    public static bool Lu => !Commence || d.lu && d.journee == Journee;
    public static void Lire() { Jour(); if (d.lu) return; d.lu = true; Change?.Invoke(); }
    /// <summary>Ce qui devait arriver aujourd'hui est arrivé, ou n'arrivera plus.</summary>
    public static bool Fait { get => d.fait; set => d.fait = value; }

    /// <summary>Couleur du jour, puis Amour, Argent et Klaxon sur 5.</summary>
    public static (int couleur, int amour, int argent, int klaxon) Notes(int journee) => (Hasard.Entier("horoscope couleur", Couleurs.Length, journee), Hasard.Entier("amour", 6, journee), Hasard.Entier("argent", 6, journee), Hasard.Entier("klaxon", 6, journee));

    /// <summary>70 % rien, 20 % un clin d'œil, 10 % ça arrive vraiment.</summary>
    public static Suite SuiteDe(int journee) { float x = Hasard.De("horoscope suite", journee); return x < 0.7f ? Suite.Rien : x < 0.9f ? Suite.ClinDOeil : Suite.ArriveVraiment; }

    // Aucune phrase ne revient avant 30 jours. Tant qu'il y en a moins de 30, elles passent toutes avant qu'une seule ne revienne.
    public static FichePrediction Choisir(IReadOnlyList<FichePrediction> toutes, List<Passee> passees, int journee)
    {
        if (toutes.Count == 0) return null;
        var pris = new HashSet<string>();
        if (toutes.Count > Repos) { foreach (var p in passees) if (journee - p.jour <= Repos) pris.Add(p.cle); }
        else
        {
            // Le tour en cours, et jamais celle de la veille
            int tour = passees.Count % toutes.Count;
            for (int i = Mathf.Max(0, passees.Count - Mathf.Max(1, tour)); i < passees.Count; i++) pris.Add(passees[i].cle);
        }
        var libres = toutes.Where(f => !pris.Contains(f.cle)).ToList();
        var f = libres[Hasard.Entier("horoscope phrase", libres.Count, journee)];
        passees.Add(new Passee { cle = f.cle, jour = journee });
        return f;
    }

    private static void Jour()
    {
        if (!Commence || d.journee == Journee) return;
        // Des jours sautés : personne n'a lu ces phrases-là
        d.journee = Journee;
        var f = Choisir(Fiches, d.passees, d.journee);
        (d.cle, d.lu, d.fait) = (f != null ? f.cle : "", false, false);
        if (d.passees.Count > 400) d.passees.RemoveRange(0, d.passees.Count - 400 + (400 % Math.Max(1, Fiches.Count)));
        Change?.Invoke();
    }

    /// <summary>L'horoscope d'un contact pour aujourd'hui.</summary>
    public static string DuContact(FicheContact c)
    {
        var autres = Fiches.Where(f => f.cle != d.cle).ToList();
        return autres.Count == 0 ? "" : $"{Signes[Hasard.Entier("signe" + c.cle, 12, 0)]} : « {autres[Hasard.Entier("horoscope" + c.cle, autres.Count, d.journee)].texte} »";
    }
}
