using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Le parapluie (docs/METEO.md, partie 9) : l'ouvrir, le tenir, le vent, le visage caché, l'ami, l'oubli, les passants.</summary>
public static class EssaisParapluie
{
    private const string G = "Parapluie";
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static ParapluieDuJoueur J => ParapluieDuJoueur.DuJoueur;
    private static Parapluie P => J.P;

    private static void Finir()
    {
        Time.captureDeltaTime = 1f / 60f;
        ParapluiePNJ.Actif = true;
        P.Oter();
        foreach (var s in Object.FindObjectsByType<ParapluieAuSol>()) Object.DestroyImmediate(s.gameObject);
        typeof(ParapluieDuJoueur).GetField("d", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(J, System.Activator.CreateInstance(typeof(ParapluieDuJoueur).GetNestedType("Donnees", System.Reflection.BindingFlags.NonPublic)));
        GensDEssai.Vider(); EssaisPluie.Rendre();
    }
    /// <summary>Une pluie sans grand vent, le joueur dehors, un parapluie à la ceinture.</summary>
    private static async Awaitable Pret(Banc b, int couleur = 2, Ciel c = Ciel.Pluie, float z = 110f)
    {
        ParapluiePNJ.Actif = false;
        await b.Placer(Ici(2f, 0.05f, z), 0f); P.Oter(); P.Donner(couleur);
        await EssaisPluie.Temps(b, c, 11f); await b.Image(3);
    }
    private static float MainAuManche(Banc b) => Vector3.Distance(b.Joueur.GetComponent<MainsIK>().PaumeReelle(P.Main), P.Modele.transform.position);

    // Le Glock en main, sans quitter la rue
    private static async Awaitable Armer(Banc b)
    {
        b.Arme.tirageEnrayage = () => 1f;
        if (b.Inventaire.NombreDeCases < 2) b.Inventaire.Ajouter(GensDEssai.Glock, null, null);
        b.Inventaire.Choisir(1); await b.Attendre(1.2f);
    }

    [Essai(G, 620)]
    public static async Awaitable OuvrirEtFermer(Banc b)
    {
        try
        {
            await Pret(b);
            b.OuvrirPlanche(420, 520, 4, 2);
            void Photo() => b.PhotoMonde(Ici(4.4f, 1.6f, 112.4f), Ici(2f, 1.25f, 110f), 46f);
            Photo();
            float t0 = Time.time; await b.Taper(Key.P);
            bool part = P.Actuelle == Parapluie.Etape.Ouvre; await b.Attendre(0.13f); Photo(); await b.Attendre(0.15f); Photo();
            await b.Jusqua(() => P.Actuelle == Parapluie.Etape.Ouvert, 2f);
            b.Vrai("P l'ouvre", part && P.Protege); b.Egal("en 0,5 s", Time.time - t0, 0.5f, 0.06f);
            b.Vrai("le contact d'abord, la toile ensuite", P.DerniereOuverture.contact >= Parapluie.Contact && P.DerniereOuverture.toile > P.DerniereOuverture.contact, $"{P.DerniereOuverture.contact:0.00} puis {P.DerniereOuverture.toile:0.00}");
            await b.Attendre(0.8f); await b.FinImage();
            Vector3 tete = b.Joueur.GetComponent<Squelette>().Tete.position + Vector3.up * 0.12f;
            b.Vrai("la main est sur la poignée", MainAuManche(b) < 0.03f && P.Main == 1, $"{MainAuManche(b) * 100f:0.0} cm");
            b.Vrai("la toile est au-dessus de sa tête, sans la toucher", P.Modele.Toile.y - tete.y is > 0.08f and < 0.45f && Vector3.ProjectOnPlane(P.Modele.Toile - tete, Vector3.up).magnitude < 0.42f, $"{P.Modele.Toile.y - tete.y:0.00} m au-dessus, {Vector3.ProjectOnPlane(P.Modele.Toile - tete, Vector3.up).magnitude:0.00} m de côté");
            b.Vrai("penché vers la pluie", Vector3.Dot(Vector3.ProjectOnPlane(P.Axe, Vector3.up), Meteo.Etat.VersOu) < 0f || P.Angle < 6f, $"{P.Angle:0}°, vent {VentMeteo.Force:0} km/h");
            Photo(); b.PhotoMonde(Ici(2.2f, 1.6f, 112.6f), Ici(2f, 1.45f, 110f), 40f); b.PhotoVue();
            b.Appuyer(Key.W); await b.Attendre(1.5f); await b.FinImage(); float marche = MainAuManche(b); bool ouvert = P.Protege; Vector3 l = b.Pos;
            b.PhotoMonde(l + new Vector3(2.6f, 1.4f, 1.2f), l + Vector3.up * 1.15f, 46f);
            b.Vrai("il marche avec, la main ne quitte pas la poignée", ouvert && marche < 0.03f, $"{marche * 100f:0.0} cm");
            b.Appuyer(Key.LeftShift); await b.Attendre(0.9f); bool ferme = P.Actuelle == Parapluie.Etape.Range; b.Relacher(Key.LeftShift); await b.Attendre(1.2f);
            b.Vrai("sprinter le ferme, et il ne se rouvre pas tout seul", ferme && P.Actuelle == Parapluie.Etape.Range); b.ToutRelacher();
            await b.Attendre(0.6f); l = b.Pos; b.PhotoMonde(l + new Vector3(1.6f, 1.3f, -2.2f), l + Vector3.up * 1f, 40f); b.FermerPlanche("parapluie_ouvrir");
            await b.Taper(Key.P); await b.Attendre(0.8f); bool rouvert = P.Protege;
            await b.Placer(Ici(2f, 0.05f, 110f), 0f); await b.Image(2); b.Appuyer(Key.Space); await b.Attendre(0.6f); b.ToutRelacher(); await b.Attendre(1.2f);
            b.Note($"après un saut : {P.Actuelle}"); P.Fermer(); await b.Attendre(0.7f);
            b.Vrai("rouvert sur demande", rouvert);
            // La manette : court, il salue ; long, le parapluie
            var salut = b.Joueur.GetComponent<SalutDuJoueur>(); salut.Saluer(); await b.Attendre(2.2f);
            var geste = b.Joueur.GetComponent<GesteSocial>(); await b.TaperBouton(GamepadButton.DpadLeft); await b.Image(2); bool salue = geste.EnCours && !P.EnMain; await b.Attendre(2f);
            b.Bouton(GamepadButton.DpadLeft, true); await b.Attendre(0.15f); bool attend = !geste.EnCours; await b.Attendre(0.35f); b.Bouton(GamepadButton.DpadLeft, false); await b.Image(3);
            b.Vrai("manette : un appui court salue, un appui long l'ouvre", salue && attend && P.EnMain && !geste.EnCours, $"{salue} {attend} {P.EnMain} {geste.EnCours}");
            P.Oter(); await b.Attendre(0.5f); await b.Taper(Key.P); b.Vrai("sans parapluie, P ne fait rien", !P.EnMain);
        }
        finally { b.ToutRelacher(); Finir(); }
    }

    [Essai(G, 621)]
    public static async Awaitable LesMains(Banc b)
    {
        var tel = b.Joueur.GetComponent<Telephone>(); var bloom = b.Joueur.GetComponent<BloomEtRecul>();
        try
        {
            await Pret(b, 0); P.Ouvrir(); await b.Attendre(0.8f);
            b.OuvrirPlanche(420, 520, 4, 1);
            tel.Sortir(); await b.Attendre(1.2f); await b.FinImage();
            b.Vrai("téléphone à gauche, parapluie à droite", P.Protege && P.Main == 1 && tel.Main.Visible && MainAuManche(b) < 0.03f, $"{P.Main} {MainAuManche(b) * 100f:0.0} cm"); b.PhotoMonde(Ici(2.5f, 1.6f, 112.4f), Ici(2f, 1.35f, 110f), 42f);
            tel.Ranger(true); await b.Attendre(0.8f);
            float avant = bloom.Soutien; await Armer(b); await b.Attendre(0.7f); await b.FinImage();
            b.Vrai("arme de poing : il passe à gauche, bloom × 1,15", P.Protege && P.Main == 0 && Mathf.Approximately(bloom.Soutien, 1.15f * avant), $"main {P.Main}, × {bloom.Soutien:0.00}");
            b.Vrai("la main gauche sur la poignée", MainAuManche(b) < 0.03f, $"{MainAuManche(b) * 100f:0.0} cm");
            b.ClicDroit(true); await b.Attendre(0.7f); await b.FinImage(); b.Vrai("en visant aussi", P.Protege && MainAuManche(b) < 0.04f, $"{MainAuManche(b) * 100f:0.0} cm"); b.PhotoMonde(Ici(2.5f, 1.6f, 112.4f), Ici(2f, 1.35f, 110f), 42f); b.PhotoVue();
            b.ClicDroit(false); await b.Attendre(0.4f);
            await b.Taper(Key.F); await b.Attendre(0.5f);
            bool lache = !P.Possede; var sol = Object.FindObjectsByType<ParapluieAuSol>().FirstOrDefault();
            b.Vrai("téléphone et arme : plus de main libre, il le lâche", lache && sol != null && Mathf.Approximately(bloom.Soutien, 1f), $"{lache} {sol != null} {bloom.Soutien:0.00}");
            tel.RangerTout(true); b.Inventaire.Choisir(0); await b.Attendre(1.5f);
            if (sol != null) b.PhotoMonde(sol.transform.position + new Vector3(1.6f, 1.4f, 1.6f), sol.transform.position + Vector3.up * 0.2f, 40f);
            b.FermerPlanche("parapluie_mains");
            if (sol != null)
            {
                b.Vrai("il est posé par terre", sol.Pose && Mathf.Abs(sol.transform.position.y - b.Pos.y) < 0.3f, $"{sol.transform.position.y - b.Pos.y:0.00} m");
                Vector3 p = sol.transform.position; await b.Placer(new Vector3(p.x, b.Pos.y + 0.05f, p.z - 0.55f), 0f); await b.Image(3); await b.Taper(Key.E); await b.Jusqua(() => P.Possede, 2.5f);
                b.Vrai("E le ramasse", P.Possede && P.Actuelle == Parapluie.Etape.Range && !J.Oublie);
            }
            // Une arme à deux mains
            if (P.Possede)
            {
                var champ = typeof(FicheArme).GetField("deuxMains", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                P.Ouvrir(); await b.Attendre(0.8f); var f = GensDEssai.Glock; bool vrai = (bool)champ.GetValue(f);
                try { champ.SetValue(f, true); await Armer(b); await b.Attendre(0.3f); b.Vrai("arme à deux mains : il le lâche", !P.Possede); }
                finally { champ.SetValue(f, vrai); }
            }
        }
        finally { b.ToutRelacher(); tel.RangerTout(true); b.Inventaire.Choisir(0); await b.Attendre(1f); Finir(); }
    }

    [Essai(G, 622)]
    public static async Awaitable LeVent(Banc b)
    {
        try
        {
            await Pret(b); P.Ouvrir(); await b.Attendre(0.8f);
            Time.captureDeltaTime = 0.1f; await b.Attendre(12f); b.Vrai("sous une pluie ordinaire, il tient", P.Protege && P.Retournements == 0, $"{Meteo.Etat.vent:0} km/h"); Time.captureDeltaTime = 1f / 60f;
            await EssaisPluie.Temps(b, Ciel.VentFort, 11f); b.Note($"vent {Meteo.Etat.vent:0} km/h, {VentMeteo.Force:0} à cet instant, coupé : {VentMeteo.Coupe(b.Pos + Vector3.up * 1.75f)}");
            b.OuvrirPlanche(420, 520, 3, 1); void Photo() { Vector3 l = b.Pos; b.PhotoMonde(l + new Vector3(2.4f, 1.6f, 2.4f), l + Vector3.up * 1.3f, 48f); }
            float debut = Time.time; await b.Jusqua(() => P.Retournements == 1, 30f); float premier = Time.time - debut;
            b.Vrai("au-dessus de 50 km/h, il se retourne, jamais avant 5 s", P.Retournements == 1 && premier is >= 4.9f and < 6.5f, $"{premier:0.0} s"); b.Vrai("retourné, il ne protège plus", !P.Protege);
            await b.Attendre(0.4f); Photo();
            await b.Jusqua(() => !P.EstRetourne, 5f); b.Vrai("il le remet", P.Protege); Photo();
            await b.Jusqua(() => P.Retournements == 2, 30f); await b.Jusqua(() => P.Retournements == 3 || !P.Possede, 30f); await b.Jusqua(() => !P.Possede, 4f); await b.Attendre(0.9f);
            var sol = Object.FindObjectsByType<ParapluieAuSol>().FirstOrDefault();
            b.Vrai("la troisième fois, il est cassé : il le jette", !P.Possede && !J.Oublie && sol != null && sol.TryGetComponent<ObjetOublie>(out _) && !sol.TryGetComponent<ObjetARamasser>(out _)); Photo(); b.FermerPlanche("parapluie_vent");
        }
        finally { Finir(); }
    }

    [Essai(G, 623)]
    public static async Awaitable CeQuIlCache(Banc b)
    {
        try
        {
            var m = b.Joueur.GetComponent<Mouille>();
            await Pret(b); m.Remettre(); await b.Attendre(0.4f); Time.captureDeltaTime = 0.1f;
            m.Remettre(); await b.Attendre(12f); float sans = m.Valeur; Time.captureDeltaTime = 1f / 60f;
            m.Remettre(); P.Ouvrir(); await b.Attendre(0.8f); m.Remettre(); Time.captureDeltaTime = 0.1f; await b.Attendre(12f); float avec = m.Valeur; Time.captureDeltaTime = 1f / 60f;
            b.Egal("dessous, on se mouille six fois moins vite", sans / Mathf.Max(0.0001f, avec), 6f, 0.4f); b.Vrai("seulement le bas du pantalon", m.Hauteur < 0.5f, m.Hauteur);
            // Le visage
            b.Vrai("d'en haut : caché ; de face, à hauteur d'homme : non ; du côté où il penche : oui", Parapluie.Cache(45f, 5f, 90f) && !Parapluie.Cache(0f, 8f, 0f) && Parapluie.Cache(3f, 20f, 20f) && !Parapluie.Cache(3f, 20f, 120f));
            Vector3 l = b.Pos; float haut = Parapluie.GeneDe(b.Joueur.gameObject, l + new Vector3(3f, 7f, 3f));
            Vector3 dos = -Vector3.ProjectOnPlane(P.Axe, Vector3.up).normalized; float face = Parapluie.GeneDe(b.Joueur.gameObject, l + dos * 5f + Vector3.up * 1.7f);
            b.Vrai("un témoin au balcon est gêné de 40, celui d'en face de rien", haut == 40f && face == 0f, $"{haut} {face}");
            b.Egal("sa certitude baisse d'autant", SensMeteo.Certitude(0f, 40f, false) - SensMeteo.Certitude(0f, 40f, false, 0f, 40f), 40f - Mathf.Min(40f, SensMeteo.Gene), 0.01f);
            // Le son
            await b.Attendre(0.5f); b.Vrai("les gouttes tapent sur la toile", SonMeteo.Instance.Volume(SonMeteo.Couche.Parapluie) > 0.3f, SonMeteo.Instance.Volume(SonMeteo.Couche.Parapluie));
            // Une ruelle étroite
            await b.Placer(Ici(SceneEssai.RuelleEtroite.x, 0.2f, SceneEssai.RuelleEtroite.z), 0f); if (!P.EnMain) P.Ouvrir(); await b.Attendre(1.4f); b.Vrai("ruelle de 90 cm : il le lève", P.Leve > 0.9f && P.Protege, P.Leve);
            b.OuvrirPlanche(420, 520, 2, 1); b.PhotoMonde(Ici(SceneEssai.RuelleEtroite.x, 1.6f, SceneEssai.RuelleEtroite.z + 3.4f), Ici(SceneEssai.RuelleEtroite.x, 1.5f, SceneEssai.RuelleEtroite.z), 44f);
            // Par temps sec
            var g = GensDEssai.Creer(Ici(2f, 0.05f, 114f), 180f); await b.Placer(Ici(2f, 0.05f, 110f), 0f); await EssaisPluie.Temps(b, Ciel.GrandSoleil, 11f); if (!P.EnMain) P.Ouvrir(); await b.Attendre(1.5f);
            b.Vrai("par temps sec, il ne cache rien et on le regarde", J.AttireLOeil && Parapluie.GeneDe(b.Joueur.gameObject, l + new Vector3(3f, 7f, 3f)) == 0f && g.Regard.Priorite <= 4, $"{J.AttireLOeil} {g.Regard.Priorite}");
            b.PhotoMonde(Ici(4.4f, 1.6f, 112.4f), Ici(2f, 1.25f, 110f), 46f); b.FermerPlanche("parapluie_cache");
            // Dedans
            await EssaisPluie.Temps(b, Ciel.Pluie, 11f); await b.Placer(Ici(10.2f, 0.3f, SceneEssai.CafeVitre.z), 0f); if (!P.EnMain) P.Ouvrir(); await b.Attendre(1.6f); b.Vrai("à l'intérieur, il se referme", !P.EnMain);
        }
        finally { Time.captureDeltaTime = 1f / 60f; Finir(); }
    }

    [Essai(G, 624)]
    public static async Awaitable AcheterPartagerOublier(Banc b)
    {
        var mongi = Reconnaissance.Tous.FirstOrDefault(r => r.TryGetComponent<VendeurDeParapluies>(out _)); var nizar = Reconnaissance.Tous.First(r => r.Nom == "Nizar"); float avant = nizar.Lien.valeur, sommet = nizar.Lien.sommet;
        try
        {
            await Pret(b); P.Oter();
            Vector3 v = SceneEssai.VendeurDuCarrefour; await b.Placer(Ici(v.x + 1.5f, 0.2f, v.z), -90f); await b.Attendre(1.6f);
            b.Vrai("dès qu'il pleut, le vendeur en propose", mongi.Invite.Contains("parapluie") && mongi.Invite.Contains("8 DT"), mongi.Invite);
            Portefeuille.RecevoirDesEspeces(20000); long poche = Portefeuille.Especes;
            bool achete = mongi.Aborder(); b.Vrai("8 dinars", achete && P.Possede && poche - Portefeuille.Especes == 8000, $"{poche - Portefeuille.Especes}");
            mongi.Aborder(); b.Vrai("un seul à la fois", poche - Portefeuille.Especes == 8000, mongi.DernierePhrase);
            // Un habitant sous la pluie
            Familiarite.Ajouter(nizar.Lien, 40f - nizar.Lien.valeur); nizar.Lien.partage = -1000; nizar.Lien.boude = false; nizar.Lien.vu = HeureJeu.Jour; float f0 = nizar.Lien.valeur;
            var h = nizar.GetComponent<HabitantMeteo>(); h.enabled = false; nizar.PosteImpose = null; ApparenceDuJoueur.VisageCache = false;
            nizar.GetComponent<CharacterController>().enabled = false; nizar.transform.position = Ici(1f, 0.05f, 70f); nizar.GetComponent<CharacterController>().enabled = true; nizar.PosteImpose = (nizar.transform.position, Vector3.forward, 1f);
            await b.Placer(Ici(2.1f, 0.05f, 70f), 0f); P.Ouvrir(); await b.Jusqua(() => ParapluieDuJoueur.Avec == nizar, 4f);
            b.Vrai("il s'abrite dessous", ParapluieDuJoueur.Avec == nizar); b.Egal("familiarité + 3", nizar.Lien.valeur - f0, 3f, 0.01f);
            b.Joueur.GetComponent<CommandesJoueur>(); await b.Taper(Key.LeftAlt); b.Appuyer(Key.W); float pire = 0f, t0 = Time.time; await b.Attendre(1.5f);
            while (Time.time - t0 < 6f) { await b.Image(); pire = Mathf.Max(pire, Vector3.ProjectOnPlane(nizar.transform.position - b.Pos, Vector3.up).magnitude); }
            await b.FinImage(); Vector3 l = b.Pos; b.OuvrirPlanche(560, 520, 2, 1); b.PhotoMonde(l + new Vector3(0.4f, 1.6f, 3.6f), l + new Vector3(-0.3f, 1.2f, 0f), 42f); b.PhotoVue(); b.FermerPlanche("parapluie_deux");
            b.Vrai("ils marchent au même pas", pire < 1.5f && ParapluieDuJoueur.Avec == nizar && l.z - 70f - SceneEssai.RueMeteo.z > 4f, $"au plus {pire:0.00} m, {l.z - 70f - SceneEssai.RueMeteo.z:0.0} m de marche"); b.ToutRelacher(); await b.Taper(Key.LeftAlt);
            b.Vrai("ils peuvent parler", nizar.PeutParler);
            P.Fermer(); await b.Attendre(0.6f); b.Vrai("fermé, chacun repart", ParapluieDuJoueur.Avec == null && nizar.PosteImpose == null);
            typeof(ParapluieDuJoueur).GetField("dernier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(J, null);
            b.Vrai("une fois par jour", !Familiarite.Partager(nizar.Lien, 3f));
            // Oublié, puis rapporté
            int couleur = P.Couleur; await b.Placer(Ici(10.2f, 0.3f, SceneEssai.CafeVitre.z), 0f); await b.Attendre(0.5f); await b.Taper(Key.P); await b.Attendre(1f);
            bool pose = !P.Possede && J.Oublie; EtatTelephone.Enregistrer(); await b.Placer(Ici(2f, 0.05f, 30f), 0f);
            nizar.GetComponent<CharacterController>().enabled = false; nizar.transform.position = Ici(3.4f, 0.05f, 30f); nizar.GetComponent<CharacterController>().enabled = true; nizar.PosteImpose = (nizar.transform.position, Vector3.left, 1f); await b.Attendre(1f);
            bool attend = !P.Possede; HeureJeu.Avancer(5d); await b.Jusqua(() => P.Possede, 4f);
            b.Vrai("posé au café, il y reste ; un ami le rapporte plus tard", pose && attend && P.Possede && P.Couleur == couleur && J.Rapporteur == nizar && !J.Oublie, $"{pose} {attend} {P.Possede}");
            h.enabled = true;
        }
        finally { b.ToutRelacher(); if (nizar != null) { nizar.PosteImpose = null; nizar.GetComponent<HabitantMeteo>().enabled = true; nizar.Lien.valeur = avant; nizar.Lien.sommet = sommet; nizar.Lien.partage = -1000; } Finir(); await b.Attendre(1.2f); }
    }

    [Essai(G, 625)]
    public static async Awaitable LesPassants(Banc b)
    {
        try
        {
            await Pret(b, 1); ParapluiePNJ.Actif = true; P.Ouvrir();
            var gens = Enumerable.Range(0, 9).Select(i => GensDEssai.Passant(Ici(-1.5f + i % 3 * 2f, 0.05f, 113f + i / 3 * 2.2f), 180f, 12f)).ToArray(); for (int i = 0; i < 9; i++) FichePNJ.De(gens[i].gameObject).NombrePersonnel = 1000 + i * 7919; await b.Attendre(3.5f); await b.FinImage();
            int en = gens.Count(g => ParapluiePNJ.EnA(FichePNJ.De(g.gameObject))), ouverts = gens.Count(g => g.TryGetComponent<Parapluie>(out var p) && p.Protege);
            b.Vrai("ceux qui en ont un l'ouvrent, les autres non", ouverts <= en && (en == 0 || ouverts > 0) && ouverts < 9, $"{ouverts} ouverts, {en} en ont");
            b.OuvrirPlanche(900, 560, 1, 1); b.PhotoMonde(Ici(3.6f, 2.2f, 106f), Ici(0.4f, 1.1f, 114f), 46f); b.FermerPlanche("parapluie_passants");
            var un = gens.FirstOrDefault(g => g.TryGetComponent<Parapluie>(out var p) && p.Protege);
            if (un == null) { un = gens[0]; ParapluiePNJ.Donner(un.gameObject).Ouvrir(); await b.Attendre(1f); }
            b.Vrai("la main du passant est sur la poignée", Vector3.Distance(un.GetComponent<MainsIK>().PaumeReelle(1), un.GetComponent<Parapluie>().Modele.transform.position) < 0.04f, $"{Vector3.Distance(un.GetComponent<MainsIK>().PaumeReelle(1), un.GetComponent<Parapluie>().Modele.transform.position) * 100f:0.0} cm");
            await EssaisPluie.Temps(b, Ciel.GrandSoleil, 11f); await b.Attendre(2.5f); b.Vrai("la pluie finie, ils les rangent", ParapluiePNJ.Nombre == 0 && !gens.Any(g => g.TryGetComponent<Parapluie>(out _)), $"{ParapluiePNJ.Nombre}");
        }
        finally { Finir(); }
    }

    /// <summary>La case du document : porte, voiture et escalade, sans main fantôme ni objet bloqué.</summary>
    [Essai(G, 632)]
    public static async Awaitable ParapluieEtLesAutresGestes(Banc b)
    {
        try
        {
            var mains = b.Joueur.GetComponent<MainsIK>(); var tenue = b.Joueur.GetComponent<TenueArme>();
            string Fantome() => P.EnMain ? (MainAuManche(b) < 0.06f ? "" : $"main à {MainAuManche(b) * 100f:0} cm du manche") : tenue != null && tenue.SoutienRetenu > 0.01f ? "la main gauche reste en l'air" : "";
            // Une porte : il la pousse et passe
            await Pret(b); await b.Taper(Key.P); await b.Jusqua(() => P.Protege, 2f); var (passe, duree, _, dedans) = await EssaisPortes.Passer(b, 0, Allure.Marche, true); await b.Attendre(0.8f); await b.FinImage();
            b.Vrai("il passe une porte avec son parapluie", passe && P.Possede && Fantome() == "", $"{duree:0.0} s, {P.Actuelle}, {Fantome()}");
            // Une échelle : il a besoin de ses deux mains
            P.Fermer(true); await b.Jusqua(() => P.Actuelle == Parapluie.Etape.Range, 2f); await b.Placer(EssaisGrimper.Maison + new Vector3(0f, 0f, -0.9f)); await b.Taper(Key.P); await b.Jusqua(() => P.Protege, 2f); bool ouvert = P.Protege; await b.Taper(Key.Space); var e = b.Joueur.GetComponent<MonterEchelle>();
            await b.Attendre(0.4f); b.Appuyer(Key.W); await b.Attendre(1.2f); await b.FinImage(); b.Vrai("à l'échelle, il le range et monte à deux mains", ouvert && e.EnCours && P.Actuelle == Parapluie.Etape.Range && P.Possede && Fantome() == "", $"ouvert {ouvert}, échelle {e.EnCours}, {P.Actuelle} {Fantome()}"); b.ToutRelacher();
            // La voiture : ouvert dehors, rangé dedans, toujours à lui en sortant
            var (h, g, c, lien) = await EssaisEntree.Installer(b, new Vector3(-93.2f, 0f, -122.5f), 20f); await b.Taper(Key.P); await b.Jusqua(() => P.Protege, 2f); ouvert = P.Protege; await b.Taper(Key.E); await b.Jusqua(() => c.Assis && g.EnCours == EntreeSortie.Phase.Aucune, 12f); await b.Attendre(1.5f); await b.FinImage();
            b.Vrai("il monte en voiture : le parapluie est rangé, les deux mains au volant", ouvert && c.Assis && P.Actuelle == Parapluie.Etape.Range && P.Possede && c.Mains[0].Manque < 0.05f && c.Mains[1].Manque < 0.05f, $"ouvert {ouvert}, assis {c.Assis}, {P.Actuelle}, mains à {c.Mains[0].Manque * 100f:0} et {c.Mains[1].Manque * 100f:0} cm");
            await b.Taper(Key.E); await b.Jusqua(() => !c.Assis && g.EnCours == EntreeSortie.Phase.Aucune && b.Joueur.enabled, 12f); await b.Attendre(0.5f); await b.Taper(Key.P); await b.Jusqua(() => P.Protege, 2f); await b.Attendre(0.5f); await b.FinImage(); b.Vrai("il en sort et le rouvre", P.Protege && Fantome() == "", $"{P.Actuelle} {Fantome()}");
        }
        finally { b.ToutRelacher(); Finir(); }
    }
}
