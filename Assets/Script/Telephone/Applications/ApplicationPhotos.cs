using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Photos : le viseur, la galerie, et la comparaison avant / après (docs/TELEPHONE.md, partie 5). L'appareil est AppareilPhoto, l'album AlbumPhotos.</summary>
public sealed class ApplicationPhotos : ApplicationTelephone
{
    private const int ParPage = 24;
    private AppareilPhoto A => Telephone.Appareil;
    private bool auViseur;       // la page du dessus est le viseur
    private string pour;         // clé du contact à qui on choisit une photo, ou null
    private int montrees = ParPage;
    private float ecran, eclat, coupe = 0.5f, loupe = 1f;
    private Vector2 centre = new Vector2(0.5f, 0.5f);
    private Text rebours, zoom;

    protected override void Installee() { AlbumPhotos.Change += Bouger; A.Prise += Prise; }
    public override void Retirer() { AlbumPhotos.Change -= Bouger; A.Prise -= Prise; A.Regler(false); }
    private void Bouger() { if (EstOuverte) Redessiner(); }
    private void Prise(PhotoPrise p) => eclat = 1f;
    protected override void Ferme() { pour = null; auViseur = false; A.Regler(false); }
    public override void Pause(bool enPause) { if (enPause) A.Regler(false); }
    protected override bool SurRetour() { if (pour == null) return false; string c = pour; pour = null; Telephone.Partager("messages", new PartageTelephone { sorte = "contact", texte = c }); return true; }

    public override void Vivre(float dt)
    {
        bool oui = EstOuverte && auViseur && Page != null && Page.Racine != null && Telephone.Ouvert && !Telephone.Verrouille && Telephone.Main.Actuelle == TelephoneEnMain.Etape.EnMain;
        if (oui != A.Actif) A.Regler(oui);
        eclat = Mathf.MoveTowards(eclat, 0f, dt / 0.18f);
    }

    /// <summary>« choisir » : le joueur choisit une photo pour ce contact (texte = sa clé).</summary>
    public override bool Partager(PartageTelephone partage)
    {
        if (partage == null || partage.sorte != "choisir" || AlbumPhotos.Toutes.Count == 0) return false;
        Telephone.Ouvrir(this);
        RevenirAuDebut();
        pour = partage.texte;
        Aller(Galerie);
        return true;
    }

    // ------------------------------------------------------------------
    // Le viseur
    // ------------------------------------------------------------------

    protected override void Accueil(PageTelephone p)
    {
        auViseur = true;
        const float Haut = 150f, H = 720f;
        PageTelephone.Forme(p.Contenu, 0f, 0f, PageTelephone.L, PageTelephone.H, Color.black);
        var image = PageTelephone.Photo(p.Contenu, 0f, Haut, PageTelephone.L, H, null, "Viseur");
        image.color = Color.black;
        var blanc = PageTelephone.Forme(p.Contenu, 0f, Haut, PageTelephone.L, H, Color.clear, null, "Obturateur");
        rebours = PageTelephone.Ecrire(p.Contenu, "", 0f, Haut, PageTelephone.L, H, 190, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);

        // Le déclencheur en premier : c'est lui qui est choisi en ouvrant
        float y = 960f;
        PageTelephone.Forme(p.Contenu, 205f, y, 130f, 130f, Color.white, ThemeTelephone.Cadre(62));
        var bouton = PageTelephone.Forme(p.Contenu, 217f, y + 12f, 106f, 106f, Color.white, ThemeTelephone.Arrondi(52), "Déclencheur");
        p.Toucher(bouton.rectTransform, Declencher, 60);

        var derniere = AlbumPhotos.Toutes.Count > 0 ? AlbumPhotos.Toutes[AlbumPhotos.Toutes.Count - 1] : null;
        var coin = PageTelephone.Forme(p.Contenu, 42f, y + 15f, 100f, 100f, new Color(0.16f, 0.17f, 0.19f), ThemeTelephone.Arrondi(24), "Galerie");
        coin.gameObject.AddComponent<Mask>();
        if (derniere != null) PageTelephone.Photo(coin.transform, 0f, 0f, 100f, 100f, AlbumPhotos.Image(derniere.nom, true));
        else PageTelephone.Icone(coin.transform, "e413", 0f, 0f, 100f, 44, Color.white);
        p.Toucher(coin.rectTransform, () => { montrees = ParPage; Aller(Galerie); }, 26);

        p.Toucher(Rond(p, 398f, y + 15f, 100f, "e41e", false), () => { A.Retourner(); Redessiner(); }, 50);
        p.Toucher(Rond(p, 130f, 74f, 64f, A.Flash ? "e3e7" : "e3e6", A.Flash), () => { A.Flash = !A.Flash; Redessiner(); }, 32);
        p.Toucher(Rond(p, 346f, 74f, 64f, "e425", A.Retardateur), () => { A.Retardateur = !A.Retardateur; Redessiner(); }, 32);
        var pastille = PageTelephone.Forme(p.Contenu, 225f, Haut + H - 72f, 90f, 52f, new Color(0f, 0f, 0f, 0.55f), ThemeTelephone.Arrondi(25), "Zoom");
        zoom = PageTelephone.Ecrire(pastille.transform, "", 0f, 0f, 90f, 50f, 23, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        p.Toucher(pastille.rectTransform, () => A.Zoomer(A.Zoom < 1.9f ? Vers(2f) : A.Zoom < 3.9f ? Vers(4f) : Vers(1f)), 26, sens => A.Zoomer(sens));

        p.Declencheur = Declencher;
        p.Molette = crans => A.Zoomer(crans);
        p.ChaqueImage = dt =>
        {
            if (image.texture != A.Viseur) (image.texture, image.color) = (A.Viseur, A.Viseur != null ? Color.white : Color.black);
            blanc.color = new Color(0f, 0f, 0f, eclat);
            string r = A.Rebours > 0f ? Mathf.CeilToInt(A.Rebours).ToString() : "";
            if (rebours.text != r) rebours.text = r;
            string z = A.Zoom.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + "×";
            if (zoom.text != z) zoom.text = z;
        };
    }

    private float Vers(float zoom) => Mathf.Log(zoom / A.Zoom) / Mathf.Log(1.25f);

    private static RectTransform Rond(PageTelephone p, float x, float y, float cote, string icone, bool actif)
    {
        var r = PageTelephone.Forme(p.Contenu, x, y, cote, cote, actif ? new Color(1f, 0.82f, 0.25f) : new Color(0.16f, 0.17f, 0.19f), ThemeTelephone.Arrondi(Mathf.RoundToInt(cote * 0.49f)), "Rond");
        PageTelephone.Icone(r.transform, icone, 0f, 0f, cote, Mathf.RoundToInt(cote * 0.5f), actif ? Color.black : Color.white);
        return r.rectTransform;
    }

    private void Declencher()
    {
        if (AlbumPhotos.Pleine) { Aller(Plein); return; }
        A.Declencher();
    }

    private void Plein(PageTelephone p)
    {
        auViseur = false;
        p.Titre("Album plein", $"{AlbumPhotos.Maximum} photos au maximum");
        p.Paragraphe("Les plus anciennes :");
        var vieilles = AlbumPhotos.Toutes.Take(9).ToList();
        p.Vignettes(vieilles.Count, 3, 4f / 3f, i => AlbumPhotos.Image(vieilles[i].nom, true), i => Aller(q => Photo(q, vieilles[i].nom)));
        p.Bouton("Supprimer ces neuf photos", () => { foreach (var v in vieilles) AlbumPhotos.Supprimer(v.nom); AuViseur(); }, true, ThemeTelephone.Danger, "e872", 0.8f);
        p.Bouton("Garder", AuViseur, false);
    }

    private void AuViseur() { RevenirAuDebut(); auViseur = true; }

    // ------------------------------------------------------------------
    // La galerie
    // ------------------------------------------------------------------

    private void Galerie(PageTelephone p)
    {
        auViseur = false;
        var toutes = AlbumPhotos.Toutes;
        p.Titre(pour == null ? "Photos" : "Choisir une photo", pour == null ? toutes.Count + (toutes.Count > 1 ? " photos" : " photo") : Repertoire.Trouver(pour)?.nom);
        if (toutes.Count == 0) { p.Vide("e412", "Aucune photo."); return; }
        int n = Mathf.Min(montrees, toutes.Count);
        string Nom(int i) => toutes[toutes.Count - 1 - i].nom;
        p.Vignettes(n, 3, 4f / 3f, i => AlbumPhotos.Image(Nom(i), true), i => Choisir(Nom(i)));
        if (n < toutes.Count) p.Bouton("Plus anciennes", () => { montrees += ParPage; Redessiner(); }, false);
    }

    private void Choisir(string nom)
    {
        if (pour == null) { (loupe, centre) = (1f, new Vector2(0.5f, 0.5f)); Aller(q => Photo(q, nom)); return; }
        string c = pour;
        pour = null;
        Telephone.Partager("messages", new PartageTelephone { sorte = "photo", fichier = nom, texte = c });
    }

    private void Photo(PageTelephone p, string nom)
    {
        auViseur = false;
        var f = AlbumPhotos.Trouver(nom);
        if (f == null) { p.Titre("Photo"); p.Vide("e412", "Cette photo n'existe plus."); return; }
        // L'image. Toucher : elle grossit là où est le doigt, puis elle le suit
        const float H = PageTelephone.L * 4f / 3f;
        var cadre = PageTelephone.Zone(p.Contenu, 0f, PageTelephone.HautDePage, PageTelephone.L, H, "Cadre");
        cadre.gameObject.AddComponent<RectMask2D>();
        var image = PageTelephone.Photo(cadre, 0f, 0f, PageTelephone.L, H, AlbumPhotos.Image(nom));
        p.Toucher(cadre, () => { loupe = loupe < 1.5f ? 2f : loupe < 3f ? 4f : 1f; }, 8);
        p.ChaqueImage = dt =>
        {
            if (Telephone.Ecran.ALaSouris) { var e = Telephone.Ecran.EndroitDans(cadre); if (e.y > 0f && e.y < H) centre = Vector2.Lerp(centre, new Vector2(e.x / PageTelephone.L, 1f - e.y / H), 1f - Mathf.Exp(-dt / 0.08f)); }
            else centre = new Vector2(0.5f, 0.6f);
            float t = 1f / loupe;
            image.uvRect = new Rect(Mathf.Clamp01(centre.x) * (1f - t), Mathf.Clamp01(centre.y) * (1f - t), t, t);
        };
        p.Y = PageTelephone.HautDePage + H + 14f;
        p.Paragraphe($"{(f.quartier is "" or "la ville" ? "En ville" : char.ToUpper(f.quartier[0]) + f.quartier.Substring(1))}, {Calendrier.Relatif(f.quand)}", 27, null, 2);
        string quoi = Contenu(f);
        if (quoi != "") p.Paragraphe(quoi, 23, ThemeTelephone.TexteDoux);
        if (f.avant != "" && AlbumPhotos.Trouver(f.avant) != null) p.Bouton("Comparer avant et après", () => { coupe = 0.5f; Aller(q => Comparer(q, f)); }, true, icone: "e3b9");
        p.Bouton("Envoyer", () => Telephone.Partager("messages", new PartageTelephone { sorte = "photo", fichier = nom }), false, icone: "e163");
        p.Section("En fond d'écran");
        var r = EtatTelephone.Actuel.reglages;
        p.Rangee(("Accueil", () => { r.fondAccueil = "photo:" + nom; Telephone.ReglagesChanges(); }, r.fondAccueil == "photo:" + nom), ("Verrouillage", () => { r.fondVerrou = "photo:" + nom; Telephone.ReglagesChanges(); }, r.fondVerrou == "photo:" + nom));
        p.Espace(6f);
        p.Bouton("Supprimer", () => { Revenir(); AlbumPhotos.Supprimer(nom); }, true, ThemeTelephone.Danger, "e872", 0.6f);
    }

    /// <summary>Qui et quoi, en une ligne.</summary>
    private static string Contenu(PhotoPrise f)
    {
        var connus = f.personnes.Where(x => x != "moi").Select(x => Repertoire.Trouver(x)?.nom).Where(x => x != null).ToList();
        int autres = f.personnes.Count(x => x != "moi") - connus.Count;
        if (f.selfie) connus.Insert(0, "Selfie");
        if (autres > 0) connus.Add(autres == 1 ? "1 personne" : autres + " personnes");
        if (f.vehicules.Count > 0) connus.Add(f.vehicules.Count == 1 ? "1 véhicule" : f.vehicules.Count + " véhicules");
        return string.Join(", ", connus);
    }

    private void Comparer(PageTelephone p, PhotoPrise f)
    {
        auViseur = false;
        var avant = AlbumPhotos.Trouver(f.avant);
        p.Titre("Avant et après");
        if (avant == null) { p.Vide("e412", "L'ancienne photo n'existe plus."); return; }
        float l = p.LargeurUtile, h = l * 4f / 3f, y = p.Y;
        // Les deux images l'une sur l'autre : le trait se déplace
        PageTelephone.Photo(p.Contenu, PageTelephone.Marge, y, l, h, AlbumPhotos.Image(avant.nom));
        var apres = PageTelephone.Photo(p.Contenu, PageTelephone.Marge + l * coupe, y, l * (1f - coupe), h, AlbumPhotos.Image(f.nom));
        apres.uvRect = new Rect(coupe, 0f, 1f - coupe, 1f);
        PageTelephone.Forme(p.Contenu, PageTelephone.Marge + l * coupe - 2f, y, 4f, h, Color.white);
        p.Y = y + h + 12f;
        PageTelephone.Ecrire(p.Contenu, "Avant, " + Calendrier.Relatif(avant.quand), PageTelephone.Marge, p.Y, l * 0.5f, 32f, 23, ThemeTelephone.TexteDoux);
        PageTelephone.Ecrire(p.Contenu, "Après, " + Calendrier.Relatif(f.quand), PageTelephone.Marge + l * 0.5f, p.Y, l * 0.5f, 32f, 23, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperRight);
        p.Y += 46f;
        p.Curseur("Comparer", Mathf.RoundToInt(coupe * 100f), 0, 100, 10, v => { coupe = v * 0.01f; Redessiner(); }, " %");
    }
}
