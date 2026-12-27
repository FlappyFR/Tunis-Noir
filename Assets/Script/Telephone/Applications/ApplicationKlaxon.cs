using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Klaxon : « Le feu passe au vert. Klaxonne avant la voiture de derrière. » (docs/TELEPHONE.md, partie 11). Les règles sont dans JeuKlaxon.</summary>
public sealed class ApplicationKlaxon : ApplicationTelephone
{
    [Serializable] public class Record { public string cle = ""; public int score; public double revanche = -1d; }
    [Serializable] private class Donnees { public int record; public bool roi; public List<Record> contacts = new List<Record>(); }

    private const string Cle = "klaxon";
    private Donnees d = new Donnees();
    private JeuKlaxon jeu;
    private bool nouveau;
    private float verifier;

    public JeuKlaxon Jeu => jeu;
    public int MonRecord => d.record;
    public IReadOnlyList<Record> Contacts { get { Choisir(); return d.contacts; } }

    protected override void Installee() { EtatTelephone.AvantDEnregistrer += Ecrire; EtatTelephone.Charge += Relire; Relire(); }
    public override void Retirer() { EtatTelephone.AvantDEnregistrer -= Ecrire; EtatTelephone.Charge -= Relire; }
    private void Ecrire() => EtatTelephone.Actuel.Ecrire(Cle, d);
    private void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>(Cle); jeu = null; }

    // Trois contacts y jouent aussi, chacun avec son record
    private void Choisir()
    {
        if (d.contacts.Count > 0) return;
        foreach (var c in Repertoire.Connus.Where(c => !c.Groupe && !c.secours).Take(3)) d.contacts.Add(new Record { cle = c.cle, score = 5 + Hasard.Entier("klaxon" + c.cle, 8, 1) });
    }

    private static double Maintenant => Time.realtimeSinceStartupAsDouble;
    private bool Bruyant => EtatTelephone.Actuel.reglages.mode == 0;
    private void Son(AudioClip clip, float force)
    {
        if (!Bruyant || clip == null) return;
        Telephone.HautParleur.Jouer(clip, force);
        Telephone.HautParleur.SeFaireEntendre(5f);
    }

    private void Jouer()
    {
        jeu = new JeuKlaxon(Environment.TickCount);
        var R = ReglagesTelephone.ParDefaut;
        jeu.Change += e =>
        {
            tuut = e == JeuKlaxon.Etape.Gagne ? 1f : 0f;
            if (e is JeuKlaxon.Etape.Gagne or JeuKlaxon.Etape.TropTot) Son(R.klaxon, 0.8f);
            else if (e == JeuKlaxon.Etape.TropTard) Son(R.klaxonDerriere, 0.9f);
            else if (e == JeuKlaxon.Etape.Fini) Finir();
        };
        jeu.PiegeTendu += p => { if (p == JeuKlaxon.Piege.KlaxonAuLoin) Son(R.klaxonAuLoin, 0.7f); else if (p == JeuKlaxon.Piege.KlaxonDevant) Son(R.klaxonDevant, 0.8f); };
        jeu.Commencer(Maintenant);
        RevenirAuDebut();
        Aller(Partie);
    }

    private void Finir()
    {
        Choisir();
        int score = jeu.Manches;
        nouveau = score > d.record;
        d.roi |= jeu.Roi;
        int avant = d.record;
        d.record = Mathf.Max(d.record, score);
        // Ceux qu'il vient de dépasser le prennent mal
        foreach (var r in d.contacts)
        {
            if (r.score >= score || r.score < avant) continue;
            var c = Repertoire.Trouver(r.cle);
            if (c == null) continue;
            string[] mots = { "Coup de chance.", "Tu triches.", "Mon pouce avait froid." };
            Messagerie.Dire(c, $"{score} au Klaxon ? " + mots[Hasard.Entier("vexe" + r.cle, mots.Length, score)], 1f);
            if (Hasard.De("revanche" + r.cle, score) < 0.5f) r.revanche = HeureJeu.Total + 3d + 17d * Hasard.De("quand" + r.cle, score);
        }
        RevenirAuDebut();
        Redessiner();
    }

    public override void Vivre(float dt)
    {
        if (jeu != null && jeu.Actuelle != JeuKlaxon.Etape.Fini)
        {
            // Rangé, verrouillé, ou en roulant : pause
            bool joue = EstOuverte && (Telephone.Pret || Telephone.AuVolant.ToucheEnAttente) && Telephone.Ouvert && !Telephone.Verrouille && !Telephone.AttendLArret(this) && Page != null && Page.Declencheur != null;
            jeu.Pause(!joue, Maintenant);
            if (joue) jeu.Avancer(Maintenant, Telephone.AuVolant.ToucheEnAttente);
        }
        // Un contact améliore son score
        if ((verifier -= dt) > 0f) return;
        verifier = 2f;
        foreach (var r in d.contacts)
        {
            if (r.revanche < 0d || HeureJeu.Total < r.revanche) continue;
            r.revanche = -1d;
            r.score = Mathf.Max(r.score, d.record) + 1 + Hasard.Entier("mieux" + r.cle, 2, d.record);
            if (Repertoire.Trouver(r.cle) is { } c) Messagerie.Dire(c, $"{r.score} au Klaxon. À toi.", 0.5f);
        }
    }

    private void Klaxonner() { if (jeu != null && !jeu.EnPause) jeu.Klaxonner(Telephone.MomentDeLAppui); }

    protected override bool SurRetour() { if (Page == null || Page.Declencheur == null) return false; jeu = null; return Revenir(); }

    // ------------------------------------------------------------------
    // Pages
    // ------------------------------------------------------------------

    protected override void Accueil(PageTelephone p)
    {
        Choisir();
        bool fini = jeu != null && jeu.Actuelle == JeuKlaxon.Etape.Fini;
        p.Titre("Klaxon");
        if (!fini) p.Paragraphe("Le feu passe au vert. Klaxonne avant la voiture de derrière.", 28, ThemeTelephone.TexteDoux);
        if (fini)
        {
            var c = p.Carte(230f, ThemeTelephone.Hexa(0xC23B2C));
            PageTelephone.Ecrire(c, jeu.Manches.ToString(), 0f, 18f, p.LargeurUtile, 130f, 118, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
            PageTelephone.Ecrire(c, jeu.Roi ? "Roi du rond-point" : nouveau ? "Nouveau record" : "Le feu est repassé au rouge", 0f, 154f, p.LargeurUtile, 50f, 30, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        }
        p.Espace(6f);
        p.Bouton(fini ? "Rejouer" : "Jouer", Jouer, icone: "ef49", couleur: fini ? null : ThemeTelephone.Hexa(0xC23B2C));
        p.Section("Records");
        var tous = d.contacts.Select(r => (nom: Repertoire.Trouver(r.cle)?.nom, r.score, moi: false, c: Repertoire.Trouver(r.cle))).Where(r => r.nom != null).ToList();
        tous.Add(("Vous", d.record, true, null));
        foreach (var r in tous.OrderByDescending(r => r.score).ThenBy(r => r.moi))
            p.Ligne(r.nom, r.moi && d.roi ? "Roi du rond-point" : null, r.score.ToString(), icone: r.moi ? "ef49" : "e7fd", couleur: r.moi ? ThemeTelephone.Hexa(0xC23B2C) : r.c.couleur, gras: r.moi);
    }

    // ------------------------------------------------------------------
    // La rue
    // ------------------------------------------------------------------

    private float tuut;
    private static readonly Color Mur = ThemeTelephone.Hexa(0xF4EFE2), Volet = ThemeTelephone.Hexa(0x2C6FB3), Encre = ThemeTelephone.Hexa(0x1D2027), Route = ThemeTelephone.Hexa(0x4A4B52);

    private static RectTransform F(Transform parent, float x, float y, float l, float h, Color c, int rayon = 0, string nom = "Forme") =>
        PageTelephone.Forme(parent, x, y, l, h, c, rayon > 0 ? ThemeTelephone.Arrondi(rayon) : null, nom).rectTransform;

    private void Partie(PageTelephone p)
    {
        p.Transparente = true;
        const float L = PageTelephone.L, H = PageTelephone.H;
        var rue = PageTelephone.Zone(p.Contenu, 0f, 0f, L, H, "Rue");
        F(rue, -20f, -20f, L + 40f, 640f, ThemeTelephone.Hexa(0xF3B562));
        F(rue, 350f, 150f, 120f, 120f, ThemeTelephone.Hexa(0xFBE3A8), 58); // le soleil
        // Des maisons blanches aux volets bleus
        float[] hauteurs = { 250f, 330f, 210f, 290f };
        for (int i = 0; i < 4; i++)
        {
            float x = -10f + i * 142f, y = 600f - hauteurs[i];
            var m = F(rue, x, y, 140f, hauteurs[i], Color.Lerp(Mur, ThemeTelephone.Hexa(0xE3D3B4), i % 2 * 0.6f));
            F(m, 22f, 40f, 34f, 52f, Volet, 6); F(m, 82f, 40f, 34f, 52f, Volet, 6);
            F(m, 48f, hauteurs[i] - 84f, 44f, 84f, Volet, 10);
        }
        F(rue, -20f, 600f, L + 40f, 40f, ThemeTelephone.Hexa(0xBBB3A2));
        F(rue, -20f, 640f, L + 40f, H - 600f, Route);
        for (int i = 0; i < 4; i++) F(rue, L * 0.5f - 7f, 670f + i * 120f, 14f, 60f, new Color(1f, 1f, 1f, 0.75f), 4);

        // Le feu
        F(rue, 446f, 330f, 14f, 300f, Encre);
        var boite = F(rue, 412f, 180f, 82f, 212f, Encre, 22, "Feu");
        var rouge = F(boite, 14f, 12f, 54f, 54f, Color.red, 26).GetComponent<Image>();
        var orange = F(boite, 14f, 79f, 54f, 54f, Color.yellow, 26).GetComponent<Image>();
        var vert = F(boite, 14f, 146f, 54f, 54f, Color.green, 26).GetComponent<Image>();

        // Le vendeur en vert et le chat
        var vendeur = PageTelephone.Zone(rue, -160f, 214f, 120f, 420f, "Vendeur");
        F(vendeur, 38f, 0f, 46f, 52f, ThemeTelephone.Hexa(0xB98058), 22); F(vendeur, 34f, -8f, 54f, 24f, ThemeTelephone.Hexa(0x8C2F2A), 10);
        F(vendeur, 14f, 54f, 94f, 160f, ThemeTelephone.Hexa(0x2FBF55), 26); F(vendeur, 26f, 206f, 32f, 190f, ThemeTelephone.Hexa(0x33415E), 10); F(vendeur, 64f, 206f, 32f, 190f, ThemeTelephone.Hexa(0x2B3750), 10);
        F(vendeur, 60f, 120f, 78f, 40f, ThemeTelephone.Hexa(0xC58A3E), 8);

        // La voiture de devant, vue de derrière
        var voiture = PageTelephone.Zone(rue, 105f, 560f, 330f, 250f, "Voiture");
        F(voiture, 24f, 224f, 56f, 40f, Encre, 10); F(voiture, 250f, 224f, 56f, 40f, Encre, 10);
        var tete = PageTelephone.Zone(voiture, 10f, 40f, 60f, 80f, "Conducteur");
        F(tete, 0f, 14f, 50f, 54f, ThemeTelephone.Hexa(0xC48F68), 24); F(tete, 0f, 6f, 50f, 22f, Encre, 10); F(tete, 6f, 48f, 26f, 8f, Encre, 3);
        F(voiture, 48f, 0f, 234f, 130f, ThemeTelephone.Hexa(0xE8C32E), 40);
        F(voiture, 72f, 20f, 186f, 82f, ThemeTelephone.Hexa(0x2B3A4A), 24);
        F(voiture, 10f, 92f, 310f, 138f, ThemeTelephone.Hexa(0xF2CE3B), 34);
        F(voiture, 0f, 196f, 330f, 42f, ThemeTelephone.Hexa(0x3A3C44), 16);
        var stopG = F(voiture, 24f, 116f, 56f, 42f, Color.red, 12).GetComponent<Image>();
        var stopD = F(voiture, 250f, 116f, 56f, 42f, Color.red, 12).GetComponent<Image>();
        var plaque = F(voiture, 110f, 150f, 110f, 36f, Encre, 6);
        PageTelephone.Ecrire(plaque, "17 TUN 42", 0f, 0f, 110f, 36f, 20, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        var bulle = F(voiture, -92f, -66f, 196f, 62f, Color.white, 28, "Bulle");
        PageTelephone.Ecrire(bulle, "Ya wldi !", 0f, 0f, 196f, 60f, 32, Encre, 3, TextAnchor.MiddleCenter, fixe: true);

        var chat = PageTelephone.Zone(rue, -160f, 800f, 130f, 80f, "Chat");
        F(chat, 20f, 24f, 78f, 34f, ThemeTelephone.Hexa(0xD98A3D), 16); F(chat, 84f, 6f, 40f, 38f, ThemeTelephone.Hexa(0xD98A3D), 18); F(chat, 88f, 0f, 12f, 16f, ThemeTelephone.Hexa(0xD98A3D), 3); F(chat, 110f, 0f, 12f, 16f, ThemeTelephone.Hexa(0xD98A3D), 3);
        F(chat, 14f, -6f, 12f, 44f, ThemeTelephone.Hexa(0xB96F2A), 6); F(chat, 30f, 50f, 10f, 28f, ThemeTelephone.Hexa(0xB96F2A), 4); F(chat, 78f, 50f, 10f, 28f, ThemeTelephone.Hexa(0xB96F2A), 4);

        var annonce = PageTelephone.Ecrire(rue, "", 6f, 158f, 400f, 100f, 74, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
        annonce.gameObject.AddComponent<Outline>().effectColor = Encre;
        var dessous = PageTelephone.Ecrire(rue, "", 6f, 246f, 400f, 44f, 29, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
        dessous.gameObject.AddComponent<Outline>().effectColor = Encre;

        // Le score, les vies, et le seul bouton
        var haut = F(rue, 24f, 66f, L - 48f, 62f, new Color(0.11f, 0.13f, 0.16f, 0.82f), 30);
        var score = PageTelephone.Ecrire(haut, "0", 26f, 0f, 200f, 62f, 36, Color.white, 3, TextAnchor.MiddleLeft, fixe: true);
        var coeurs = new Text[JeuKlaxon.ViesDeDepart];
        for (int i = 0; i < coeurs.Length; i++) coeurs[i] = PageTelephone.Icone(haut, "e87d", L - 48f - 60f - i * 46f, 8f, 46f, 36, Color.white);
        var bouton = F(rue, L * 0.5f - 115f, 880f, 230f, 230f, ThemeTelephone.Hexa(0x8E2219), 112, "Klaxon");
        var dessus = F(bouton, 12f, 6f, 206f, 206f, ThemeTelephone.Hexa(0xD8402F), 100);
        PageTelephone.Icone(dessus, "ef49", 0f, 0f, 206f, 104, Color.white);
        // Tout l'écran klaxonne : le doigt n'a pas à viser
        p.Toucher(PageTelephone.Zone(p.Contenu, 0f, 0f, L, H, "Tout l'écran"), Klaxonner, 1);
        p.Declencheur = Klaxonner;

        Vector2 A(RectTransform r) => r.anchoredPosition;
        Vector2 placeRue = A(rue), placeVoiture = A(voiture), placeTete = A(tete), placeVendeur = A(vendeur), placeChat = A(chat), placeDessus = A(dessus);
        p.ChaqueImage = dt =>
        {
            if (jeu == null) return;
            double t = Maintenant;
            float e = (float)(t - jeu.Depuis), v = jeu.PiegeDepuis < 0d ? 2f : (float)((t - jeu.PiegeDepuis) / JeuKlaxon.Duree(jeu.PiegeActuel));
            var etape = jeu.Actuelle;
            bool auVert = etape is JeuKlaxon.Etape.Vert or JeuKlaxon.Etape.Gagne or JeuKlaxon.Etape.TropTard;
            bool clignote = jeu.PiegeActuel == JeuKlaxon.Piege.Clignote && v < 1f && Mathf.Repeat(v * 3f, 1f) < 0.5f;
            rouge.color = !auVert && !clignote ? ThemeTelephone.Hexa(0xFF3B2F) : ThemeTelephone.Hexa(0x4A1713);
            orange.color = clignote ? ThemeTelephone.Hexa(0xFFB52E) : ThemeTelephone.Hexa(0x4D3A12);
            vert.color = auVert ? ThemeTelephone.Hexa(0x35E06A) : ThemeTelephone.Hexa(0x12401F);
            stopG.color = stopD.color = etape is JeuKlaxon.Etape.Rouge or JeuKlaxon.Etape.TropTot or JeuKlaxon.Etape.Vert ? ThemeTelephone.Hexa(0xFF4A3C) : ThemeTelephone.Hexa(0x9C2A22);
            // La voiture bondit et s'éloigne, ou revient pour la manche suivante
            float loin = etape == JeuKlaxon.Etape.Gagne ? Mathf.Pow(Mathf.Clamp01(e / 0.7f), 1.6f) : etape == JeuKlaxon.Etape.TropTard ? Mathf.Pow(Mathf.Clamp01((e - 0.35f) / 0.8f), 1.6f) : 0f;
            float arrive = etape == JeuKlaxon.Etape.Rouge ? Mathf.Clamp01(1f - e / 0.35f) : 0f, saut = etape == JeuKlaxon.Etape.Gagne ? Mathf.Abs(Mathf.Sin(e * 16f)) * 16f * (1f - loin) : jeu.PiegeActuel == JeuKlaxon.Piege.KlaxonDevant && v < 1f ? Mathf.Abs(Mathf.Sin(v * 9f)) * 8f : 0f;
            voiture.localScale = Vector3.one * (1f - 0.72f * loin);
            voiture.anchoredPosition = placeVoiture + new Vector2(330f * 0.36f * loin, 62f * loin + saut - arrive * arrive * 420f);
            // Le conducteur sort la tête et râle
            float sort = etape == JeuKlaxon.Etape.TropTot ? Mathf.Clamp01(e / 0.15f) * Mathf.Clamp01((1.35f - e) / 0.2f) : 0f;
            tete.anchoredPosition = placeTete + new Vector2(-58f * sort, Mathf.Sin(e * 22f) * 4f * sort);
            tete.gameObject.SetActive(sort > 0f);
            bulle.gameObject.SetActive(sort > 0.9f);
            vendeur.gameObject.SetActive(jeu.PiegeActuel == JeuKlaxon.Piege.Vendeur && v < 1f);
            vendeur.anchoredPosition = placeVendeur + new Vector2(v * (L + 300f), -Mathf.Abs(Mathf.Sin(v * 14f)) * 10f);
            chat.gameObject.SetActive(jeu.PiegeActuel == JeuKlaxon.Piege.Chat && v < 1f);
            chat.anchoredPosition = placeChat + new Vector2(v * (L + 300f), -Mathf.Abs(Mathf.Sin(v * 26f)) * 6f);
            string gros = etape switch { JeuKlaxon.Etape.Gagne => "Tuuut !", JeuKlaxon.Etape.TropTot => "Trop tôt", JeuKlaxon.Etape.TropTard => "TUUUUT !", _ => "" };
            string petit = etape switch { JeuKlaxon.Etape.Gagne => jeu.Parfait ? "Roi du rond-point" : $"{jeu.Reaction * 1000d:0} ms", JeuKlaxon.Etape.TropTard => "Celui de derrière a gagné", _ => "" };
            if (annonce.text != gros) annonce.text = gros;
            if (dessous.text != petit) dessous.text = petit;
            string s = jeu.Manches.ToString();
            if (score.text != s) score.text = s;
            for (int i = 0; i < coeurs.Length; i++) coeurs[i].color = i < jeu.Vies ? ThemeTelephone.Hexa(0xFF5B4D) : new Color(1f, 1f, 1f, 0.18f);
            dessus.anchoredPosition = placeDessus + new Vector2(0f, Telephone.Appuie ? -14f : 0f);
            tuut = Mathf.MoveTowards(tuut, 0f, dt / 0.35f);
            float tremble = jeu.Parfait ? tuut * 16f : 0f;
            rue.anchoredPosition = placeRue + new Vector2(Mathf.Sin((float)(t * 71d % 6.283d)), Mathf.Cos((float)(t * 93d % 6.283d))) * tremble;
        };
    }
}
