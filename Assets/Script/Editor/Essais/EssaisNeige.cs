using System.Linq;
using UnityEngine;

/// <summary>La nuit de la neige (docs/METEO.md, partie 8) : une seule fois, une trêve, la route blanche, les empreintes, le lendemain.</summary>
public static class EssaisNeige
{
    private const string G = "Neige";
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static void Finir() { Time.captureDeltaTime = 1f / 60f; GensDEssai.Vider(); LaRue.Oublier(); EssaisPluie.Rendre(); }
    /// <summary>Un jour d'hiver à cette heure, sans neige dans l'histoire.</summary>
    private static async Awaitable Hiver(Banc b, float heure, int jour = 40, Saison s = Saison.Hiver)
    {
        EssaisCiel.Mettre(Ciel.Nuageux, heure, jour, s); for (int j = 1; j <= 3; j++) Climat.Imposer(jour + j, Ciel.Nuageux);
        SolMouille.Secher(); Inondation.Vider(); ConsequencesMeteo.Oublier(); NuitDeNeige.Oublier(); Affrontement.Oublier(); await b.Image(2);
    }
    /// <summary>Il neige depuis tant d'heures, premiers flocons à 21 h.</summary>
    private static async Awaitable Nuit(Banc b, double depuis) { await Hiver(b, 21f); NuitDeNeige.Forcer(); HeureJeu.Avancer(depuis); await b.Image(3); }

    [Essai(G, 640)]
    public static async Awaitable UneSeuleNuit(Banc b)
    {
        double entraide = 0d; void Noter(Consequence c) { if (c.quoi == "nuit de la neige") entraide += c.entraide; }
        ConsequencesMeteo.ConsequenceMeteo += Noter;
        try
        {
            await b.Placer(Ici(2f, 0.05f, 60f), 0f);
            await Hiver(b, 10f, 40, Saison.Ete); NuitDeNeige.LancerNeige("essai"); HeureJeu.Avancer(14d); await b.Image(3);
            b.Vrai("en été : elle attend l'hiver", !NuitDeNeige.DejaTombee);

            await Hiver(b, 10f); bool premiere = NuitDeNeige.LancerNeige("essai"), seconde = NuitDeNeige.LancerNeige("encore"); await b.Image(2);
            b.Vrai("demandée une seule fois", premiere && !seconde && NuitDeNeige.CeSoir);
            b.Egal("l'application annonce une pluie fine", Climat.Calendrier.Jour(40).ciel, Ciel.PluieFine);
            HeureJeu.Regler(40, 20.9f); await b.Image(2); b.Vrai("rien avant 21 h", !NuitDeNeige.EnCours && Meteo.Etat.neige == 0f);
            HeureJeu.Avancer(0.15d); await b.Image(3); b.Vrai("à 21 h : les premiers flocons, entraide + 10", NuitDeNeige.EnCours && entraide == 10d, $"{entraide}");
            b.Egal("le réseau sature : deux barres", ConsequencesMeteo.BarresEnMoins, 2);

            // Une nuit entière, heure par heure ou d'un coup
            double d = NuitDeNeige.Quand;
            float Sol(double h) => NuitDeNeige.AuSol(d + h).trottoir * NuitDeNeige.Epaisseur;
            b.Vrai("0 à 4 cm en dix minutes réelles, puis elle tient", Mathf.Abs(Sol(2d) - 2f) < 0.01f && Mathf.Abs(Sol(4d) - 4f) < 0.01f && Mathf.Abs(Sol(10.9d) - 4f) < 0.01f);
            var e = Meteo.A(d + 5d);
            b.Vrai("la fiche de la nuit : -1°, 5 km/h, 600 m, × 1,4", Mathf.Abs(e.temperature + 1f) < 0.1f && Mathf.Abs(e.vent - 5f) < 3f && Mathf.Abs(e.visibilite - 600f) < 10f && Mathf.Abs(e.lumiere - 1.4f) < 0.05f && e.pluie == 0f, $"{e.temperature:0.0}° {e.vent:0.0} {e.visibilite:0} {e.lumiere:0.00}");
            b.Vrai("plus de monde à 3 h du matin, presque pas de voitures", Mathf.Abs(Meteo.A(d + 6d).pietons - 1.3f) < 0.01f && Mathf.Abs(Meteo.A(d + 6d).voitures - 0.3f) < 0.01f);
            b.Vrai("jamais plus froid que -1°, jamais de pluie", Enumerable.Range(0, 110).All(i => Meteo.A(d + i * 0.1d).temperature >= -1.01f && (i < 5 || Meteo.A(d + i * 0.1d).pluie < 0.01f)));
            var (route, trottoir, ombre) = NuitDeNeige.AuSol(Aube(d) + 2d);
            b.Vrai("à 10 h : la route d'abord, l'ombre en dernier", route < trottoir && trottoir < ombre && route < 0.15f, $"{route:0.00} {trottoir:0.00} {ombre:0.00}");
            HeureJeu.Regler(41, 12f); await b.Image(3);
            b.Vrai("à midi : plus rien, et la route comme avant", NuitDeNeige.Adherence == 1f && NuitDeNeige.Neige == 0f && !NuitDeNeige.EnCours);
            b.Vrai("le premier souvenir du quartier", ConsequencesMeteo.Souvenirs[0].nom == "la nuit de la neige", ConsequencesMeteo.Souvenirs[0].nom);

            // Elle ne revient jamais, même après une sauvegarde
            EtatTelephone.Enregistrer(); EtatTelephone.Charger(); await b.Image(2);
            b.Vrai("après une sauvegarde : déjà tombée, et refusée", NuitDeNeige.DejaTombee && !NuitDeNeige.LancerNeige("encore"));
            bool revenue = false; for (int i = 0; i < 20; i++) { HeureJeu.Avancer(12d); await b.Image(); revenue |= NuitDeNeige.EnCours; }
            b.Vrai("dix nuits plus tard : jamais revenue", !revenue);

            // Une mission en cours
            await Hiver(b, 20f); Meteo.VerrouillerMeteo(Ciel.Couvert, "mission d'essai"); NuitDeNeige.LancerNeige("essai"); HeureJeu.Regler(40, 20f); await b.Image(2); bool prevue = NuitDeNeige.DejaTombee;
            HeureJeu.Avancer(26d); await b.Image(3); b.Vrai("pendant une mission : elle attend", !prevue && !NuitDeNeige.DejaTombee);
            Meteo.LibererMeteo(); HeureJeu.Avancer(0.3d); await b.Image(3); if (!NuitDeNeige.EnCours) { HeureJeu.Avancer(24d); await b.Image(3); }
            b.Vrai("la mission finie : elle tombe", NuitDeNeige.DejaTombee);

            // Réveil
            await Hiver(b, 19f); NuitDeNeige.LancerNeige("essai"); if (!NuitDeNeige.CeSoir) { HeureJeu.Regler(41, 19f); await b.Image(2); }
            var tel = b.Joueur.GetComponent<Telephone>(); bool ok = tel.Attente.Commencer(12d, out string raison);
            await b.Jusqua(() => !tel.Attente.EnCours, 16f);
            b.Vrai("une attente s'arrête aux premiers flocons", ok && System.Math.Abs(HeureJeu.Heure - 21f) < 0.1f && NuitDeNeige.EnCours, $"{raison} {HeureJeu.Texte} « {tel.Attente.ArretePar} »");
        }
        finally { ConsequencesMeteo.ConsequenceMeteo -= Noter; if (Meteo.Verrouillee) Meteo.LibererMeteo(); Finir(); await b.Image(2); }
    }
    private static double Aube(double d) => (System.Math.Floor((d - 8d) / 24d) + 1d) * 24d + 8d;

    [Essai(G, 641)]
    public static async Awaitable LaTreve(Banc b)
    {
        try
        {
            await b.Placer(Ici(0f, 0.05f, 74f), 0f); await Nuit(b, 5d);
            var rival = GensDEssai.Blessable(Ici(0f, 0.05f, 84f), 180f, "Rival", 0.9f); var c = rival.gameObject.AddComponent<CombattantPNJ>(); await b.Image(3);
            c.Attaquer(b.Joueur.transform); await b.Attendre(0.5f);
            b.Vrai("aucun rival n'attaque : ils se regardent", c.Choix == Decision.Calme && c.Cible == null && NuitDeNeige.Treve);
            Adrenaline.Tirer(rival.transform.position, 60f, rival.gameObject); b.Vrai("un tir d'un autre ne la rompt pas", NuitDeNeige.Treve);
            Adrenaline.Tirer(b.Joueur.transform.position, 60f, b.Joueur.gameObject); b.Vrai("le joueur tire : c'est fini, mais il neige encore", !NuitDeNeige.Treve && NuitDeNeige.EnCours);
            c.Attaquer(b.Joueur.transform); b.Vrai("et on peut de nouveau l'attaquer", c.Cible != null);
            NuitDeNeige.Rompre(); GensDEssai.Vider(); await b.Image(2);
            // Le même acte, une nuit ordinaire et celle-là
            async Awaitable<float> Perte(bool neige)
            {
                if (neige) await Nuit(b, 5d); else await Hiver(b, 2f); LaRue.Oublier(); GensDEssai.Vider(); await b.Image(2);
                var v = GensDEssai.Blessable(Ici(0f, 0.05f, 80f), 180f, "Victime"); await b.Image(3);
                float recu = 0f; void Vu(ActeDeRue a) => recu = a.visibilite > 0f ? a.respect / a.visibilite : 0f;
                LaRue.PersonneTouchee += Vu;
                for (int i = 0; i < 3; i++) GensDEssai.Creer(Ici(-2f + 2f * i, 0.05f, 86f), 180f, "Témoin " + i); await b.Image(5);
                GensDEssai.Balle(v.GetComponent<CorpsPNJ>(), ZoneDuCorps.Crane, -1, 200f, null, b.Joueur.gameObject, GensDEssai.Glock); await b.Attendre(1f);
                LaRue.PersonneTouchee -= Vu; return recu;
            }
            float ordinaire = await Perte(false), cetteNuit = await Perte(true);
            b.Vrai("cette nuit-là, l'effet sur le respect est doublé", ordinaire < 0f && Mathf.Abs(cetteNuit / ordinaire - 2f) < 0.05f, $"{ordinaire:0.0} et {cetteNuit:0.0}");
        }
        finally { Finir(); await b.Image(2); }
    }

    [Essai(G, 642)]
    public static async Awaitable FreinerSurLaNeige(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -170f);
        try
        {
            await Hiver(b, 21f); var sec = await EssaisRouteMouillee.Mesurer(b, h, false);
            await Nuit(b, 5d); b.Egal("adhérence de la route blanche", NuitDeNeige.Adherence, 0.35f, 0.001f);
            var blanc = await EssaisRouteMouillee.Mesurer(b, h, false);
            b.Egal("on s'arrête 2,9 fois plus loin", blanc.arret / sec.arret, 2.86f, 2.86f * 0.08f);
            b.Vrai("deux traits derrière la voiture", EmpreintesNeige.NombreDePneus > 20, EmpreintesNeige.NombreDePneus);
            b.Vrai("personne ne dépasse 20 km/h", Mathf.Abs(NuitDeNeige.LimiteDesGens * 3.6f - 20f) < 0.01f);
            HeureJeu.Regler(41, 12f); await b.Image(5); var midi = await EssaisRouteMouillee.Mesurer(b, h, false);
            b.Egal("à midi, exactement comme avant", midi.arret / sec.arret, 1f, 0.01f);
            b.Vrai("les traces sont parties avec la neige", EmpreintesNeige.NombreDePneus == 0 && float.IsInfinity(NuitDeNeige.LimiteDesGens));
        }
        finally { EssaisVoiture.Ranger(b, h); Finir(); await b.Image(2); }
    }

    [Essai(G, 643)]
    public static async Awaitable LaVilleDescend(Banc b)
    {
        var jeune = Qui(RoleDeRue.VieuxMonsieur); var role = jeune.role;
        try
        {
            await b.Placer(Ici(0f, 0.05f, 28f), 0f); await Hiver(b, 23.5f); await b.Attendre(2f);
            int Allumees() => Object.FindObjectsByType<LumiereDeNuit>(FindObjectsInactive.Exclude).Count(l => l.name == "Fenêtre de chambre" && l.Allumee);
            int avant = Allumees(); await Nuit(b, 0.3d); await b.Attendre(3f); int debut = Allumees(); await Nuit(b, 2.5d); await b.Attendre(4f); int apres = Allumees();
            b.Vrai("une fenêtre s'allume, puis dix", avant == 0 && debut <= 5 && apres >= 10, $"{avant}, {debut}, {apres}");

            // Ses pas et ceux des autres
            await b.Placer(Ici(0f, 0.05f, 60f), 0f); int n0 = EmpreintesNeige.Total; b.Appuyer(UnityEngine.InputSystem.Key.W); await b.Attendre(5f); b.ToutRelacher(); int pas = EmpreintesNeige.Total - n0;
            b.Vrai("ses pas restent dans la neige", pas is >= 7 and <= 16 && EmpreintesNeige.Nombre >= pas, pas);
            for (int i = 0; i < 620; i++) EmpreintesNeige.Marcher(b.Moteur, Ici(-3f + i % 12 * 0.5f, 0.02f, 60f + i / 12 * 0.4f), Vector3.forward); await b.Image(3);
            b.Vrai("500 au plus, les plus anciennes d'abord", EmpreintesNeige.Nombre is > 450 and <= 500, EmpreintesNeige.Nombre);
            await b.Placer(Ici(5.8f, 0.2f, 20f), 0f); await b.Image(10); b.Vrai("aucune sous un toit", !NuitDeNeige.Sous(Ici(5.8f, 0.2f, 20f)));

            // Quelqu'un s'arrête, puis des boules
            await b.Placer(Ici(0f, 0.05f, 60f), 0f); await Nuit(b, 0.2d);
            for (int i = 0; i < 6; i++) GensDEssai.Passant(Ici(-3f + 1.2f * i, 0.05f, 66f + i % 3 * 2f), 180f);
            await b.Jusqua(() => JeuxDeNeige.Emerveilles > 0, 6f); b.Egal("quelqu'un s'arrête, la main ouverte", JeuxDeNeige.Emerveilles, 1);
            HeureJeu.Avancer(4d); int l0 = JeuxDeNeige.Lancees; await b.Jusqua(() => JeuxDeNeige.Lancees >= l0 + 4, 45f);
            b.Vrai("les boules de neige volent", JeuxDeNeige.Lancees >= l0 + 4, JeuxDeNeige.Lancees - l0); GensDEssai.Vider();

            // Trois chutes, sans se faire mal
            await b.Placer(Ici(0f, 0.05f, 6f), 0f); jeune.role = RoleDeRue.JeuneEnScooter; await Nuit(b, 4d);
            await b.Jusqua(() => jeune.Chutes >= 3, 40f); await b.Attendre(6f);
            var sante = jeune.GetComponent<EtatBlesse>();
            b.Vrai("il tombe trois fois, se relève, et n'a rien", jeune.Chutes == 3 && jeune.GetComponent<CorpsPNJ>().Debout && (sante == null || !sante.HorsDeCombat && sante.PeutAgir), $"{jeune.Chutes}, {jeune.GetComponent<CorpsPNJ>().Actuelle}, {(sante != null ? $"{sante.Actuel} agir {sante.PeutAgir}" : "")}, {jeune.GetComponent<Reconnaissance>().Actuelle}, à {(jeune.transform.position - Ici(0f, 0f, 0f))}, sous la neige {NuitDeNeige.Sous(jeune.transform.position)}");
        }
        finally { jeune.role = role; Finir(); await b.Image(2); }
    }
    private static HabitantMeteo Qui(RoleDeRue r) => Object.FindObjectsByType<HabitantMeteo>(FindObjectsInactive.Exclude).First(h => h.role == r);

    [Essai(G, 645)]
    public static async Awaitable LesTracesEtLeCadre(Banc b)
    {
        try
        {
            await b.Placer(Ici(-2f, 0.05f, 62f), 0f); await Nuit(b, 5d);
            int n0 = EmpreintesNeige.Total; for (int i = 0; i < 3; i++) GensDEssai.Passant(Ici(1f + i, 0.05f, 66f + i), 180f); await b.Attendre(6f); await b.Jusqua(() => EmpreintesNeige.Total - n0 > 10, 12f); int autres = EmpreintesNeige.Total - n0; // l'un d'eux s'arrête parfois pour regarder tomber la neige
            b.Vrai("les passants laissent aussi leurs pas", autres > 10, autres);
            b.Appuyer(UnityEngine.InputSystem.Key.W); await b.Attendre(6f); b.ToutRelacher(); await b.Attendre(0.5f);
            b.OuvrirPlanche(960, 540, 2, 2); b.PhotoMonde(b.Pos + new Vector3(0.8f, 1.7f, 1.2f), b.Pos + new Vector3(0f, 0f, -2.6f), 60f); b.PhotoMonde(Ici(2f, 2.2f, 58f), Ici(2f, 0f, 63f), 60f);

            // Une photo prise cette nuit-là : elle reste au mur du café, même effacée de l'album
            var image = new Texture2D(60, 80); for (int i = 0; i < 4800; i++) image.SetPixel(i % 60, i / 60, i / 60 < 40 ? Color.white : new Color(0.1f, 0.12f, 0.3f)); var jpg = image.EncodeToJPG(); Object.DestroyImmediate(image);
            var prise = new PhotoPrise { nom = "essai_neige", quand = HeureJeu.Total }; typeof(AlbumPhotos).GetMethod("Ajouter", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { prise, jpg, jpg }); AlbumPhotos.Supprimer(prise.nom);
            var cadre = Object.FindAnyObjectByType<CadreDuCafe>(); await b.Placer(Ici(0f, 0.05f, 60f), 180f); await b.Attendre(2.5f);
            b.Vrai("rien au mur pendant la nuit", NuitDeNeige.Photo != "" && !cadre.Montre);
            HeureJeu.Regler(41, 13f); await b.Attendre(3f); b.Vrai("le lendemain, la photo est au mur du café", cadre.Montre);
            b.PhotoMonde(Ici(10f, 1.7f, 91.4f), Ici(10f, 1.7f, 93.7f), 50f); b.FermerPlanche("neige_traces");
        }
        finally { Finir(); await b.Image(2); }
    }

    [Essai(G, 644)]
    public static async Awaitable PhotosDeLaNeige(Banc b)
    {
        try
        {
            await b.Placer(Ici(0f, 0.05f, 22f), 0f); await Nuit(b, 0.7d);
            b.OuvrirPlanche(960, 540, 2, 4);
            for (int i = 0; i < 6; i++) GensDEssai.Passant(Ici(-3f + 1.2f * i, 0.05f, 30f + i % 3 * 2.5f), 180f);
            await b.Attendre(5f); b.PhotoVue();
            HeureJeu.Avancer(4.5d); await b.Attendre(12f); b.PhotoVue();
            var f = GameObject.Find("Téléphone levé"); Vector3 t = f != null ? f.transform.position : Ici(0f, 1.4f, 30f);
            b.PhotoMonde(t + (f != null ? f.transform.right * 1.6f + f.transform.forward * 1.3f : new Vector3(1.6f, 0.4f, -3f)) + Vector3.up * 0.2f, t - Vector3.up * 0.25f, 50f);
            b.PhotoMonde(Ici(SceneEssai.Bonhomme.x - 2.4f, 1.7f, SceneEssai.Bonhomme.z + 3.6f), Ici(SceneEssai.Bonhomme.x, 1.0f, SceneEssai.Bonhomme.z + 1.2f), 45f);
            GensDEssai.Vider(); await b.Placer(Ici(-3f, 0.05f, 24f), 0f);
            HeureJeu.Regler(41, 8.2f); await b.Attendre(3f); b.PhotoVue();
            HeureJeu.Regler(41, 9.8f); await b.Attendre(3f); b.PhotoVue();
            HeureJeu.Regler(41, 11.9f); await b.Attendre(3f); b.PhotoVue();
            b.PhotoMonde(Ici(-4.2f, 1.5f, 22.4f), Ici(SceneEssai.TasDuCoin.x, 0.3f, SceneEssai.TasDuCoin.z), 40f);
            b.FermerPlanche("neige"); b.Vrai("photos prises", true);
        }
        finally { Finir(); await b.Image(2); }
    }
}
