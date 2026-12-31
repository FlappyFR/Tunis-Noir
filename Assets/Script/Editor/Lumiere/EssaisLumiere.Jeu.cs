using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public static partial class EssaisLumiere
{
    private static float HeureDuSoleil(float hauteur) { JeuNormal(true, 12f); int j = Climat.JourDeLAnnee(40); double a = 13d, z = 19.5d; for (int i = 0; i < 30; i++) { double m = (a + z) * 0.5; if (Astres.Place(m, j).hauteur > hauteur) a = m; else z = m; } return (float)a; }
    private static Vector3 Terrain => SceneEssai.CoinLumiere + new Vector3(-6f, 0.05f, -45f);
    private static GameObject Mur(Transform g, Vector3 ou, Vector3 face, Vector3 taille) { var m = GameObject.CreatePrimitive(PrimitiveType.Cube); m.transform.SetParent(g); m.transform.SetPositionAndRotation(ou + Vector3.up * taille.y * 0.5f, Quaternion.LookRotation(face)); m.transform.localScale = taille; return m; }

    [Essai("LumEclairement", 1410)]
    public static async Awaitable EclairementDuJoueur(Banc b)
    {
        var g = new GameObject("Essai de l'éclairement").transform;
        try
        {
            await b.Placer(Terrain); JeuNormal(true, 12.3f); await b.Attendre(0.6f);
            b.Vrai("au soleil : plus de 0,8", Eclairement.Valeur > 0.8f && Eclairement.PartSoleil == 1f, $"{Eclairement.Valeur:0.00}");
            b.Egal("familiarité 40, au soleil : 12 m", Familiarite.Distance(40f) * Eclairement.Facteur, 12f, 0.6f);
            JeuNormal(true, 23f); await b.Attendre(0.6f);
            b.Vrai("la nuit, sans lampe : moins de 0,1", Eclairement.Valeur < 0.1f, $"{Eclairement.Valeur:0.00}");
            b.Egal("dans le noir : environ 5 m", Familiarite.Distance(40f) * Eclairement.Facteur, 5.2f, 0.4f);
            float noir = Eclairement.Valeur; int t = Eclairement.Tir; PoserLampe(g, Terrain + Vector3.right * 1.5f, Modele("Lampadaire récent")); await b.Attendre(2f);
            b.Vrai("sous un lampadaire : bien plus visible", Eclairement.Valeur > noir + 0.2f, $"{noir:0.00} puis {Eclairement.Valeur:0.00}");
            b.Vrai("sept rayons au plus, cinq fois par seconde", Eclairement.Tir - t <= 7 * 11, $"{Eclairement.Tir - t} en 2 s");
            Mur(g, Terrain + Vector3.right * 0.8f, Vector3.right, new Vector3(3f, 7f, 0.1f)); await b.Attendre(0.6f);
            b.Vrai("un mur entre la lampe et lui : de nouveau dans le noir", Eclairement.Valeur < noir + 0.05f, $"{Eclairement.Valeur:0.00}");
            b.Vrai("témoin : la certitude suit la lumière", SensMeteo.Certitude(10f, 30f, false, 0f, 0f, 0.43f) < SensMeteo.Certitude(10f, 30f, false) * 0.5f);
            float vue = Eclairement.VueDUnGarde(20f); b.Joueur.GetComponent<Telephone>(); b.Vrai("un garde voit moins loin dans le noir", vue < 10f, $"{vue:0.0} m au lieu de 20");
            Eclairement.Actif = false; await b.Attendre(0.3f); b.Egal("coupé : l'ancienne règle de la nuit revient", Eclairement.Facteur, 0.5f, 0.001f);
        }
        finally { Eclairement.Actif = true; Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumOmbrePortee", 1411)]
    public static async Awaitable OmbreQuiTrahit(Banc b)
    {
        var g = new GameObject("Essai de l'ombre").transform;
        try
        {
            GensDEssai.Vider(); await b.Placer(Terrain); JeuNormal(true, HeureDuSoleil(10f)); await b.Attendre(0.8f);
            float h = JourEtNuit.DeLaScene.Hauteur, voulue = b.Joueur.GetComponent<MoteurDeplacement>().Hauteur / Mathf.Tan(h * Mathf.Deg2Rad);
            b.Vrai("soleil à 10° : 9,9 m pour 1,75 m, à 5 % près", Mathf.Abs(h - 10f) < 0.4f && OmbrePortee.Existe && Mathf.Abs(OmbrePortee.Longueur / voulue - 1f) < 0.05f, $"{h:0.0}°, {OmbrePortee.Longueur:0.0} m, attendu {voulue:0.0}");
            Vector3 plat = Vector3.ProjectOnPlane(RenderSettings.sun.transform.forward, Vector3.up).normalized, cote = Vector3.Cross(Vector3.up, plat), ou = OmbrePortee.Tete;
            Vector3 garde = ou + cote * 6f; garde.y = b.Pos.y; Vector3 milieu = Vector3.Lerp(b.Pos, garde, 0.5f), face = (garde - b.Pos).normalized; Mur(g, milieu, face, new Vector3(2.6f, 3f, 0.2f)); 
            var p = GensDEssai.Passant(garde, Quaternion.LookRotation(cote).eulerAngles.y); var guet = p.gameObject.AddComponent<GuetDOmbre>(); int recu = 0; void Vu(GameObject q, Vector3 o) => recu++; OmbrePortee.Remarquee += Vu;
            for (float t = 0f; t < 2f; t += Time.deltaTime) { p.Aller(garde, 0f, 1f, cote); await b.Image(); }
            b.Vrai("de dos : il ne remarque rien", guet.Fois == 0);
            for (float t = 0f; t < 3f && guet.Fois == 0; t += Time.deltaTime) { p.Aller(garde, 0f, 1f, -cote); await b.Image(); }
            b.Vrai("de face : il remarque l'ombre sans voir le joueur", guet.Fois == 1 && recu == 1, $"{guet.Actuelle}, ombre {OmbrePortee.Existe}, soleil entre les nuages {CielMeteo.Passe:0.00}");
            b.OuvrirPlanche(960, 540, 2, 1); b.PhotoMonde(garde + cote * 4f + Vector3.up * 3f, Vector3.Lerp(b.Pos, ou, 0.5f), 70f);
            float loin = Vector3.Distance(p.transform.position, ou); await b.Jusqua(() => Vector3.Distance(p.transform.position, ou) < 2.2f, 8f);
            b.Vrai("puis il vient vérifier", Vector3.Distance(p.transform.position, ou) < 2.2f, $"de {loin:0.0} à {Vector3.Distance(p.transform.position, ou):0.0} m, {guet.Actuelle}"); b.PhotoMonde(garde + cote * 4f + Vector3.up * 3f, Vector3.Lerp(b.Pos, ou, 0.5f), 70f); b.FermerPlanche("lum_ombre_trahit");
            GensDEssai.Vider(); for (int i = 0; i < 5; i++) GensDEssai.Passant(b.Pos - plat * 4f + cote * (i - 2f) * 1.2f, 0f, 2f);
            var p2 = GensDEssai.Passant(garde, Quaternion.LookRotation(-cote).eulerAngles.y); var g2 = p2.gameObject.AddComponent<GuetDOmbre>();
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { p2.Aller(garde, 0f, 1f, -cote); await b.Image(); }
            b.Vrai("rue passante : une ombre de plus ne dit rien", g2.Fois == 0); OmbrePortee.Remarquee -= Vu;
            JeuNormal(true, 12.3f); await b.Attendre(0.5f); b.Vrai("à midi : trop courte pour trahir", !OmbrePortee.Existe, $"{OmbrePortee.Longueur:0.0} m");
        }
        finally { GensDEssai.Vider(); Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumEblouir", 1412)]
    public static async Awaitable Eblouir(Banc b)
    {
        try
        {
            GensDEssai.Vider(); await b.Placer(Terrain); JeuNormal(true, 23f); var q = GensDEssai.Blessable(Terrain + Vector3.forward * 4f, 180f, "Ébloui"); await b.Attendre(0.4f);
            var e = Ebloui.De(q.GetComponent<CorpsPNJ>()); Vector3 source = b.Pos + Vector3.up * 1.4f; e.Eblouir(source, null); float d = 0f; while (e.EnCours && d < 4f) { await b.Image(); d += Time.deltaTime; e.Eblouir(source, null); }
            b.Egal("ébloui pendant 2 s", d, 2f, 0.1f); float repos = 0f; while (!e.EnCours && repos < 9f) { await b.Image(); repos += Time.deltaTime; e.Eblouir(source, null); }
            b.Vrai("pas une deuxième fois avant 6 s", repos >= 5.95f && repos < 6.3f && e.Fois == 2, $"{repos:0.0} s"); b.Vrai("il ne reconnaît personne pendant ce temps", e.NeVoitRien);
            // Le soleil dans le dos du joueur
            GensDEssai.Vider(); JeuNormal(true, HeureDuSoleil(10f)); await b.Image(3); Vector3 vers = Vector3.ProjectOnPlane(-RenderSettings.sun.transform.forward, Vector3.up).normalized;
            var p = GensDEssai.Passant(Terrain - vers * 6f, Quaternion.LookRotation(vers).eulerAngles.y); Ebloui s = null; for (float t = 0f; t < 3f && (s == null || !s.Soleil); t += Time.deltaTime) { p.Aller(Terrain - vers * 6f, 0f, 1f, vers); p.Corps.Regard.Attirer(1, p.transform.position + vers * 8f + Vector3.up * 2.4f, 0.3f); await b.Image(); s = p.GetComponent<Ebloui>(); }
            b.Vrai("face au soleil bas : gêné", s != null && s.Soleil);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { p.Aller(Terrain - vers * 6f, 0f, 1f, -vers); await b.Image(); } b.Vrai("il se retourne : c'est fini", !s.Soleil);
            // Sortir du noir
            SourcesEblouissantes.Actif = false; s.Lumiere(false, true); await b.Attendre(2.2f); s.Lumiere(true, true); b.Vrai("de l'ombre au soleil : il plisse les yeux", s.SortDuNoir); await b.Attendre(1.1f); b.Vrai("une seconde seulement", !s.SortDuNoir); SourcesEblouissantes.Actif = true;
            // Pleins phares
            GensDEssai.Vider(); JeuNormal(true, 23f); Vector3 o = Terrain + new Vector3(0f, 0f, -12f); var h = await EssaisVoiture.Auto(b, o); h.GetComponent<LectureConduite>().PrendreLeContact(true); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Attendre(0.8f);
            Vector3 devant = h.transform.position + h.transform.forward * 18f; var x = GensDEssai.Passant(devant, h.transform.eulerAngles.y + 180f); h.GetComponent<EquipementVoiture>().Commander(true, 0, false); await b.Image(3); b.Appuyer(Key.L); await b.Image(2); b.ToutRelacher();
            var f = h.GetComponent<FeuxVehicule>(); for (float t = 0f; t < 1.5f; t += Time.deltaTime) { x.Aller(devant, 0f, 1f, -h.transform.forward); await b.Image(); }
            b.Note($"phares {f.Phares}, pleins {f.PleinsPhares}, éclairement de la personne {Eclairement.Chez(devant + Vector3.up * 1.6f, false):0.00}"); b.Vrai("pleins phares à 18 m, la nuit : ébloui", x.TryGetComponent<Ebloui>(out var ex) && ex.Fois > 0);
        }
        finally { SourcesEblouissantes.Actif = true; b.ToutRelacher(); GensDEssai.Vider(); JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumCompteur", 1413)]
    public static async Awaitable Compteur(Banc b)
    {
        var g = new GameObject("Immeuble d'essai").transform; float vitesse = Time.timeScale;
        try
        {
            GensDEssai.Vider(); JeuNormal(true, 21f); Vector3 o = Terrain; Mur(g, o + Vector3.forward * 1.5f, Vector3.forward, new Vector3(8f, 4f, 0.2f));
            var c = new GameObject("Compteur").AddComponent<CompteurElectrique>(); c.transform.SetParent(g); c.transform.SetPositionAndRotation(o + new Vector3(0f, 1.3f, 1.35f), Quaternion.Euler(0f, 180f, 0f)); c.taille = new Vector3(10f, 12f, 8f);
            var p = GensDEssai.Passant(o + new Vector3(3f, 0f, -2f), 0f, 12f); c.habitants.Add(p);
            var dedans = PoserLampe(g, o + new Vector3(2f, 0f, 0.8f), Modele("Café"), 3f); var rue = PoserLampe(g, o + new Vector3(-3f, 0f, -1f), Modele("Lampadaire récent")); var voisin = PoserLampe(g, o + new Vector3(14f, 0f, 0f), Modele("Café"), 3f);
            await b.Placer(o + new Vector3(0f, 0f, 0.55f), 0f); await b.Attendre(1f); b.Vrai("tout est allumé", dedans.Allumee && voisin.Allumee && (rue.Allumee || rue.EnPanne)); b.Vrai("le bouton est proposé", CompteurElectrique.Proche == c && CompteurElectrique.Message != "", CompteurElectrique.Message);
            b.Appuyer(Key.E); await b.Attendre(0.5f); b.Vrai("un appui court ne suffit pas", !c.Coupe); await b.Attendre(0.7f); b.ToutRelacher(); await b.Attendre(0.4f);
            b.Vrai("tenu une seconde : l'immeuble s'éteint, et rien d'autre", c.Coupe && !dedans.Allumee && voisin.Allumee && (rue.Allumee || rue.EnPanne)); b.Vrai("quelqu'un descend dans 20 à 60 s", c.Delai is >= 20f and <= 60f && c.Actuelle == CompteurElectrique.Etape.Attend, $"{c.Delai:0} s");
            await b.Placer(o + new Vector3(-6f, 0f, -6f), 45f); Time.timeScale = 4f; float t = 0f; while (c.Coupe && t < 90f) { await b.Image(); t += Time.deltaTime; } Time.timeScale = vitesse;
            b.Vrai("un habitant le remet, trajet compris", !c.Coupe && t >= c.Delai - 2f && t < c.Delai + 14f, $"{t:0} s, délai {c.Delai:0}, {c.Actuelle}, à {Vector3.Distance(p.transform.position, c.transform.position):0.0} m, {p.CurrentState}"); await b.Attendre(0.4f); b.Vrai("la lampe revient", dedans.Allumee);
            c.Basculer(b.Joueur.gameObject); await b.Image(2); c.Basculer(b.Joueur.gameObject); b.Vrai("deux fois cette nuit", c.FoisCetteNuit == 2, $"{c.FoisCetteNuit}");
            p.GetComponent<Sante>().enabled = true; c.habitants.Clear();
        }
        finally { Time.timeScale = vitesse; b.ToutRelacher(); GensDEssai.Vider(); Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumMoments", 1420)]
    public static async Awaitable Moments(Banc b)
    {
        var g = new GameObject("Essai des moments").transform;
        try
        {
            await b.Placer(Terrain); EssaisCiel.Mettre(Ciel.Canicule, 16f); await b.Attendre(0.5f);
            // Une rue en travers du soleil, un mur de 5 m du côté du soleil
            Vector3 s = Vector3.ProjectOnPlane(-RenderSettings.sun.transform.forward, Vector3.up).normalized, o = Terrain + new Vector3(0f, 0f, -45f); var rue = new GameObject("Rue").AddComponent<OmbreTrottoir>(); rue.transform.SetParent(g); rue.transform.SetPositionAndRotation(o, Quaternion.LookRotation(Vector3.Cross(Vector3.up, s))); (rue.longueur, rue.ecart) = (40f, 4f);
            Mur(g, o + s * 6f, s, new Vector3(44f, 6f, 0.3f)); await b.Image(3); int ombre = 0; for (int i = 0; i < 10; i++) { Vector3 but = rue.transform.TransformPoint(i % 2 == 0 ? 4f : -4f, 0f, i * 3f - 14f), va = OmbreTrottoir.Choisir(but, rue.transform.TransformPoint(0f, 0f, -18f)); if (Vector3.Dot(va - o, s) > 0f) ombre++; }
            b.Vrai("par 35 °C, au moins 7 sur 10 vont du côté à l'ombre", Meteo.Etat.temperature > 30f && ombre >= 7, $"{ombre} sur 10, {Meteo.Etat.temperature:0}°, ombre {rue.Ombre[0]:0.0} et {rue.Ombre[1]:0.0}");
            // Le port la nuit
            JeuNormal(true, 23f); await b.Attendre(0.4f); int lumieres = Object.FindObjectsByType<Light>().Length; var phare = new GameObject("Phare").AddComponent<PhareEtLamparos>(); phare.transform.SetParent(g); phare.transform.position = Terrain + new Vector3(60f, 25f, 60f); await b.Image(3);
            float a0 = phare.Angle, tour = 0f, avant = a0; while (tour < 5f) { await b.Image(); tour += Time.deltaTime; } float fait = Mathf.Repeat(phare.Angle - a0, 360f); b.Egal("le phare fait un tour en 10 s", tour * 360f / fait, 10f, 0.3f);
            b.Vrai("sans aucune vraie lumière", Object.FindObjectsByType<Light>().Length <= lumieres); b.Vrai("8 à 15 lamparos au large", phare.Lamparos is >= 8 and <= 15, $"{phare.Lamparos}");
            b.OuvrirPlanche(640, 360, 3, 1); b.PhotoMonde(Terrain + Vector3.up * 2f, phare.transform.position, 60f); b.PhotoMonde(phare.transform.position + Vector3.up * 3f, phare.transform.position + new Vector3(700f, -20f, 0f), 60f);
            JeuNormal(true, 12f); await b.Image(3); b.Egal("de jour, ils sont rentrés", phare.Lamparos, 0); JeuNormal(true, 22f);
            var m = new GameObject("Mariage"); m.SetActive(false); m.transform.SetParent(g); m.transform.position = Terrain + Vector3.forward * 12f; var r = m.AddComponent<RueDeMariage>(); m.SetActive(true); await b.Attendre(1.2f); b.Vrai("ses lampes sont allumées", m.GetComponentsInChildren<LampeVille>().All(l => l.Allumee));
            b.Egal("rue de mariage : une vraie lumière tous les 10 m", r.Lampes, 4); b.PhotoMonde(Terrain + new Vector3(0f, 1.8f, -12f), Terrain + new Vector3(0f, 3f, 12f), 60f); b.FermerPlanche("lum_moments");
            NuitDeVille.Match = true; await b.Image(3); float tele = Shader.GetGlobalFloat("_TeleMatch"); b.Vrai("soir de match : la même image dans les fenêtres et les cafés", tele >= 0f && Mathf.Abs(tele - LampeVille.Tele(123)) < 0.15f, $"{tele:0.00}"); NuitDeVille.Match = false; await b.Image(3); b.Egal("sinon chacun sa chaîne", Shader.GetGlobalFloat("_TeleMatch"), -1f, 0.001f);
        }
        finally { NuitDeVille.Match = false; Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }
}
