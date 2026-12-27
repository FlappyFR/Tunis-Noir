using System;
using UnityEngine;

/// <summary>Voitures : état, dernière place, commandes à distance, dépannage, radio au démarrage (docs/TELEPHONE.md, partie 6). Tout le contenu vient de MesVoitures.</summary>
public sealed class ApplicationVoitures : ApplicationTelephone
{
    private const int NomMaximum = 16;
    private MesVoitures.Voiture ouverte;
    private string phrase = "", saisie = "";

    protected override void Installee() { MesVoitures.Change += Redessiner; MesVoitures.Depannee += Depannee; }
    public override void Retirer() { MesVoitures.Change -= Redessiner; MesVoitures.Depannee -= Depannee; }

    private void Depannee(MesVoitures.Voiture v, string quoi) => Telephone.Notifications.Envoyer(Fiche.cle, v.nom, quoi, v.cle);
    public override void OuvrirDepuisUneNotification(string argument)
    {
        foreach (var v in MesVoitures.Toutes) if (v.cle == argument) { RevenirAuDebut(); Montrer(v); return; }
    }

    private Vector3 Ici => Telephone.transform.position;

    protected override void Ouvre()
    {
        phrase = "";
        // Elle est sous ses yeux : son état est à jour
        foreach (var v in MesVoitures.Toutes) if (v.objet != null && Vector3.Distance(v.objet.transform.position, Ici) < MesVoitures.PorteeDesPortes) v.objet.Relever();
    }

    private static string Ecrire(float metres) => metres < 1000f ? $"{Mathf.RoundToInt(metres / 5f) * 5} m" : $"{metres / 1000f:0.0} km".Replace('.', ',');
    private string Place(MesVoitures.Voiture v) => v.Conduite ? "Vous êtes au volant" : $"{Majuscule(v.quartier)}, à {Ecrire(MesVoitures.Distance(v, Ici))}";
    private static string Majuscule(string s) => string.IsNullOrEmpty(s) ? "En ville" : s == "la ville" ? "En ville" : char.ToUpper(s[0]) + s.Substring(1);

    // La photo, coins arrondis, avec le nom et la plaque dessous
    private void Photo(PageTelephone p, MesVoitures.Voiture v, float h)
    {
        var f = v.objet != null ? v.objet.GetComponent<Habitacle>().Fiche : null;
        var c = PageTelephone.Forme(p.Contenu, PageTelephone.Marge, p.Y, p.LargeurUtile, h, ThemeTelephone.Carte, ThemeTelephone.Arrondi(26), "Photo de la voiture");
        if (f != null && f.photo != null)
        {
            c.gameObject.AddComponent<UnityEngine.UI.Mask>();
            float hp = p.LargeurUtile * f.photo.height / f.photo.width;
            PageTelephone.Photo(c.transform, 0f, (h - hp) * 0.5f, p.LargeurUtile, hp, f.photo);
        }
        else PageTelephone.Icone(c.transform, "e531", (p.LargeurUtile - h) * 0.5f, 0f, h, 90, ThemeTelephone.TexteDoux);
        p.Y += h + 12f;
    }

    protected override void Accueil(PageTelephone p)
    {
        p.Titre("Voitures");
        if (MesVoitures.Toutes.Count == 0) { p.Vide("e531", "Aucune voiture à votre nom."); return; }
        foreach (var x in MesVoitures.Toutes)
        {
            var v = x;
            Photo(p, v, 230f);
            var l = p.Ligne(v.nom, v.plaque, v.Conduite ? "Au volant" : Ecrire(MesVoitures.Distance(v, Ici)), () => Montrer(v), fleche: true, gras: true);
            l.name = "Voiture " + v.cle;
            p.Espace(14f);
        }
    }

    private void Montrer(MesVoitures.Voiture v) { (ouverte, phrase) = (v, ""); Aller(Voiture); }

    private void Voiture(PageTelephone p)
    {
        var v = ouverte;
        p.Titre(v.nom, v.plaque);
        Photo(p, v, 210f);
        if (phrase != "") p.Paragraphe(phrase, 25, ThemeTelephone.Danger, 2);

        p.Section("Où elle est");
        var ou = p.Ligne(Place(v), v.Conduite ? null : $"Garée {Quand(v.garee)}", icone: "e0c8", couleur: ThemeTelephone.Hexa(0x1F7C7A));
        var texte = ou.GetComponentInChildren<UnityEngine.UI.Text>();
        if (!v.Conduite)
        {
            foreach (var t in ou.GetComponentsInChildren<UnityEngine.UI.Text>()) if (t.text == Place(v)) texte = t;
            string avant = Place(v);
            p.ChaqueImage = _ => { string s = Place(v); if (s != avant && texte != null) texte.text = avant = s; };
            bool montre = RepereDeLieu.Montre == v.cle;
            p.Bouton(montre ? "Enlever le repère" : "Montrer le chemin", () => { if (RepereDeLieu.Montre == v.cle) RepereDeLieu.Retirer(v.cle); else if (MesVoitures.Distance(v, Ici) <= 30f) phrase = "Elle est juste là."; else RepereDeLieu.Montrer(v.cle, v.place); Redessiner(); }, !montre, icone: "e55f");
        }
        if (MesVoitures.Connectee(v))
        {
            string trop = "Trop loin de la voiture.";
            if (!v.Conduite)
            {
                p.Bouton(v.verrouillee ? "Déverrouiller" : "Verrouiller", () => { phrase = MesVoitures.Verrouiller(v, !v.verrouillee, Ici) ? "" : trop; Redessiner(); }, false, icone: v.verrouillee ? "e898" : "e897");
                p.Bouton("Faire sonner", () => { phrase = MesVoitures.FaireSonner(v, Ici) ? "" : trop; Redessiner(); }, false, icone: "e050");
            }
        }

        p.Section("État");
        p.Ligne("Carrosserie", null, v.carrosserie);
        p.Ligne("Vitres", null, v.vitres);
        p.Ligne("Portières", null, v.portieres);
        p.Ligne("Pneus", null, v.pneus);

        p.Section("Dépannage");
        if (v.depannage >= 0d) p.Ligne("La dépanneuse arrive", "Vers " + HeureJeu.Ecrire((float)(v.depannage % 24d)), icone: "e8b8", couleur: ThemeTelephone.Hexa(0xA0622B));
        else
        {
            p.Paragraphe($"Emmenée et réparée au garage le plus proche, en {MesVoitures.DureeDuDepannage:0} heures.", 24, ThemeTelephone.TexteDoux);
            p.Bouton($"Appeler, {Portefeuille.Court(MesVoitures.Prix(v))}", () =>
            {
                bool solde = Portefeuille.Compte >= MesVoitures.Prix(v);
                if (Telephone.Barres == 0) phrase = "Pas de réseau.";
                else if (MesVoitures.Depanner(v, out phrase) && !solde) phrase = "Compte vide : une facture vous attend.";
                Redessiner();
            }, false, icone: "e8b8", maintien: 0.8f);
        }

        p.Section("Radio au démarrage");
        var stations = CatalogueRadio.ParDefaut.Stations;
        var noms = new string[stations.Count + 1];
        noms[0] = "Comme je l'ai laissée";
        for (int i = 0; i < stations.Count; i++) noms[i + 1] = stations[i].Nom;
        p.Choix("Station", noms, v.station + 1, n => { v.station = n - 1; Redessiner(); });
        if (v.station >= 0) p.Curseur("Volume", v.volume, 0, EmetteurRadio.CranMaximum, 1, n => { v.volume = n; Redessiner(); });
        p.Espace(8f);
        p.Bouton("Changer son nom", () => { saisie = v.nom; Aller(Renommer); }, false, icone: "e3c9");
    }

    private static string Quand(double quand)
    {
        int j = HeureJeu.Jour - (int)Math.Floor(quand / 24d);
        string a = " à " + HeureJeu.Ecrire((float)(quand % 24d));
        return j == 0 ? "aujourd'hui" + a : j == 1 ? "hier" + a : $"il y a {j} jours";
    }

    // ------------------------------------------------------------------
    // Le clavier : des touches à l'écran, au doigt ou aux flèches
    // ------------------------------------------------------------------

    private static readonly string[] rangs = { "1234567890", "AZERTYUIOP", "QSDFGHJKLM", "WXCVBN'-" };

    private void Renommer(PageTelephone p)
    {
        p.Titre("Son nom");
        var c = p.Carte(96f);
        PageTelephone.Ecrire(c, saisie == "" ? "…" : saisie, 24f, 0f, p.LargeurUtile - 48f, 96f, 38, saisie == "" ? ThemeTelephone.TexteDoux : ThemeTelephone.Texte, 2, TextAnchor.MiddleLeft).name = "Nom saisi";
        p.Espace(20f);
        const float E = 6f;
        float l = (p.LargeurUtile - E * 9f) / 10f, h = 70f;
        foreach (string rang in rangs)
        {
            float x = PageTelephone.Marge + (p.LargeurUtile - rang.Length * (l + E) + E) * 0.5f;
            foreach (char lettre in rang) { char k = lettre; Touche(p, k.ToString(), x, l, h, () => Taper(k)); x += l + E; }
            p.Y += h + E + 2f;
        }
        float m = (p.LargeurUtile - E) * 0.5f;
        Touche(p, "Espace", PageTelephone.Marge, m, h, () => Taper(' '));
        Touche(p, "Effacer", PageTelephone.Marge + m + E, m, h, () => { if (saisie.Length > 0) saisie = saisie.Substring(0, saisie.Length - 1); Redessiner(); });
        p.Y += h + 26f;
        p.Bouton("Garder ce nom", () => { if (saisie.Trim() == "") return; MesVoitures.Renommer(ouverte, saisie); Revenir(); });
    }

    private static void Touche(PageTelephone p, string texte, float x, float l, float h, Action taper)
    {
        var z = PageTelephone.Forme(p.Contenu, x, p.Y, l, h, ThemeTelephone.Carte, ThemeTelephone.Arrondi(14), "Touche " + texte).rectTransform;
        PageTelephone.Ecrire(z, texte, 0f, 0f, l, h, texte.Length > 1 ? 26 : 32, ThemeTelephone.Texte, 2, TextAnchor.MiddleCenter, fixe: true);
        p.Toucher(z, taper, 14);
    }

    // Majuscule au début d'un mot, minuscule ensuite
    private void Taper(char k)
    {
        if (saisie.Length >= NomMaximum) return;
        bool debut = saisie.Length == 0 || saisie[saisie.Length - 1] is ' ' or '-';
        saisie += debut ? k : char.ToLowerInvariant(k);
        Redessiner();
    }
}
