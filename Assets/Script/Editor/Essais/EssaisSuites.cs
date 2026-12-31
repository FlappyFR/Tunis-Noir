using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Les conséquences de la météo (docs/METEO.md, partie 7) : lendemains, boutique inondée, prix, réseau, souvenirs, visite officielle.</summary>
public static class EssaisSuites
{
    private const string G = "Suites", Q = Quartier.Ailleurs;
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static readonly List<Consequence> recues = new List<Consequence>();
    private static void Noter(Consequence c) => recues.Add(c);
    private static void Finir()
    {
        Time.captureDeltaTime = 1f / 60f;
        ConsequencesMeteo.ConsequenceMeteo -= Noter;
        foreach (var t in Object.FindObjectsByType<QuartierDEssai>(FindObjectsInactive.Include)) Object.DestroyImmediate(t.gameObject);
        ReseauElectrique.Retablir(Q); ReseauElectrique.Retablir("l'avenue d'essai");
        GensDEssai.Vider(); EssaisPluie.Rendre();
    }
    private class QuartierDEssai : MonoBehaviour { }

    /// <summary>Un temps entre deux heures d'un jour, du soleil avant et après.</summary>
    private static async Awaitable Jour(Banc b, Ciel c, float debut, float duree, float heure, int jour = 40)
    {
        EssaisCiel.Mettre(Ciel.GrandSoleil, heure, jour); Climat.Imposer(jour, c, debut, duree); Climat.Imposer(jour + 1, Ciel.GrandSoleil); Climat.Imposer(jour + 2, Ciel.GrandSoleil);
        SolMouille.Secher(); Inondation.Vider(); ConsequencesMeteo.Oublier(); recues.Clear();
        ConsequencesMeteo.ConsequenceMeteo -= Noter; ConsequencesMeteo.ConsequenceMeteo += Noter;
        await b.Image(2);
    }
    private static async Awaitable Passer(Banc b, double heures) { HeureJeu.Avancer(heures); await b.Image(3); }

    [Essai(G, 630)]
    public static async Awaitable LesLendemains(Banc b)
    {
        try
        {
            await b.Placer(Ici(2f, 0.05f, 60f), 0f);
            // Attendre ou laisser passer : les mêmes suites
            async Awaitable<string> Orage(bool bond)
            {
                await Jour(b, Ciel.Orage, 12f, 3f, 11f); Inondation.De(Q).drainage = 80f;
                if (bond) await Passer(b, 6d); else for (int i = 0; i < 60; i++) { HeureJeu.Avancer(0.1d); await b.Image(); }
                HeureJeu.Regler(40, 17.5f); await b.Image(3);
                return string.Join(" ", ConsequencesMeteo.D.suites.Select(s => $"{s.quoi}{s.quartier}{s.fin:0.0}")) + " " + ConsequencesMeteo.Souvenirs.FirstOrDefault()?.nom;
            }
            string saut = await Orage(true), pas = await Orage(false);
            b.Vrai("après un orage : de la boue, un souvenir, et la même chose en attendant", saut == pas && saut.Contains("Boue") && saut.Contains("nuit à midi"), saut);
            b.Vrai("l'événement est envoyé", recues.Exists(r => r.quoi == "orage"));
            await Passer(b, 26d); b.Vrai("un jour plus tard, c'est fini", !ConsequencesMeteo.EnCours(SuiteMeteo.Boue, Q));

            // Le poisson, l'eau, la glace
            await Jour(b, Ciel.VentFort, 4f, 16f, 3f); int avant = ConsequencesMeteo.Prix("un kilo de poisson", 12000);
            await Passer(b, 14d); b.Vrai("grand vent : les pêcheurs restent à quai, personne ne se baigne", ConsequencesMeteo.PecheursAQuai && ConsequencesMeteo.BaigneursDehors, ConsequencesMeteo.Houle);
            await Passer(b, 10d); b.Vrai("le lendemain, le poisson × 1,5", avant == 12000 && ConsequencesMeteo.Prix("un kilo de poisson", 12000) == 18000 && ConsequencesMeteo.Prix("un café", 1000) == 1000);
            await Jour(b, Ciel.Canicule, 0f, 24f, 12f); await Passer(b, 3d);
            b.Vrai("canicule : l'eau × 1,5, plus de glace", ConsequencesMeteo.Prix("une bouteille d'eau", 800) == 1200 && ConsequencesMeteo.Introuvable("de la glace"));
            Climat.Imposer(41, Ciel.Nuageux); await Passer(b, 22d); b.Vrai("puis tout revient", ConsequencesMeteo.Prix("une bouteille d'eau", 800) == 800 && !ConsequencesMeteo.Introuvable("de la glace"));

            // La première pluie depuis cinq jours
            await Jour(b, Ciel.PluieFine, 12f, 8f, 11.5f); SolMouille.D.secDepuis = 130f; await Passer(b, 1.2d); await b.Attendre(1.2f);
            b.Vrai("première pluie depuis cinq jours : tout le monde dehors", ConsequencesMeteo.EnCours(SuiteMeteo.PluieAttendue) && FrequentationMeteo.OnReste && FrequentationMeteo.Pietons >= 1.2f, FrequentationMeteo.Pietons);
            b.Vrai("et on en parle", ConsequencesMeteo.Sujet(Q) == "premiere pluie");
            await Passer(b, 1.5d); await b.Attendre(1.2f); b.Vrai("une heure, pas plus", !FrequentationMeteo.OnReste && FrequentationMeteo.Pietons < 1f, FrequentationMeteo.Pietons);

            // Les souvenirs : cinq au plus, jamais une date
            await Jour(b, Ciel.GrandSoleil, 0f, 24f, 1f, 50); int j = 50;
            foreach (var c in new[] { Ciel.Orage, Ciel.VentFort, Ciel.VentDeSable, Ciel.Canicule, Ciel.Deluge, Ciel.Orage }) { Climat.Imposer(j, c, 10f, c == Ciel.Canicule ? 14f : 3f); Climat.Imposer(++j, Ciel.GrandSoleil); HeureJeu.Regler(j - 1, 9f); await b.Image(2); await Passer(b, 15d); }
            var noms = ConsequencesMeteo.Souvenirs.Select(s => s.nom).ToList();
            b.Vrai("cinq souvenirs, l'inondation en premier, jamais une date", noms.Count == 5 && noms[0].Contains("inondation") && noms.Distinct().Count() == 5 && !noms.Any(n => n.Any(char.IsDigit)), string.Join(" ; ", noms));
            string json = JsonUtility.ToJson(ConsequencesMeteo.D); b.Vrai("tout se sauvegarde", JsonUtility.ToJson(JsonUtility.FromJson<ConsequencesMeteo.Donnees>(json)) == json);
        }
        finally { Finir(); }
    }

    [Essai(G, 631)]
    public static async Awaitable LesServices(Banc b)
    {
        try
        {
            await b.Placer(Ici(2f, 0.05f, 60f), 0f);
            b.Egal("houle : rien à 15 km/h", ConsequencesMeteo.HouleDe(15f), 0f, 0.001f); b.Egal("tout à 70", ConsequencesMeteo.HouleDe(70f), 1f, 0.001f); b.Egal("la moitié entre les deux", ConsequencesMeteo.HouleDe(42.5f), 0.5f, 0.001f);
            await EssaisPluie.Temps(b, Ciel.GrandSoleil); int soleil = Reseau.Barres(b.Joueur.transform.position); float taxi = ConsequencesMeteo.AttenteTaxi(Meteo.Etat);
            await EssaisPluie.Temps(b, Ciel.Pluie); float pluie = ConsequencesMeteo.AttenteTaxi(Meteo.Etat), livre = ConsequencesMeteo.DelaiLivraison(Meteo.Etat);
            await EssaisPluie.Temps(b, Ciel.Orage); int orage = Reseau.Barres(b.Joueur.transform.position); float sousLOrage = ConsequencesMeteo.AttenteTaxi(Meteo.Etat); bool trempe = ConsequencesMeteo.LivreurTrempe(Meteo.Etat);
            await EssaisPluie.Temps(b, Ciel.Deluge); int deluge = Reseau.Barres(b.Joueur.transform.position); float rien = ConsequencesMeteo.AttenteTaxi(Meteo.Etat);
            b.Vrai("une barre de moins sous l'orage et le déluge", orage == soleil - 1 && deluge == soleil - 1, $"{soleil} {orage} {deluge}");
            b.Vrai("taxi × 1,5 sous la pluie, × 2 sous l'orage, aucun sous le déluge ; livraison × 1,5, livreur trempé", taxi == 1f && pluie == 1.5f && sousLOrage == 2f && float.IsInfinity(rien) && livre == 1.5f && trempe);

            // Une longue coupure rapproche ; celle de la canicule choisit son côté
            await Jour(b, Ciel.Nuageux, 0f, 24f, 12f); ReseauElectrique.Couper(Q, HeureJeu.Total, 8f, "essai"); await b.Image(3);
            await Passer(b, 1.5d); await b.Attendre(1.2f); bool tot = recues.Exists(r => r.quoi == "longue coupure");
            await Passer(b, 0.7d); await b.Attendre(1.2f); var l = recues.Find(r => r.quoi == "longue coupure");
            b.Vrai("coupure de plus de 5 min : entraide + 2, tout le monde dehors", !tot && l.entraide == 2f && l.quartier == Q && FrequentationMeteo.OnReste, FrequentationMeteo.Pietons);
            ReseauElectrique.Retablir(Q); await b.Attendre(1.2f); b.Vrai("le courant revient, ils rentrent", !FrequentationMeteo.OnReste);

            var o = new GameObject("Quartier d'essai", typeof(QuartierDEssai)); o.transform.position = Ici(0f, 0f, 60f); var av = o.AddComponent<Quartier>(); av.Definir("l'avenue d'essai", new Vector3(30f, 60f, 60f), 45f, true);
            ReseauElectrique.Couper("l'avenue d'essai", HeureJeu.Total, 4f, "trop de climatiseurs").cote = -1; await b.Image(3);
            b.Vrai("la canicule coupe toujours le même côté de l'avenue", ReseauElectrique.Coupe(Ici(-6f, 1f, 60f)) && !ReseauElectrique.Coupe(Ici(6f, 1f, 60f)));

            // Aider les travaux : l'orage suivant montre le résultat
            async Awaitable<float> Eau() { Inondation.De(Q).eau = 0f; EssaisCiel.Mettre(Ciel.Deluge, 12f); SolMouille.Secher(); await b.Image(2); HeureJeu.Avancer(1d); await b.Image(2); return Inondation.Eau(Q); }
            Inondation.Vider(); Inondation.De(Q).drainage = 25f; float av1 = await Eau();
            ConsequencesMeteo.ChangerDrainage(Q, 20f, "essai"); float ap1 = await Eau();
            b.Vrai("drainage + 20 : moins d'eau au déluge suivant", Mathf.Abs(Inondation.De(Q).drainage - 45f) < 0.01f && av1 > 20f && Mathf.Abs(ap1 / av1 - 55f / 75f) < 0.05f, $"{av1:0} puis {ap1:0} cm");
        }
        finally { Finir(); }
    }

    [Essai(G, 632)]
    public static async Awaitable LaBoutiqueInondee(Banc b)
    {
        var c = Object.FindAnyObjectByType<Commerce>(); var rideau = c.rideau; var stock = c.stock[0]; var panneau = Object.FindAnyObjectByType<PanneauFlottant>(); Vector3 plante = panneau.transform.position;
        DecorDeSuite Suite(SuiteMeteo q) => Object.FindObjectsByType<DecorDeSuite>().First(d => d.quoi == q);
        try
        {
            await b.Placer(Ici(-3f, 0.05f, 172f), 0f); await Jour(b, Ciel.Couvert, 0f, 24f, 12f); b.Joueur.GetComponent<ThirdPersonController>(); await b.Attendre(0.6f);
            b.OuvrirPlanche(520, 390, 3, 3); Vector3 oeil = Ici(-1.5f, 1.2f, 183f), pont = Ici(1f, -0.6f, 197f);
            b.PhotoMonde(oeil, pont, 55f);
            b.Egal("20 cm au pont : rien dans la boutique", c.EauDedans(20f), 0f, 0.1f); b.Egal("75 cm au pont : 40 cm dedans", c.EauDedans(75f), 40f, 1.5f);
            var e = Inondation.De(Q); e.drainage = 25f; e.eau = 75f; HeureJeu.Avancer(0.02d); Time.captureDeltaTime = 0.1f; await b.Attendre(9f); Time.captureDeltaTime = 1f / 60f;
            float baisse = rideau.Baisse; await b.Attendre(1f);
            b.Vrai("elle perd son stock et baisse son rideau tordu", c.Ferme && !stock.activeSelf && rideau.Tordu && baisse > 0.8f, baisse);
            var perte = recues.Find(r => r.quoi == "commerce inondé"); b.Vrai("argent local - 3, un promoteur note l'adresse (+ 5)", perte.argentLocal == -3f && perte.pressionImmobiliere == 5f && recues.Count(r => r.quoi == "commerce inondé") == 1);
            b.Vrai("celui qui y vend n'a plus rien à vendre", c.vendeur.Invite.Contains("parler"), c.vendeur.Invite);
            float dy = panneau.transform.position.y - plante.y, haut = Inondation.Profondeur(plante);
            b.Vrai("le panneau des travaux flotte, couché", panneau.Flotte && panneau.Couche && Mathf.Abs(dy - haut) < 0.12f, $"{dy:0.00} m, eau {haut:0.00} m");
            b.PhotoMonde(oeil, pont, 55f);
            b.PhotoMonde(Ici(-2.6f, 0.4f, 193.6f), panneau.transform.position, 50f);

            // L'eau s'en va
            e.eau = 0f; await Passer(b, 0.1d); await b.Attendre(2f); await b.Placer(Ici(0f, 0.05f, 150f), 180f); await b.Attendre(2.5f);
            float boue = ConsequencesMeteo.BoueDe(Q, out float pic); double reste = ConsequencesMeteo.D.suites.Find(s => s.quoi == SuiteMeteo.Boue && s.quartier == Q)?.fin - HeureJeu.Total ?? 0d;
            b.Vrai("trois jours de boue, et les meubles dehors", boue > 0.9f && pic > 70f && reste > 70d && Suite(SuiteMeteo.Boue).Montre && !Suite(SuiteMeteo.Rachat).Montre, $"{boue:0.0} {pic:0} cm {reste:0} h");
            b.Vrai("les gens en parlent", ConsequencesMeteo.Sujet(Q) == "apres l'eau");
            b.PhotoMonde(oeil, pont, 55f); b.PhotoMonde(Ici(-1.6f, 1.5f, 183.5f), Ici(-5.8f, 0.1f, 186.5f), 52f); b.PhotoMonde(Ici(4.2f, 0.3f, 192.4f), Ici(7.3f, 0f, 196.3f), 58f);

            // Le lendemain, puis le jour d'après
            await Passer(b, 27d); await b.Attendre(2.5f);
            b.Vrai("un jour plus tard elle rouvre", !c.Ferme && stock.activeSelf && !rideau.Tordu && c.vendeur.Invite.Contains("poisson"), c.vendeur.Invite);
            await Passer(b, 14d); await b.Attendre(2.5f);
            b.Vrai("deux jours après, elle est vendue", ConsequencesMeteo.EnCours(SuiteMeteo.Rachat, Q) && Suite(SuiteMeteo.Rachat).Montre);
            b.PhotoMonde(Ici(4.2f, 0.6f, 193.2f), Ici(7.2f, 0.5f, 196.3f), 52f);
            await Passer(b, 60d); await b.Attendre(3f);
            b.Vrai("la boue est partie, quelqu'un a replanté le panneau", !Suite(SuiteMeteo.Boue).Montre && (panneau.transform.position - plante).magnitude < 0.05f);
            b.PhotoMonde(Ici(-4f, 0.4f, 193f), plante + Vector3.up * 1f, 42f);
        }
        finally { b.FermerPlanche("suites_boutique"); Finir(); await b.Attendre(0.6f); }
    }

    [Essai(G, 633)]
    public static async Awaitable LesBottesNeuves(Banc b)
    {
        var v = Object.FindAnyObjectByType<ResponsableEnBottes>();
        try
        {
            await b.Placer(Ici(-2f, 0.05f, 176f), 180f); await Jour(b, Ciel.Nuageux, 0f, 24f, 12f); Climat.Imposer(41, Ciel.Nuageux);
            b.Vrai("personne, un jour ordinaire", !v.Present);
            foreach (int i in new[] { 1, 3, 4 }) Inondation.Boucher(Q, i, true);
            var e = Inondation.De(Q); e.eau = 60f; HeureJeu.Avancer(0.02d); await b.Image(3); e.eau = 0f; await Passer(b, 0.05d);
            HeureJeu.Regler(41, 8f); await b.Image(3); foreach (int i in new[] { 1, 3, 4 }) Inondation.Boucher(Q, i, true); await b.Attendre(1.5f);
            b.Vrai("on débouche une seule rue, celle du cortège", Inondation.Bouchee(Q, 1) && !Inondation.Bouchee(Q, 3) && !Inondation.Bouchee(Q, 4), System.Convert.ToString(Inondation.De(Q).bouchees, 2));
            b.Vrai("et on repeint sa bordure", Object.FindObjectsByType<DecorDeSuite>().First(d => d.quoi == SuiteMeteo.Visite).Montre);
            b.OuvrirPlanche(560, 420, 3, 1); b.PhotoMonde(Ici(0.5f, 1.6f, 78f), Ici(3.8f, 0f, 88f), 50f);
            var gens = new[] { GensDEssai.Creer(Ici(-3.2f, Hauteur(190f), 190f), 60f, "Voisin"), GensDEssai.Creer(Ici(4.6f, Hauteur(189f) + 0.14f, 189f), -60f, "Voisine") };
            HeureJeu.Regler(41, 10.02f); await b.Jusqua(() => v.Present, 4f); b.Vrai("à dix heures, il arrive", v.Present);
            await b.Jusqua(() => v.Filme, 30f); double debut = HeureJeu.Total; b.Vrai("il se place dans la boue, face à la caméra", v.Filme);
            await b.Attendre(6f); var tete = v.responsable.transform.position;
            b.Vrai("les habitants regardent ses bottes", v.Regards > 3, v.Regards);
            b.PhotoMonde(tete + new Vector3(1.7f, 1.2f, -2.6f), tete + Vector3.up * 0.8f, 50f); b.PhotoMonde(tete + new Vector3(-3.4f, 1.6f, -1.4f), tete + new Vector3(0f, 0.9f, -1.2f), 58f);
            Time.captureDeltaTime = 0.05f; await b.Jusqua(() => !v.Filme, 90f); double dure = (HeureJeu.Total - debut) * 60d;
            b.Egal("vingt minutes, puis il repart", (float)dure, 20f, 2f);
            await b.Jusqua(() => !v.Present, 40f); await b.Attendre(3f); b.Vrai("et on ne le revoit plus", !v.Present);
        }
        finally { b.FermerPlanche("suites_bottes"); Finir(); await b.Attendre(0.6f); }
    }
    private static float Hauteur(float z) { return Physics.Raycast(Ici(-3f, 3f, z), Vector3.down, out var h, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? h.point.y : 0f; }

    [Essai(G, 634)]
    public static async Awaitable CeQuIlsEnDisent(Banc b)
    {
        var lui = Reconnaissance.Tous.First(r => r.Cle == "poisson_mokhtar"); float f0 = lui.Lien.valeur;
        try
        {
            await b.Placer(Ici(4.6f, Hauteur(180f) + 0.14f, 180f), 90f); await Jour(b, Ciel.VentFort, 4f, 10f, 3f);
            await Passer(b, 30d); await b.Attendre(0.5f); b.Vrai("Am Mokhtar affiche son prix du jour", lui.Invite.Contains("18"), lui.Invite);
            await Jour(b, Ciel.Couvert, 0f, 24f, 11f); var e = Inondation.De(Q); e.eau = 72f; HeureJeu.Avancer(0.02d); await b.Image(2); e.eau = 0f; await Passer(b, 0.05d); await b.Attendre(1f); await b.Placer(Ici(4.6f, Hauteur(180f) + 0.14f, 180f), 90f);
            bool oui = lui.Aborder(); string p1 = lui.DernierePhrase; await b.Attendre(0.3f); lui.Aborder(); string p2 = lui.DernierePhrase;
            b.Vrai("il parle de l'eau, une fois par jour", oui && p1 != p2 && (p1.Contains("toit") || p1.Contains("tuyaux") || p1.Contains("chaussure") || p1.Contains("matelas")), p1 + " / " + p2);
        }
        finally { lui.Lien.valeur = f0; Finir(); }
    }
}
