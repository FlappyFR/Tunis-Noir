using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class EssaisLumiere
{
    internal static FicheLampe Modele(string nom) => AssetDatabase.LoadAssetAtPath<FicheLampe>($"Assets/Resources/Reglages/Lumiere/{nom}.asset");
    internal static LampeVille PoserLampe(Transform parent, Vector3 pied, FicheLampe f, float hauteur = 5.8f)
    {
        var o = new GameObject("Lampe d'essai"); o.SetActive(false); o.transform.SetParent(parent, false);
        o.transform.SetPositionAndRotation(pied + Vector3.up * hauteur, Quaternion.Euler(90f, 0f, 0f));
        var l = o.AddComponent<LampeVille>(); l.fiche = f; o.SetActive(true); return l;
    }

    [Essai("LumLampes", 1370)]
    public static async Awaitable TroisCentsLampes(Banc b)
    {
        JeuNormal(true, 12f); var (soir, matin) = LampeVille.Bornes(); JourEtNuit.Place(soir, HeureJeu.Jour, out float hs, out _); JourEtNuit.Place(matin, HeureJeu.Jour, out float hm, out _);
        b.Vrai("elles s'allument quand le soleil passe sous -2°", Mathf.Abs(hs + 2f) < 0.05f && Mathf.Abs(hm + 2f) < 0.05f && soir > matin, $"{HeureJeu.Ecrire(soir)} et {HeureJeu.Ecrire(matin)}");
        int panne = 0, hesite = 0; for (int i = 0; i < 30000; i++) { int k = LampeVille.NumeroDe(new Vector3(i % 173 * 25f, 6f, i / 173 * 14f)); if (k % 25 == 0) panne++; else if (k % 60 == 7) hesite++; }
        b.Vrai("une sur 25 en panne, une sur 60 hésite", Mathf.Abs(panne / 1200f - 1f) < 0.12f && Mathf.Abs(hesite / 480f - 1f) < 0.15f, $"{panne} et {hesite} sur 30 000");
        b.Egal("note d'un lampadaire à 10 m", GestionnaireLampes.Note(1f, 15f, 10f), 1.5f, 0.001f); b.Egal("à 60 m", GestionnaireLampes.Note(1f, 15f, 60f), 0.25f, 0.001f); b.Egal("enseigne à 8 m", GestionnaireLampes.Note(0.4f, 6f, 8f), 0.3f, 0.001f);

        var g = new GameObject("300 lampes").transform; Vector3 o = SceneEssai.CoinLumiere + new Vector3(0f, 0f, -14f);
        try
        {
            await b.Placer(o + new Vector3(0f, 0.05f, 0f), 90f); JeuNormal(true, soir + 0.05f);
            var ancien = Modele("Lampadaire ancien"); for (int i = 0; i < 300; i++) PoserLampe(g, o + new Vector3((i % 25 - 6) * 14f, 0f, (i / 25 - 6) * 14f + 4f), ancien);
            await b.Attendre(0.6f);
            int bonnes = LampeVille.Toutes.Count(l => !l.EnPanne), lit = LampeVille.Toutes.Count(l => l.Allumee);
            b.Vrai("la rue s'allume par morceaux", lit > bonnes * 0.25f && lit < bonnes * 0.75f, $"{lit} sur {bonnes} trois minutes après");
            JeuNormal(true, 23f); await b.Attendre(1.5f);
            b.Vrai("la nuit, toutes sauf les pannes", LampeVille.Toutes.All(l => l.Allumee != l.EnPanne));
            int max = 0; float saut = 0f; var avant = LampeVille.Toutes.ToDictionary(l => l, l => l.Lampe.Part);
            b.Appuyer(UnityEngine.InputSystem.Key.W);
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                await b.FinImage(); max = Mathf.Max(max, GestionnaireLampes.Reelles + GestionnaireLampes.Prioritaires);
                foreach (var l in LampeVille.Toutes) { saut = Mathf.Max(saut, Mathf.Abs(l.Lampe.Part - avant[l]) / Mathf.Max(0.001f, Time.deltaTime)); avant[l] = l.Lampe.Part; }
            }
            b.ToutRelacher();
            b.Vrai("jamais plus de 32 vraies", max <= 32 && max > 10, $"{max}, {GestionnaireLampes.AvecOmbres} avec ombre, {GestionnaireLampes.Simulees} simulées, {GestionnaireLampes.Lointaines} lointaines");
            b.Vrai("aucun changement de niveau d'un coup", saut <= 1f / GestionnaireLampes.Passage * 1.05f, saut);
            b.OuvrirPlanche(640, 360, 3, 2); b.PhotoVue();
            using (var m = new MesureLumiere(b))
            {
                m.Photo("lum_lampes");
                await m.Comparer("300 lampes : vraies, ombres et taches", v => GestionnaireLampes.Actif = v, 3, 0.8f);
            }

            // La plus proche, vraie puis simulée : la rue doit se ressembler
            var pres = LampeVille.Toutes.Where(l => l.Allumee).OrderBy(l => (l.transform.position - b.Pos).sqrMagnitude).First();
            await b.Placer(pres.transform.position + new Vector3(-7f, 0.05f - pres.transform.position.y, 0f), 90f); await b.Attendre(1f); b.PhotoVue(); var sol = new Rect(0.3f, 0.1f, 0.4f, 0.3f); float vraie = Clarte(b, sol);
            LumiereDuJeu.Qualite.vraies = 0; await b.Attendre(1f); b.PhotoVue(); float fausse = Clarte(b, sol); LumiereDuJeu.Qualite.vraies = 32;
            b.Vrai("de vraie à simulée, le sol garde sa clarté", Mathf.Abs(fausse - vraie) < 0.06f, $"{vraie:0.000} et {fausse:0.000}");
            // Cassée
            await b.Attendre(0.8f); LampeVille vue = null; void Voir(LampeVille l, Vector3 p) => vue = l; LampeVille.LampeCassee += Voir;
            pres.OnShot(pres.transform.position, Vector3.up); await b.Attendre(0.5f); b.PhotoVue();
            b.Vrai("une balle l'éteint, et l'événement part", !pres.Allumee && vue == pres && pres.EstCassee); LampeVille.LampeCassee -= Voir;
            Vector3 ou = pres.transform.position; EtatTelephone.Enregistrer(); Object.DestroyImmediate(pres.gameObject); EtatTelephone.Charger();
            pres = PoserLampe(g, new Vector3(ou.x, ou.y - 5.8f, ou.z), ancien); double fin = HeureJeu.Total;
            b.Vrai("toujours cassée après une sauvegarde", pres.EstCassee);
            HeureJeu.Avancer(71.5); await b.Attendre(0.4f); b.Vrai("cassée pendant trois jours", !pres.Allumee); HeureJeu.Avancer(1.0); await b.Attendre(0.4f); b.Vrai("réparée ensuite", pres.Allumee);
            // Courant d'un immeuble, gyrophare
            pres.SansCourant = true; await b.Attendre(0.4f); b.Vrai("sans courant", !pres.Allumee);
            var toit = new GameObject("Toit").AddComponent<Gyrophare>(); toit.transform.position = SceneEssai.StoreRouge + new Vector3(-4f, 1.6f, -3f); bool sirene = false; float debut = Time.time, retard = 0f; void Peut(Gyrophare x) { sirene = true; retard = Time.time - debut; } Gyrophare.SireneARetard += Peut;
            toit.Allumer(true); await b.Placer(SceneEssai.StoreRouge + new Vector3(0f, 0.05f, -6f), 0f); await b.Image(3); int tours = 0; bool clair = false; float t0 = Time.time;
            var lum = GameObject.Find("Gyrophare 1").GetComponent<Light>(); while (Time.time - t0 < 3.3f) { bool nord = lum.transform.forward.z > 0.9f; if (nord && !clair) tours++; clair = nord; await b.Image(); }
            for (int i = 0; i < 90 && lum.transform.forward.z < 0.95f; i++) await b.Image(); b.PhotoVue();
            b.Vrai("gyrophare : un tour par seconde", tours is 3 or 4, tours); b.Vrai("la sirène attend 3 s", sirene && retard >= 3f, retard); toit.Allumer(false); await b.Image(2); b.Vrai("éteint : plus de lueur", Gyrophare.Reels == 0);
            Gyrophare.SireneARetard -= Peut; Object.Destroy(toit.gameObject);
            b.FermerPlanche("lum_lampes_planche");
        }
        finally { (LumiereDuJeu.Qualite.vraies, LumiereDuJeu.Qualite.avecOmbres) = (32, 4); Object.Destroy(g.gameObject); GestionnaireLampes.Actif = GestionnaireLampes.Taches = true; JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumLampesCout", 1371)]
    public static async Awaitable CoutDesLampes(Banc b)
    {
        var g = new GameObject("300 lampes").transform; Vector3 o = SceneEssai.CoinLumiere + new Vector3(0f, 0f, -14f);
        try
        {
            await b.Placer(o + new Vector3(0f, 0.05f, 0f), 90f); JeuNormal(true, 23f); var ancien = Modele("Lampadaire ancien");
            for (int i = 0; i < 300; i++) PoserLampe(g, o + new Vector3((i % 25 - 6) * 14f, 0f, (i / 25 - 6) * 14f + 4f), ancien);
            await b.Attendre(1f);
            using (var m = new MesureLumiere(b))
            {
                var q = LumiereDuJeu.Qualite;
                await m.Comparer("dont 4 ombres", v => q.avecOmbres = v ? 4 : 0, 4, 0.9f); q.avecOmbres = 0;
                await m.Comparer("dont 32 vraies au lieu de 16, sans ombre", v => q.vraies = v ? 32 : 16, 4, 0.9f); q.vraies = 32; q.avecOmbres = 4;
                await m.Comparer("dont les taches au sol", v => GestionnaireLampes.Taches = v, 4, 0.9f);
            }
        }
        finally { (LumiereDuJeu.Qualite.vraies, LumiereDuJeu.Qualite.avecOmbres) = (32, 4); GestionnaireLampes.Taches = true; Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumCoin", 1372)]
    public static async Awaitable PhareAuCoin(Banc b)
    {
        // La voiture est derrière le mur du store, ses phares sur le côté de la pièce ; le joueur ne voit que ce côté
        Vector3 o = SceneEssai.StoreRouge; var h = await EssaisVoiture.Auto(b, o + new Vector3(-0.6f, 0.06f, 3.4f));
        h.transform.rotation = Quaternion.Euler(0f, 90f, 0f); Physics.SyncTransforms();
        try
        {
            await b.Placer(o + new Vector3(3.6f, 0.05f, -8f), 14f); JeuNormal(true, 23f);
            var e = h.GetComponent<EquipementVoiture>(); e.Commander(false, 0, false); await b.Attendre(1.5f); var mur = new Rect(0.35f, 0.35f, 0.45f, 0.35f);
            b.OuvrirPlanche(960, 540, 2, 1); b.PhotoVue(); float sans = Clarte(b, mur);
            e.Commander(true, 0, false); h.GetComponent<LectureConduite>().PrendreLeContact(true); await b.Attendre(1.2f); b.PhotoVue(); b.FermerPlanche("lum_coin");
            var vraie = System.Array.Find(Object.FindObjectsByType<Light>(), l => l.name.StartsWith("Lumière de voiture") && l.enabled && l.shadows != LightShadows.None);
            Vector3 oeil = b.Oeil.transform.position; bool cachee = Physics.Linecast(oeil, h.transform.position + Vector3.up * 0.8f, out var q) && !q.transform.IsChildOf(h.transform);
            b.Vrai("la voiture est cachée", cachee); b.Vrai("son phare est une vraie lumière avec ombre", vraie != null); b.Vrai("on voit sa lumière avant elle", Clarte(b, mur) > sans + 0.02f, $"{sans:0.000} → {Clarte(b, mur):0.000}");
        }
        finally { Object.Destroy(h.gameObject); JeuNormal(false); await b.Image(2); }
    }
}
