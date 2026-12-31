using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>La rue sous la pluie : qui sort, où l'on s'abrite, ce qu'on voit et ce qu'on entend (docs/METEO.md, partie 3).</summary>
public static class EssaisRueMeteo
{
    private const string G = "RueMeteo";
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static EtatMeteo E(Ciel c) => FicheMeteo.De(c).Etat(0f);
    private static HabitantMeteo Qui(RoleDeRue r) => Object.FindObjectsByType<HabitantMeteo>(FindObjectsInactive.Exclude).First(h => h.role == r);

    [Essai(G, 560)]
    public static async Awaitable QuiSort(Banc b)
    {
        var gens = new List<FichePNJ>();
        var g = new GameObject("Cent habitants");
        try
        {
            for (int i = 0; i < 100; i++) { var f = new GameObject("Habitant").AddComponent<FichePNJ>(); f.transform.SetParent(g.transform); f.NombrePersonnel = 7919 + i; gens.Add(f); }
            string Dehors(EtatMeteo e) => string.Join(" ", gens.Where(f => FrequentationMeteo.Sort(f, e)).Select(f => f.NombrePersonnel));
            int Combien(EtatMeteo e) => gens.Count(f => FrequentationMeteo.Sort(f, e));
            string pluie = Dehors(E(Ciel.Pluie));
            b.Egal("100 habitants sous la pluie : 40 dehors", Combien(E(Ciel.Pluie)), 40f, 5f);
            b.Vrai("toujours les mêmes", Dehors(E(Ciel.Pluie)) == pluie);
            foreach (var (c, combien) in new[] { (Ciel.GrandSoleil, 100), (Ciel.Couvert, 95), (Ciel.PluieFine, 75), (Ciel.Orage, 15), (Ciel.Deluge, 5), (Ciel.VentDeSable, 10) }) b.Egal(c.ToString(), Combien(E(c)), combien, 5f);
            b.Vrai("ceux de l'orage sortent aussi sous la pluie", Dehors(E(Ciel.Orage)).Split(' ').All(n => pluie.Contains(n)));
            foreach (var f in gens) f.Metier = Metier.Livreur;
            b.Egal("des livreurs sous la pluie", Combien(E(Ciel.Pluie)), 80f, 5f);
            foreach (var f in gens) { f.Metier = Metier.Aucun; f.Genre = TypeDePersonne.PersonneAgee; }
            b.Egal("des vieux sous l'orage", Combien(E(Ciel.Orage)), 0f, 0f);
            b.Egal("des vieux sous la pluie : comme les autres", Combien(E(Ciel.Pluie)), 40f, 5f);
            foreach (var f in gens) { f.Genre = TypeDePersonne.Adulte; f.AvecEnfant = true; }
            b.Egal("avec un enfant, sous l'orage", Combien(E(Ciel.Orage)), 0f, 0f);
            var fiche = FicheMeteo.De(Ciel.Canicule);
            b.Egal("canicule à 14 h : piétons", fiche.Etat(0f, 14d).pietons, 0.25f, 0.001f);
            b.Egal("voitures", fiche.Etat(0f, 14d).voitures, 0.7f, 0.001f);
            b.Egal("à 9 h : comme d'habitude", fiche.Etat(0f, 9d).pietons, 1f, 0.001f);
            b.Egal("à 23 h : plus de monde", fiche.Etat(0f, 23d).pietons, 1.3f, 0.001f);
            b.Egal("à 1 h aussi", fiche.Etat(0f, 25d).pietons, 1.3f, 0.001f);
            float saut = 0f; for (double h = 0d; h < 24d; h += 0.01d) saut = Mathf.Max(saut, Mathf.Abs(fiche.Etat(0f, h + 0.01d).pietons - fiche.Etat(0f, h).pietons));
            b.Vrai("aucun saut dans la journée", saut < 0.03f, saut);
        }
        finally { Object.DestroyImmediate(g); }
        await b.Image();
    }

    [Essai(G, 561)]
    public static async Awaitable CeQuIlsVoientEtEntendent(Banc b)
    {
        await b.Placer(Ici(2f, 0.05f, 20f), 0f);
        var a = GensDEssai.Blessable(Ici(5.5f, 0.2f, 90f), 180f, "Témoin").gameObject; var adr = a.GetComponent<Adrenaline>();
        bool Entend(float metres) { adr.RemettreANeuf(); Adrenaline.Tirer(a.transform.position + Vector3.back * metres, 150f * SensMeteo.Ouie, null); return adr.DernierDanger > 0f; }
        void Porte(string nom, float metres) => b.Vrai($"un tir s'entend à {metres:0} m {nom}", Entend(metres - 1f) && !Entend(metres + 1f), $"{150f * SensMeteo.Ouie:0.0} m");
        try
        {
            await EssaisPluie.Temps(b, Ciel.GrandSoleil);
            Porte("par beau temps", 150f);
            b.Egal("témoin à 10 m, de jour, par beau temps", SensMeteo.Certitude(10f, 40f, false), 85f, 0.1f);
            await EssaisPluie.Temps(b, Ciel.Orage, 22f);
            Porte("sous l'orage", 75f);
            SensMeteo.Tonner(1f); await b.Image();
            Porte("pendant le tonnerre", 23f);
            await b.Attendre(1.6f);
            Porte("une seconde et demie plus tard", 75f);
            SensMeteo.Tonner(4f); b.Vrai("un tonnerre à 4 km ne couvre rien", !SensMeteo.TonnerreEnCours);
            b.Vrai("il fait nuit", Reconnaissance.FaitNuit);
            b.Egal("témoin à 10 m, la nuit, sous l'orage", SensMeteo.Certitude(10f, ReglagesRue.ParDefaut.vue, true), 40f, 0.5f);

            // Le même calcul, par un vrai acte devant un vrai témoin
            GensDEssai.Vider();
            var victime = GensDEssai.Blessable(Ici(5.5f, 0.2f, 24f), 180f, "Victime");
            var temoin = GensDEssai.Blessable(Ici(5.5f, 0.2f, 30f), 180f, "Témoin");
            await b.Placer(Ici(5.5f, 0.2f, 20f), 0f); await b.Attendre(0.3f);
            GensDEssai.Balle(victime.Corps, ZoneDuCorps.Cuisse, 0, tireur: b.Arme.gameObject);
            var acte = LaRue.Journal.LastOrDefault(); var t = acte?.temoins.FirstOrDefault(x => x.qui == temoin.gameObject) ?? default;
            b.Vrai("un vrai témoin, à 10 m", t.qui != null, acte == null ? "aucun acte" : string.Join(", ", acte.temoins.Select(x => $"{x.qui.name} {x.certitude:0}")));
            // Sur le joueur, l'éclairement mesuré remplace la règle de la nuit (docs/LUMIERE.md, partie 9)
            b.Egal("sa certitude", t.certitude, (40f + ReglagesRue.ParDefaut.certitudeDeNuit) * Eclairement.Facteur, 2f);
        }
        finally { GensDEssai.Vider(); EssaisPluie.Rendre(); }
    }

    [Essai(G, 562)]
    public static async Awaitable ChacunSonAbri(Banc b)
    {
        var partis = new List<bool>();
        void Parti(PedestrianAI p, bool vu) => partis.Add(vu);
        FrequentationMeteo.Rentre += Parti;
        try
        {
            // Le joueur regarde tout le trottoir
            await b.Placer(Ici(2f, 0.05f, 6f), 0f);
            await EssaisPluie.Temps(b, Ciel.GrandSoleil);
            var gens = new List<PedestrianAI>();
            // Dix douillets et un têtu
            int n = 1; for (int i = 0; i < 11; i++)
            {
                while (FrequentationMeteo.Rang(n) < 0.5f == (i < 10)) n++;
                var p = GensDEssai.Passant(Ici(i % 2 == 0 ? 5.4f : -5.6f, 0.2f, 16f + i * 2.4f), 0f, 40f); p.name = i < 10 ? "Douillet " + i : "Têtu"; FichePNJ.De(p.gameObject).NombrePersonnel = n++; gens.Add(p);
            }
            await b.Attendre(1f);
            b.Egal("par beau temps, personne ne s'en occupe", gens.Count(p => p.TryGetComponent<PassantMeteo>(out _)), 0);
            Meteo.VerrouillerMeteo(Ciel.Pluie, "essai"); HeureJeu.Avancer(0.45d); // il pleut
            CarteAbri.Refaire();
            await b.Attendre(2.5f);
            b.Vrai("ils cherchent un abri dans les deux secondes", gens.Take(10).Count(p => p != null && p.TryGetComponent<PassantMeteo>(out var m) && m.Actuelle != PassantMeteo.Phase.Dehors) >= 9);
            b.Cliche("rue_abri", Ici(0f, 1.9f, 13f), Ici(5.2f, 1f, 21f), 62f);
            await b.Attendre(16f);
            var m = gens.Where(p => p != null).Select(p => p.GetComponent<PassantMeteo>()).ToList();
            int abrites = m.Count(x => x.Actuelle == PassantMeteo.Phase.Abrite), couverts = m.Count(x => x.Actuelle == PassantMeteo.Phase.Abrite && CarteAbri.Abrite(x.transform.position + Vector3.up * 1.75f));
            b.Vrai("dix douillets : tous à l'abri, en chemin ou rentrés", abrites + partis.Count + m.Count(x => x.Actuelle is PassantMeteo.Phase.Rentre or PassantMeteo.Phase.VaSAbriter) >= 10, string.Join(", ", m.Select(x => $"{x.name} {x.Actuelle}")));
            b.Vrai("la plupart sont arrivés", abrites >= 6, abrites); b.Egal("et bien au sec", couverts, abrites);
            b.Vrai("jamais plus de monde que de places", PointAbri.Tous.All(a => a.Occupees <= a.places));
            b.Vrai("le têtu continue sa promenade", gens[10].GetComponent<PassantMeteo>().Actuelle == PassantMeteo.Phase.Dehors);
            b.OuvrirPlanche(560, 480, 2, 1); b.PhotoMonde(Ici(0.5f, 1.8f, 15.5f), Ici(5.8f, 1.2f, 20f), 55f); b.PhotoMonde(Ici(1f, 1.8f, 27f), Ici(-6.6f, 1.2f, 31.5f), 55f); b.FermerPlanche("rue_sous_l_abri");
            // Ça se lève
            Meteo.VerrouillerMeteo(Ciel.GrandSoleil, "essai"); HeureJeu.Avancer(0.45d);
            await b.Attendre(12.5f);
            b.Egal("dix secondes après la pluie, l'abri est vide", PointAbri.Tous.Sum(a => a.Occupees), 0);
            b.Vrai("personne n'a disparu sous les yeux du joueur", partis.All(v => !v), partis.Count);
        }
        finally { FrequentationMeteo.Rentre -= Parti; GensDEssai.Vider(); Meteo.LibererMeteo(); EssaisPluie.Rendre(); }
    }

    [Essai(G, 563)]
    public static async Awaitable RentrerSansDisparaitre(Banc b)
    {
        int vus = 0, partis = 0; PedestrianAI dernier = null;
        void Parti(PedestrianAI p, bool vu) { partis++; if (vu) vus++; dernier = p; }
        FrequentationMeteo.Rentre += Parti;
        try
        {
            // Sous le sable, un auvent ne sert à rien : ils rentrent par la porte et par la ruelle
            await b.Placer(Ici(1f, 0.05f, 34f), -50f);
            await EssaisPluie.Temps(b, Ciel.VentDeSable);
            var gens = new List<PedestrianAI>(); int n = 1;
            foreach (var p in new[] { Ici(5.4f, 0.2f, 24f), Ici(5.6f, 0.2f, 16f), Ici(-5.8f, 0.2f, 33.4f), Ici(-6f, 0.2f, 52f) })
            {
                while (FrequentationMeteo.Rang(n) < 0.5f) n++;
                var x = GensDEssai.Passant(p, 0f, 60f); FichePNJ.De(x.gameObject).NombrePersonnel = n++; gens.Add(x);
            }
            float debut = Time.time;
            // Le joueur regarde la ruelle pendant qu'ils partent
            await b.Jusqua(() => partis >= 4, 26f);
            b.Vrai("les quatre rentrent", partis >= 3, $"{partis} en {Time.time - debut:0} s ; " + string.Join(", ", gens.Where(p => p != null).Select(p => $"{p.GetComponent<PassantMeteo>().Actuelle} {p.transform.position - SceneEssai.RueMeteo}")));
            b.Egal("jamais sous les yeux du joueur", vus, 0);
        }
        finally { FrequentationMeteo.Rentre -= Parti; GensDEssai.Vider(); EssaisPluie.Rendre(); }
    }

    [Essai(G, 564)]
    public static async Awaitable LesTroisHabitants(Banc b)
    {
        var vieux = Qui(RoleDeRue.VieuxMonsieur); var serveur = Qui(RoleDeRue.Serveur); var pecheur = Qui(RoleDeRue.Pecheur);
        // Sa place d'origine : un essai d'avant a pu la déplacer
        Vector3 chaise0 = (Vector3)typeof(HabitantMeteo).GetField("chaise0", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(vieux);
        try
        {
            await b.Placer(Ici(2f, 0.05f, 30f), 0f);
            // Une averse de deux heures, au milieu de la journée
            EssaisCiel.Mettre(Ciel.GrandSoleil, 11.9f); SolMouille.Secher();
            // Un essai d'avant a pu les envoyer se mettre à l'abri : ils reviennent d'abord à leur place
            await b.Jusqua(() => new[] { vieux, serveur, pecheur }.All(x => x.Actuelle == HabitantMeteo.Famille.Beau && x.GetComponent<Reconnaissance>().PosteImpose == null && x.GetComponent<Reconnaissance>().AuPoste) && Vector3.Distance(vieux.chaise.position, chaise0) < 0.02f, 25f);
            Climat.Imposer(HeureJeu.Jour, Ciel.Pluie, 12f, 2f); HeureJeu.Regler(HeureJeu.Jour, 12.45f);
            await b.Attendre(9f);
            float bouge = Vector3.ProjectOnPlane(vieux.chaise.position - chaise0, Vector3.up).magnitude;
            b.Egal("le vieux monsieur recule sa chaise d'un mètre, pas plus", bouge, 1f, 0.05f);
            b.Vrai("elle est au sec", CarteAbri.Abrite(vieux.chaise.position + Vector3.up * 0.6f));
            await b.Jusqua(() => serveur.Ranges == 3, 14f);
            b.Egal("le serveur a sauvé les trois nappes", serveur.Ranges, 3);
            pecheur.Annoncer();
            double fin = pecheur.FinAnnoncee;
            bool avant = Meteo.A(fin - 0.05d).pluie > 0.1f, apres = Meteo.A(fin).pluie < 0.1f && Meteo.A(fin + 0.5d).pluie < 0.1f;
            b.Vrai("le pêcheur annonce la fin de la pluie, sans se tromper", avant && apres, $"{fin % 24d:0.00} h : « {pecheur.DernierePhrase} »");
            await b.Jusqua(() => CarteAbri.Abrite(serveur.transform.position + Vector3.up * 1.75f) && CarteAbri.Abrite(pecheur.transform.position + Vector3.up * 1.75f), 10f);
            b.Vrai("le serveur et le pêcheur sont à l'abri", CarteAbri.Abrite(serveur.transform.position + Vector3.up * 1.75f) && CarteAbri.Abrite(pecheur.transform.position + Vector3.up * 1.75f), $"{serveur.transform.position - SceneEssai.RueMeteo} {pecheur.transform.position - SceneEssai.RueMeteo}");
            HeureJeu.Regler(HeureJeu.Jour, (float)(fin % 24d) + 0.05f); // ça s'arrête à l'heure dite
            await b.Attendre(1.5f);
            b.Vrai("à l'heure dite, il ne pleut plus", Meteo.Etat.pluie < 0.1f, Meteo.Etat.pluie);
            await b.Jusqua(() => serveur.Ranges == 0 && Vector3.Distance(vieux.chaise.position, chaise0) < 0.02f, 22f);
            b.Vrai("les nappes et la chaise retournent à leur place", serveur.Ranges == 0 && Vector3.Distance(vieux.chaise.position, chaise0) < 0.02f, $"{serveur.Ranges} rangées, chaise à {Vector3.Distance(vieux.chaise.position, chaise0):0.00} m");
        }
        finally { EssaisPluie.Rendre(); await b.Attendre(0.5f); vieux.chaise.position = chaise0; foreach (var o in serveur.aRanger) o.gameObject.SetActive(true); }
    }

    [Essai(G, 565)]
    public static async Awaitable ChaleurEtSable(Banc b)
    {
        var vieux = Qui(RoleDeRue.VieuxMonsieur); var serveur = Qui(RoleDeRue.Serveur); var pecheur = Qui(RoleDeRue.Pecheur);
        Vector3 chaise0 = vieux.chaise.position; int marques = 0;
        void Marque(Vector3 p, Vector3 v, float d) { if (d == 40f) marques++; }
        TracesMouillees.Pose += Marque;
        try
        {
            await b.Placer(Ici(2f, 0.05f, 30f), 0f);
            await EssaisPluie.Temps(b, Ciel.Canicule, 15f);
            await b.Jusqua(() => HabitantMeteo.ALOmbre(vieux.chaise.position) && marques >= 6, 15f);
            b.Vrai("il déplace sa chaise avec l'ombre", HabitantMeteo.ALOmbre(vieux.chaise.position), $"{vieux.chaise.position - chaise0}, soleil au départ : {!HabitantMeteo.ALOmbre(chaise0)}");
            b.Vrai("le serveur arrose le trottoir", marques >= 6, marques);
            await EssaisPluie.Temps(b, Ciel.VentDeSable, 13f);
            await b.Jusqua(() => pecheur.Ranges == 2 && serveur.verres.All(v => v.up.y < -0.9f), 20f);
            b.Egal("le pêcheur a rentré ses filets", pecheur.Ranges, 2);
            b.Vrai("les verres sont retournés", serveur.verres.All(v => v.up.y < -0.9f), string.Join(" ", serveur.verres.Select(v => v.up.y.ToString("0"))) + $" ; {serveur.Actuelle}, {serveur.Ranges} nappes, {serveur.transform.position - SceneEssai.RueMeteo} vers {serveur.GetComponent<Reconnaissance>().PosteImpose?.ou - SceneEssai.RueMeteo}, {serveur.GetComponent<Reconnaissance>().Actuelle}");
            await b.Jusqua(() => !PedestrianSpawner.VuParLeJoueur(vieux.transform.position + Vector3.up, vieux.transform) && vieux.transform.position.x - SceneEssai.RueMeteo.x > 8f, 14f);
            b.Vrai("« J'en ai vu des pires », puis il rentre", vieux.transform.position.x - SceneEssai.RueMeteo.x > 8f, $"{vieux.transform.position - SceneEssai.RueMeteo}");
        }
        finally
        {
            TracesMouillees.Pose -= Marque; EssaisPluie.Rendre(); await b.Attendre(0.5f);
            vieux.chaise.position = chaise0; foreach (var o in serveur.aRanger.Concat(pecheur.aRanger)) o.gameObject.SetActive(true);
        }
    }

    [Essai(G, 567)]
    public static async Awaitable LaFouleBaisse(Banc b)
    {
        // Une vraie population, comme dans la ville : un terrain, un bâtiment, dix passants
        Vector3 ici = new Vector3(-300f, 0f, -300f);
        var sol = Terrain.CreateTerrainGameObject(new TerrainData { heightmapResolution = 33, size = new Vector3(70f, 10f, 70f) }); sol.transform.position = ici - new Vector3(35f, 0f, 35f);
        var maison = GameObject.CreatePrimitive(PrimitiveType.Cube); maison.name = "Maison de la foule"; (maison.transform.position, maison.transform.localScale) = (ici + Vector3.up * 4f, new Vector3(9f, 8f, 9f));
        var habitants = Object.FindObjectsByType<PedestrianAI>(FindObjectsInactive.Exclude).Select(p => p.gameObject).Concat(Reconnaissance.Tous.Select(r => r.gameObject)).Distinct().ToArray(); foreach (var h in habitants) h.SetActive(false); // ils compteraient parmi les dix
        var g = new GameObject("Population"); g.SetActive(false);
        var so = new SerializedObject(g.AddComponent<PedestrianSpawner>());
        so.FindProperty("pedestrianPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab").GetComponent<PedestrianAI>();
        (so.FindProperty("terrain").objectReferenceValue, so.FindProperty("centerObject").objectReferenceValue, so.FindProperty("count").intValue, so.FindProperty("radius").floatValue) = (sol.GetComponent<Terrain>(), maison.transform, 10, 25f);
        so.ApplyModifiedPropertiesWithoutUndo();
        int vus = 0; void Parti(PedestrianAI p, bool vu) { if (vu) vus++; }
        FrequentationMeteo.Rentre += Parti;
        try
        {
            await b.Placer(ici + new Vector3(0f, 0.1f, -33f), 180f); // dos à la place
            await EssaisPluie.Temps(b, Ciel.GrandSoleil);
            var avant = new HashSet<PedestrianAI>(PedestrianAI.All);
            List<PedestrianAI> Foule() => PedestrianAI.All.Where(p => p != null && !avant.Contains(p)).ToList();
            string Qui() => string.Join(" ", Foule().Select(p => FichePNJ.De(p.gameObject).NombrePersonnel).OrderBy(n => n));
            g.SetActive(true); await b.Attendre(1f);
            b.Vrai("au soleil : dix passants", Foule().Count == 10, $"{Foule().Count}, déjà là : {string.Join(", ", avant.Select(p => p == null ? "parti" : p.name))}"); string tous = Qui();
            await EssaisPluie.Temps(b, Ciel.Pluie); await b.Jusqua(() => Foule().Count <= 4, 18f); await b.Attendre(1.5f);
            b.Egal("sous la pluie, il en reste quatre", Foule().Count, 4f, 1f); string tetus = Qui();
            await EssaisPluie.Temps(b, Ciel.GrandSoleil); await b.Attendre(2.5f);
            b.Vrai("au soleil, les mêmes reviennent", Qui() == tous, $"{Qui()} | {tous}");
            await EssaisPluie.Temps(b, Ciel.Pluie); await b.Jusqua(() => Qui() == tetus, 18f);
            b.Vrai("et ce sont toujours les mêmes têtus", Qui() == tetus, $"{Qui()} | {tetus}");
            b.Egal("personne n'a disparu sous les yeux du joueur", vus, 0);
        }
        finally
        {
            FrequentationMeteo.Rentre -= Parti; EssaisPluie.Rendre();
            foreach (var p in PedestrianAI.All.ToArray()) if (p != null && p.name.StartsWith("Pedestrian(Clone)")) Object.DestroyImmediate(p.gameObject);
            foreach (var h in habitants) if (h != null) h.SetActive(true);
            Object.DestroyImmediate(g); Object.DestroyImmediate(sol); Object.DestroyImmediate(maison);
        }
    }

    [Essai(G, 568)]
    public static async Awaitable SousLeMemeAbri(Banc b)
    {
        var nizar = Qui(RoleDeRue.Serveur).GetComponent<Reconnaissance>();
        try
        {
            await b.Placer(Ici(-6.4f, 0.2f, 29f), 0f);
            await EssaisPluie.Temps(b, Ciel.GrandSoleil);
            b.Egal("au soleil, rien de spécial", FrequentationMeteo.Rapprochement(nizar.Lien), 1f, 0f);
            await EssaisPluie.Temps(b, Ciel.Pluie); CarteAbri.Refaire();
            await b.Jusqua(() => FrequentationMeteo.Rapprochement(nizar.Lien) == 2f, 16f);
            float avant = nizar.Lien.valeur; nizar.Lien.parle = HeureJeu.Jour - 1; Familiarite.Parler(nizar.Lien);
            b.Egal("sous le même abri, parler rapproche deux fois plus", nizar.Lien.valeur - avant, ReglagesRue.ParDefaut.gainParole * 2f, 0.01f);
        }
        finally { EssaisPluie.Rendre(); LaRue.Oublier(); }
    }

    [Essai(G, 566)]
    public static async Awaitable PasMouilles(Banc b)
    {
        var mouille = b.Arme.GetComponentInParent<Mouille>() ?? Object.FindAnyObjectByType<Mouille>();
        var durees = new List<(Vector3 p, float d)>();
        void Marque(Vector3 p, Vector3 v, float d) => durees.Add((p, d));
        async Awaitable Avancer() { b.Appuyer(Key.W); await b.Attendre(1.4f); b.Relacher(Key.W); await b.Attendre(0.3f); }
        TracesMouillees.Pose += Marque;
        try
        {
            await b.Placer(Ici(9f, 0.2f, 9.6f), 0f);
            await EssaisPluie.Temps(b, Ciel.Pluie);
            CarteAbri.Refaire(); mouille.Eclabousser(1f);
            await Avancer();
            b.Vrai("dans la maison, ses pas restent 60 s", durees.Count >= 2 && durees.All(x => x.d == 60f), durees.Count);
            b.Cliche("rue_pas_mouilles", Ici(10.2f, 1.7f, 9.4f), Ici(9f, 0.2f, 11.4f), 50f);
            durees.Clear(); SolMouille.D.humidite = 1f;
            await b.Placer(Ici(5.4f, 0.2f, 60f), 0f); mouille.Eclabousser(1f);
            await Avancer();
            b.Egal("sous la pluie, on ne les voit pas", durees.Count, 0);
        }
        finally { TracesMouillees.Pose -= Marque; mouille.Remettre(); EssaisPluie.Rendre(); }
    }
}
