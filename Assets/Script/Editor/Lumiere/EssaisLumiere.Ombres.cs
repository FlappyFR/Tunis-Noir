using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static partial class EssaisLumiere
{
    [Essai("LumOmbres", 1340)]
    public static async Awaitable OmbresDuSoleil(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        JourEtNuit.Actif = true;
        GameObject mur = null, petit = null;
        try
        {
            // L'heure où le soleil est à 10°, le soir
            float heure = 12f; while (heure < 20f && CielTunis.Place(heure, Climat.JourDeLAnnee(1)).hauteur > 10.0) heure += 0.002f;
            HeureJeu.Regler(1, heure); await b.Image(3);
            var s = JourEtNuit.DeLaScene.Soleil;
            b.Egal("le soleil est à 10°", JourEtNuit.DeLaScene.Hauteur, 10f, 0.2f);
            // Un mur de 6 m, au milieu du vide : où tombe son sommet ?
            Vector3 ou = new Vector3(-150f, 0f, -150f), plat = Vector3.ProjectOnPlane(s.transform.forward, Vector3.up).normalized;
            mur = GameObject.CreatePrimitive(PrimitiveType.Cube); mur.transform.localScale = new Vector3(8f, 6f, 0.2f); mur.transform.SetPositionAndRotation(ou + Vector3.up * 3f, Quaternion.LookRotation(plat)); Physics.SyncTransforms();
            float longueur = 0f; foreach (var t in Physics.RaycastAll(ou + Vector3.up * 5.999f + plat * 0.11f, s.transform.forward, 100f).OrderBy(t => t.distance)) if (t.collider.gameObject != mur && t.point.y < 0.3f) { // le sol, pas un passant
                longueur = Vector3.ProjectOnPlane(t.point - ou, Vector3.up).magnitude; break; }
            b.Egal("un mur de 6 m donne une ombre de 34 m", longueur, 34f, 0.8f);
            b.Vrai("les bords doux suivent la qualité", s.GetUniversalAdditionalLightData().softShadowQuality == LumiereDuJeu.Qualite.bords);
            b.Egal("l'ombre s'efface sur les 15 derniers mètres", Urp.cascadeBorder * Urp.shadowDistance, 15f, 0.1f);
            // Un petit objet, près puis loin
            petit = GameObject.CreatePrimitive(PrimitiveType.Cube); petit.transform.localScale = Vector3.one * 0.2f; petit.transform.position = b.Oeil.transform.position + b.Oeil.transform.forward * 5f;
            Object.FindAnyObjectByType<PetitesOmbres>().Lire(); await b.Image(20 + PetitesOmbres.Nombre / 32);
            var r = petit.GetComponent<Renderer>();
            b.Vrai("à 5 m, il a son ombre", r.shadowCastingMode == ShadowCastingMode.On);
            petit.transform.position = b.Oeil.transform.position + b.Oeil.transform.forward * 40f; await b.Image(20 + PetitesOmbres.Nombre / 32);
            b.Vrai("à 40 m, il n'en a plus", r.shadowCastingMode == ShadowCastingMode.Off, $"{PetitesOmbres.Cachees} cachées sur {PetitesOmbres.Nombre}");
        }
        finally { if (mur != null) Object.Destroy(mur); if (petit != null) Object.Destroy(petit); JourEtNuit.Actif = false; HeureJeu.Regler(1, 10f); await b.Image(2); }
    }

    private static object Champ(object o, string nom) => o.GetType().GetField(nom, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(o);
    private static int Triangles(Mesh m) { long n = 0; if (m != null) for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return (int)n; }

    [Essai("LumVille", 1341)]
    public static async Awaitable OmbresDeLaVille(Banc b)
    {
        await SurLAvenue(b, 9f);
        // Les volumes de la ville : assez légers, et fidèles à leur bâtiment
        int n = 0, lourds = 0; long complet = 0, simple = 0; var ecarts = new System.Collections.Generic.List<(float e, string nom)>();
        foreach (var c in (System.Collections.IEnumerable)((System.Collections.IDictionary)Champ(AffichageVille.Active, "carres")).Values)
            foreach (var x in (System.Collections.IEnumerable)Champ(c, "batis"))
            {
                var d = (BatimentDuCarre)Champ(x, "d");
                if (d.bloc || d.simple == null || d.volume == null) continue;
                n++; int t = Triangles(d.volume); complet += Triangles(d.simple); simple += t; if (t > OutilOmbreSimple.TrianglesMaximum) lourds++;
                ecarts.Add((OutilOmbreSimple.Ecart(new[] { (d.simple, Matrix4x4.identity) }, new[] { (d.volume, Matrix4x4.identity) }), d.adresse));
            }
        b.Note(n == 0 ? "toute la ville est encore en blocs gris : rien à simplifier" : $"{n} bâtiments : {complet / n} triangles pour la version simple, {simple / n} pour le volume ; {lourds} au-dessus de 500 ; silhouette à plus de 15 cm : {ecarts.Count(e => e.e > OutilOmbreSimple.EcartMaximum)}, pire {ecarts.Max(e => e.e) * 100f:0} cm ({ecarts.OrderByDescending(e => e.e).First().nom})");
        using var m = new MesureLumiere(b);
        try
        {
            m.Photo("lum_ombre_volume"); AffichageVille.OmbreSimple = false; await b.Attendre(0.6f); m.Photo("lum_ombre_murs"); AffichageVille.OmbreSimple = true; await b.Attendre(0.6f);
            await m.Comparer("Ombres simplifiées des bâtiments, avenue, 9 h", v => AffichageVille.OmbreSimple = v, 3, 1f);
            var u = Urp; float loin = u.shadowDistance; await m.Comparer("Toutes les ombres du soleil, avenue, 9 h", v => u.shadowDistance = v ? loin : 0f, 3, 1f);
            var ssao = u.rendererDataList[0].rendererFeatures.First(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            await m.Comparer("Contact (SSAO), avenue, 9 h", v => ssao.SetActive(v), 3, 1f);
            var reglages = Champ(ssao, "m_Settings"); var noms = new[] { "Source", "Downsample", "AfterOpaque", "Samples", "BlurQuality" }; var avant = noms.Select(x => Champ(reglages, x)).ToArray();
            void Regler(params object[] v) { for (int i = 0; i < noms.Length; i++) { var f = reglages.GetType().GetField(noms[i], BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); f.SetValue(reglages, f.FieldType.IsEnum ? System.Enum.ToObject(f.FieldType, v[i]) : v[i]); } ssao.Create(); }
            try
            {
                Regler(1, false, false, 1, 0); await b.Image(20); m.Photo("lum_contact_avant");
                foreach (var (nom, points, flou, photo) in new[] { ("demi-taille, après les objets, points moyens", 1, 1, "moyen"), ("demi-taille, après les objets, peu de points", 2, 2, "peu") })
                {
                    Regler(0, true, true, points, flou); await b.Image(20); m.Photo("lum_contact_" + photo);
                    await m.Comparer("Contact, " + nom, v => ssao.SetActive(v), 2, 0.8f);
                }
            }
            finally { Regler(avant); ssao.SetActive(true); }
        }
        finally { AffichageVille.OmbreSimple = true; }
        b.Vrai("mesuré", true);
    }
}
