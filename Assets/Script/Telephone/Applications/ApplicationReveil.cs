using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Réveil : attendre jusqu'à une heure, ou être prévenu à cette heure (docs/TELEPHONE.md, partie 13).</summary>
public sealed class ApplicationReveil : ApplicationTelephone
{
    [Serializable] public class Rappel { public double quand; public string quoi = ""; [NonSerialized] internal HeureJeu.RendezVous prevu; }
    [Serializable] public class Donnees { public List<Rappel> rappels = new List<Rappel>(); }

    private const string Cle = "reveil";
    private Donnees donnees = new Donnees();
    private float choisie = -1f; // heure de la molette
    private string refus = "";

    public IReadOnlyList<Rappel> Rappels => donnees.rappels;
    public float HeureChoisie => choisie;

    protected override void Installee()
    {
        EtatTelephone.AvantDEnregistrer += Ecrire;
        EtatTelephone.Charge += Relire;
        Relire();
    }

    public override void Retirer()
    {
        EtatTelephone.AvantDEnregistrer -= Ecrire;
        EtatTelephone.Charge -= Relire;
        foreach (var r in donnees.rappels) HeureJeu.Annuler(r.prevu);
    }

    private void Ecrire() => EtatTelephone.Actuel.Ecrire(Cle, donnees);
    private void Relire()
    {
        foreach (var r in donnees.rappels) HeureJeu.Annuler(r.prevu);
        donnees = EtatTelephone.Actuel.Lire<Donnees>(Cle);
        foreach (var r in donnees.rappels) Programmer(r);
        Redessiner();
    }

    private void Programmer(Rappel r) => r.prevu = HeureJeu.Prevoir(r.quand, () =>
    {
        donnees.rappels.Remove(r);
        Telephone.HautParleur.Jouer(ReglagesTelephone.ParDefaut.alarme, 1f, false);
        Telephone.HautParleur.Vibrer(3);
        Telephone.Notifications.Envoyer(Fiche.cle, r.quoi == "" ? "Rappel" : r.quoi, "Il est " + HeureJeu.Ecrire((float)(r.quand % 24d)));
        Redessiner();
    }, r.quoi == "" ? "Rappel" : r.quoi);

    /// <summary>Le téléphone sonnera à cette heure (voir HeureJeu.Total).</summary>
    public Rappel Prevenir(double quand, string quoi)
    {
        foreach (var x in donnees.rappels) if (Math.Abs(x.quand - quand) < 0.01d && x.quoi == quoi) return x;
        var r = new Rappel { quand = quand, quoi = quoi ?? "" };
        donnees.rappels.Add(r);
        donnees.rappels.Sort((a, b) => a.quand.CompareTo(b.quand));
        Programmer(r);
        return r;
    }

    /// <summary>Une autre application propose une heure (un rendez-vous de Chut).</summary>
    public override bool Partager(PartageTelephone partage)
    {
        if (partage == null || partage.nombre < 0d) return false;
        choisie = (float)(partage.nombre % 24d);
        Telephone.Ouvrir(this);
        RevenirAuDebut();
        return true;
    }

    protected override void Ouvre() { refus = ""; if (choisie < 0f) choisie = Mathf.Floor(HeureJeu.Heure + 1f) % 24f; }

    private static string Duree(double heures)
    {
        int m = Mathf.RoundToInt((float)(heures * 60d));
        return m < 60 ? $"{m} min" : m % 60 == 0 ? $"{m / 60} h" : $"{m / 60} h {m % 60:00}";
    }

    private void Choisir(float h) { choisie = Mathf.Repeat(h, 24f); refus = ""; Redessiner(); }

    private void AttendreJusqua(double heures)
    {
        if (!Telephone.Attente.Commencer(heures, out refus)) Redessiner();
        else choisie = -1f;
    }

    protected override void Accueil(PageTelephone p)
    {
        if (choisie < 0f) choisie = Mathf.Floor(HeureJeu.Heure + 1f) % 24f;
        p.Titre("Réveil");
        // Une mission attend un moment précis : elle passe en premier
        foreach (var m in CreneauMission.Attendues)
        {
            double ouvre = m.creneau.ProchaineOuverture(HeureJeu.Total);
            if (ouvre < 0d || ouvre <= HeureJeu.Total) continue;
            double avant = Math.Max(HeureJeu.Total, ouvre - 0.25d), attente = avant - HeureJeu.Total;
            string aPartir = HeureJeu.Ecrire((float)(ouvre % 24d)), jusqua = HeureJeu.Ecrire((float)(avant % 24d));
            p.Ligne(m.phrase, "À partir de " + aPartir, icone: "e153", couleur: ThemeTelephone.Hexa(0x8A2E2E));
            if (attente > 0.01d) p.Bouton($"Attendre jusqu'à {jusqua}", () => AttendreJusqua(attente));
        }

        Molette(p);
        double reste = HeureJeu.Attente(choisie);
        p.Paragraphe(reste < 0.009d ? "C'est l'heure qu'il est" : $"Dans {Duree(reste)}", 28, ThemeTelephone.TexteDoux, 2, TextAnchor.UpperCenter);
        p.Espace(8f);
        p.Rangee(("Matin", () => Choisir(8f), choisie == 8f), ("Midi", () => Choisir(12f), choisie == 12f));
        p.Rangee(("Soir", () => Choisir(20f), choisie == 20f), ("Nuit", () => Choisir(23f), choisie == 23f));
        p.Espace(12f);
        p.Bouton("Attendre", () => AttendreJusqua(HeureJeu.Attente(choisie)), icone: "e425");
        p.Bouton("Me prévenir", () => { double q = HeureJeu.Attente(choisie); if (q > 0.009d) Prevenir(HeureJeu.Total + q, ""); Redessiner(); }, false, icone: "e7f4");
        if (refus != "") p.Paragraphe(refus, 26, ThemeTelephone.Danger, 2, TextAnchor.UpperCenter);

        if (donnees.rappels.Count == 0) return;
        p.Section("Rappels");
        foreach (var r in donnees.rappels)
        {
            var x = r;
            int j = (int)Math.Floor(r.quand / 24d);
            string jour = j == HeureJeu.Jour ? "Aujourd'hui" : j == HeureJeu.Jour + 1 ? "Demain" : Calendrier.Long(j);
            p.Ligne(HeureJeu.Ecrire((float)(r.quand % 24d)), string.IsNullOrEmpty(r.quoi) ? jour : $"{r.quoi}, {jour}", "Enlever", () => { HeureJeu.Annuler(x.prevu); donnees.rappels.Remove(x); Redessiner(); }, "e855", ThemeTelephone.Hexa(0x5A4A93));
        }
    }

    // La molette : l'heure en grand, les voisines qui s'effacent. À gauche et à droite : un quart d'heure ; plus loin en haut et en bas : une heure.
    private void Molette(PageTelephone p)
    {
        const float H = 250f;
        float x = PageTelephone.Marge, l = p.LargeurUtile;
        var c = PageTelephone.Forme(p.Contenu, x, p.Y, l, H, ThemeTelephone.Carte, ThemeTelephone.Arrondi(26), "Molette").rectTransform;
        p.Y += H + 14f;
        int h = Mathf.FloorToInt(choisie), m = Mathf.RoundToInt((choisie - h) * 60f) % 60;
        for (int k = 0; k < 2; k++)
        {
            bool heures = k == 0;
            float cx = heures ? 0f : l * 0.5f;
            var zone = PageTelephone.Zone(c, cx + (heures ? 30f : 10f), 0f, l * 0.5f - 40f, H, heures ? "Heures" : "Minutes");
            float lz = l * 0.5f - 40f;
            for (int i = -1; i <= 1; i++)
            {
                int v = heures ? (h + i + 24) % 24 : (m + i * 15 + 60) % 60;
                bool la = i == 0;
                Color encre = la ? ThemeTelephone.Texte : ThemeTelephone.TexteDoux;
                if (!la) encre.a = 0.5f;
                PageTelephone.Ecrire(zone, $"{v:00}", 0f, H * 0.5f - (la ? 60f : 25f) + i * 84f, lz, la ? 120f : 50f, la ? 92 : 40, encre, la ? 3 : 1, TextAnchor.MiddleCenter, fixe: true);
            }
            void Regler(int sens) => Choisir(heures ? choisie + sens : h + ((m + sens * 15 + 60) % 60) / 60f);
            // Au doigt : la moitié haute recule, la moitié basse avance
            var e = p.Toucher(zone, null, 20, Regler);
            e.valider = () => { float y = p.Ecran.EndroitDans(zone).y; Regler(y < H * 0.38f ? -1 : 1); };
        }
        PageTelephone.Ecrire(c, ":", l * 0.5f - 20f, H * 0.5f - 66f, 40f, 120f, 80, ThemeTelephone.Texte, 3, TextAnchor.MiddleCenter, fixe: true);
    }
}
