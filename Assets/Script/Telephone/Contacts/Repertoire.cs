using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Ce que fait un contact en ce moment.</summary>
public enum VieDuContact { Libre, Travaille, Dort, Absent }

/// <summary>Le répertoire du joueur : qui il connaît, ce qu'ils pensent de lui, et ce qu'ils font à cette heure. Sauvegardé.</summary>
public static class Repertoire
{
    [Serializable]
    public class Suivi
    {
        public string cle = "";
        public float relation;
        public bool connu, favori, mort, arrete, bloque;
        /// <summary>Sonnerie choisie par le joueur. -1 : celle de la fiche.</summary>
        public int sonnerie = -1;
    }
    [Serializable] private class Donnees { public List<Suivi> suivis = new List<Suivi>(); }

    private const string Cle = "contacts";
    private static Donnees donnees = new Donnees();
    private static FicheContact[] fiches;
    private static readonly List<FicheContact> ajoutes = new List<FicheContact>();
    public static event Action Change;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Demarrer()
    {
        Change = null; fiches = null; ajoutes.Clear();
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, donnees);
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() { donnees = EtatTelephone.Actuel.Lire<Donnees>(Cle); Change?.Invoke(); }

    /// <summary>Toutes les fiches du jeu, connues ou non.</summary>
    public static IEnumerable<FicheContact> Tous => (fiches ??= Resources.LoadAll<FicheContact>("Telephone/Contacts")).Concat(ajoutes);
    /// <summary>Ceux que le joueur a dans son téléphone, par ordre alphabétique.</summary>
    public static IEnumerable<FicheContact> Connus => Tous.Where(c => Etat(c).connu).OrderBy(c => c.nom, StringComparer.CurrentCultureIgnoreCase);
    public static FicheContact Trouver(string cle) => string.IsNullOrEmpty(cle) ? null : Tous.FirstOrDefault(c => c.cle == cle);

    /// <summary>Ajoute une fiche créée pendant la partie (essais, mission).</summary>
    public static void Ajouter(FicheContact c) { if (c != null && !Tous.Contains(c)) { ajoutes.Add(c); Change?.Invoke(); } }

    public static Suivi Etat(FicheContact c)
    {
        var s = donnees.suivis.Find(x => x.cle == c.cle);
        if (s == null) donnees.suivis.Add(s = new Suivi { cle = c.cle, relation = c.relation, connu = c.connuAuDebut });
        return s;
    }

    public static float Relation(FicheContact c) => Etat(c).relation;
    public static void Changer(FicheContact c, float de) { var s = Etat(c); s.relation = Mathf.Clamp(s.relation + de, 0f, 100f); }
    /// <summary>Le joueur vient d'avoir son numéro.</summary>
    public static void Rencontrer(FicheContact c) { Etat(c).connu = true; Change?.Invoke(); }
    public static void Prevenir() => Change?.Invoke();

    private static bool Entre(float h, float de, float a) => de <= a ? h >= de && h < a : h >= de || h < a;

    public static VieDuContact Vie(FicheContact c) => Vie(c, HeureJeu.Total);
    public static VieDuContact Vie(FicheContact c, double total)
    {
        var s = Etat(c);
        if (s.mort || s.arrete) return VieDuContact.Absent;
        if (c.secours || c.Groupe) return VieDuContact.Libre;
        int jour = (int)Math.Floor(total / 24d);
        float h = (float)(total - jour * 24d);
        if (!Entre(h, c.seLeve, c.seCouche)) return VieDuContact.Dort;
        if (c.travailleDe != c.travailleA && Entre(h, c.travailleDe, c.travailleA) && (c.joursDeTravail & CreneauMission.Du(jour)) != 0) return VieDuContact.Travaille;
        return VieDuContact.Libre;
    }
}
