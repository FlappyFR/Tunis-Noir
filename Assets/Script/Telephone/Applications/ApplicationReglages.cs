using System.Linq;
using UnityEngine;

/// <summary>Les réglages du téléphone (docs/TELEPHONE.md, partie 7). Tout s'applique tout de suite et se sauvegarde.</summary>
public sealed class ApplicationReglages : ApplicationTelephone
{
    private static ReglagesDuJoueur J => EtatTelephone.Actuel.reglages;
    private static ReglagesTelephone R => ReglagesTelephone.ParDefaut;
    private bool verrou;

    private void Changer() => Telephone.ReglagesChanges();

    protected override void Accueil(PageTelephone p)
    {
        p.Titre("Réglages");
        p.Section("Écran");
        p.Ligne("Fond d'écran", "Accueil et verrouillage", valider: () => Aller(Fonds), icone: "e3f4", fleche: true);
        p.Choix("Apparence", new[] { "Claire", "Sombre", "Selon l'heure" }, J.apparence, v => { J.apparence = v; Changer(); });
        p.Choix("Texte", new[] { "Normal", "Grand", "Très grand" }, J.tailleDuTexte, v => { J.tailleDuTexte = v; Changer(); });
        p.Curseur("Écran agrandi", J.taille, 50, 80, 5, v => { J.taille = v; Changer(); }, " %");
        p.Couleurs("Accents", ThemeTelephone.Accents, J.accent, v => { J.accent = v; Changer(); });
        p.Couleurs("Coque", ThemeTelephone.Coques, J.coque, v => { J.coque = v; Changer(); });
        p.Section("Son");
        p.Choix("Mode", new[] { "Sonnerie", "Vibreur", "Silence" }, J.mode, v =>
        {
            J.mode = v;
            Changer();
            if (v == 1) Telephone.HautParleur.Vibrer(1);
        });
        p.Curseur("Volume", J.volume, 0, 10, 1, v => { J.volume = v; Changer(); Telephone.HautParleur.Jouer(R.recu); });
        p.Ligne("Sonnerie", null, NomDeLaSonnerie(J.sonnerie), () => Aller(Sonneries), "e405", ThemeTelephone.Hexa(0x5A4A93), fleche: true);
        p.Section("Conduite");
        p.Ligne("Météo à l'écran", "Éclairs, pluie, volume", valider: () => Aller(TempsQuIlFait), icone: "e2bd", couleur: ThemeTelephone.Hexa(0x3E5A7A), fleche: true);
        p.Ligne("En voiture", "Flou, vibration, volumes", valider: () => Aller(EnVoiture), icone: "e531", couleur: ThemeTelephone.Hexa(0x2F6B5E), fleche: true);
    }

    private void TempsQuIlFait(PageTelephone p)
    {
        var o = OptionsDuJoueur.Actuelles;
        p.Titre("Météo à l'écran");
        p.Section("Image");
        p.Choix("Éclairs", new[] { "Normaux", "Réduits" }, o.eclairsReduits ? 1 : 0, v => { o.eclairsReduits = v == 1; Changer(); });
        p.Curseur("Pluie et sable", o.densiteMeteo, 30, 100, 10, v => { o.densiteMeteo = v; Changer(); }, " %");
        p.Section("Volume");
        p.Curseur("Météo", o.volumeMeteo, 0, 10, 1, v => { o.volumeMeteo = v; Changer(); });
    }

    // Certaines personnes ne supportent pas ces effets : chacun se coupe
    private void EnVoiture(PageTelephone p)
    {
        var o = OptionsDuJoueur.Actuelles;
        p.Titre("En voiture");
        p.Section("Image");
        p.Curseur("Flou de vitesse", o.flou, 0, 100, 10, v => { o.flou = v; Changer(); }, " %");
        p.Interrupteur("Flou en tournant", o.flouEnTournant, v => { o.flouEnTournant = v; Changer(); }, "Quand je tourne la caméra");
        p.Interrupteur("Traînées de lumière", o.trainees, v => { o.trainees = v; Changer(); }, "La nuit");
        p.Choix("Éblouissement", new[] { "Normal", "Réduit" }, o.eblouissementReduit ? 1 : 0, v => { o.eblouissementReduit = v == 1; Changer(); });
        p.Interrupteur("Air chaud", o.airChaud, v => { o.airChaud = v; Changer(); }, "Il tremble en pleine canicule");
        p.Section("Mouvement");
        p.Curseur("Caméra", o.mouvements, 0, 100, 10, v => { o.mouvements = v; Changer(); }, " %");
        p.Curseur("Vibration", o.vibration, 0, 100, 10, v => { o.vibration = v; Changer(); }, " %");
        p.Section("Volume");
        p.Curseur("Moteur", o.moteur, 0, 10, 1, v => { o.moteur = v; Changer(); });
        p.Curseur("Pneus", o.pneus, 0, 10, 1, v => { o.pneus = v; Changer(); });
    }

    public static string NomDeLaSonnerie(int i) => R.sonneries != null && i >= 0 && i < R.sonneries.Length ? R.sonneries[i].nom : "-";

    private void Fonds(PageTelephone p)
    {
        p.Titre("Fond d'écran");
        p.Rangee(("Accueil", () => { verrou = false; Redessiner(); }, !verrou), ("Verrouillage", () => { verrou = true; Redessiner(); }, verrou));
        p.Espace(6f);
        string actuel = verrou ? J.fondVerrou : J.fondAccueil;
        var noms = Enumerable.Range(0, R.fonds?.Length ?? 0).Select(i => i.ToString()).ToList();
        if (Telephone.Fond(actuel, out bool perdu) != null && perdu) actuel = "0";
        if (AlbumPhotos.Toutes.Count > 0) p.Ligne("Mes photos", actuel.StartsWith("photo:") ? "Une photo est choisie" : null, null, () => Telephone.Ouvrir("photos"), "e412", ThemeTelephone.Hexa(0x9A4B2A), fleche: true);
        p.Vignettes(noms.Count, 3, 1.9f, i => Telephone.Fond(noms[i]), i => Choisir(noms[i]), i => noms[i] == actuel);
    }

    private void Choisir(string nom)
    {
        if (verrou) J.fondVerrou = nom; else J.fondAccueil = nom;
        Changer();
    }

    private void Sonneries(PageTelephone p)
    {
        p.Titre("Sonnerie");
        for (int i = 0; i < (R.sonneries?.Length ?? 0); i++)
        {
            int k = i;
            p.Ligne(R.sonneries[i].nom, null, i == J.sonnerie ? "Choisie" : null, () =>
            {
                // Le même : l'écouter ou l'arrêter
                if (J.sonnerie == k && Telephone.HautParleur.Sonne) { Telephone.HautParleur.Arreter(); return; }
                J.sonnerie = k;
                Changer();
                Telephone.HautParleur.Sonner(k, 6f);
            }, i == J.sonnerie ? "e5ca" : "e405", i == J.sonnerie ? ThemeTelephone.Accent : ThemeTelephone.Trait);
        }
    }

    protected override bool SurRetour() { Telephone.HautParleur.Arreter(); return false; }
    protected override void Ferme() => Telephone.HautParleur.Arreter();
    public override void Pause(bool enPause) { if (enPause) Telephone.HautParleur.Arreter(); }
}
