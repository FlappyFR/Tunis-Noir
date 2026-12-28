using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Le seuil de la boutique du pont, l'endroit où l'on filme les bottes, et le panneau des travaux (docs/METEO.md, partie 7).</summary>
    public static readonly Vector3 BoutiqueDuPont = new Vector3(7.35f, -0.85f, 196.3f), PlaceDesBottes = new Vector3(1.2f, 0f, 193.6f), PanneauDesTravaux = new Vector3(-5.6f, 0f, 196.5f);

    private static Vector3 AuSol(float x, float z, float plus = 0f) => new Vector3(x, Pente(z) + (Mathf.Abs(x) > 4f ? 0.14f : 0f) + plus, z);

    static partial void SuitesDuQuartier(Transform g)
    {
        var s = Groupe("Suites de la météo", Vector3.zero); s.SetParent(g, false); s.localPosition = Vector3.zero;
        var gris = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f)); var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f)); var caisse = Matiere("Caisse", new Color(0.62f, 0.47f, 0.28f)); var tissu = Matiere("Matelas", new Color(0.72f, 0.66f, 0.58f));
        var rouge = Matiere("Peinture rouge", new Color(0.70f, 0.07f, 0.06f)); var blanc = Matiere("Peinture blanche", new Color(0.92f, 0.92f, 0.90f)); var noir = Matiere("Vitrine noire", new Color(0.05f, 0.05f, 0.06f)); var vert = Matiere("Caoutchouc", new Color(0.05f, 0.24f, 0.10f));
        vert.SetFloat("_Smoothness", 0.82f);

        // La boutique du pont : le sol est 35 cm au-dessus du point bas
        Vector3 b = BoutiqueDuPont; float y = b.y;
        new Maconnerie().Bloc(7.25f, 9.6f, -1.6f, y, 194.6f, 197.9f).Bloc(9.4f, 9.6f, y, 2f, 194.6f, 197.9f).Bloc(7.25f, 9.4f, y, 2f, 194.6f, 194.85f).Bloc(7.25f, 9.4f, y, 2f, 197.65f, 197.9f)
            .Bloc(7.25f, 7.45f, y + 2.4f, 2f, 194.85f, 197.65f).Bloc(7.05f, 9.6f, 2f, 2.15f, 194.5f, 198f).Finir("Boutique du pont", s, MatiereRue("Façade ocre", "EnduitUse", 3f, new Color(1f, 0.86f, 0.66f)));
        var c = new GameObject("Commerce : la boutique du pont").AddComponent<Commerce>(); c.transform.SetParent(s, false); c.transform.localPosition = b;
        var stock = new GameObject("Stock").transform; stock.SetParent(c.transform, false);
        for (int i = 0; i < 9; i++) Mobile(Poser("Caisse", stock, new Vector3(1.55f - 0.02f * (i % 3), 0.33f * (i / 3), -1.05f + 0.55f * (i % 3) + 0.05f * (i / 3)), new Vector3(0.42f, 0.31f, 0.46f), caisse));
        c.stock = new[] { stock.gameObject };
        var r = new GameObject("Rideau de la boutique").transform; r.SetParent(s, false); r.SetLocalPositionAndRotation(new Vector3(7.2f, y + 2.4f, 196.25f), Quaternion.Euler(0f, -90f, 0f));
        c.rideau = r.gameObject.AddComponent<RideauDeFer>(); c.rideau.electrique = false; c.rideau.tablier = Mobile(Bloc("Tablier", r, new Vector3(0f, -1.2f, 0f), new Vector3(2.8f, 2.4f, 0.03f), gris));

        // Celui qui y vend du poisson attend plus haut dans la rue
        var vendeur = Figurant("Am Salah", "Am Mokhtar", "poisson_mokhtar", s, AuSol(6f, 180f), -90f, "un kilo de poisson", 12000);
        if (vendeur != null) c.vendeur = vendeur;

        // Le lendemain, les meubles sèchent dehors
        var m = Suite("Meubles à sécher", s, AuSol(-5.9f, 187f), SuiteMeteo.Boue, true);
        var matelas = Mobile(Poser("Matelas", m, new Vector3(-0.55f, 0.02f, 0f), new Vector3(0.18f, 1.9f, 0.9f), tissu)); matelas.localRotation = Quaternion.Euler(0f, 0f, -14f);
        var canape = new GameObject("Canapé").transform; canape.SetParent(m, false); canape.SetLocalPositionAndRotation(new Vector3(0.1f, 0f, -1.9f), Quaternion.Euler(0f, 78f, 0f));
        Mobile(Poser("Assise", canape, new Vector3(0f, 0.12f, 0f), new Vector3(1.7f, 0.32f, 0.75f), tissu)); Mobile(Poser("Dossier", canape, new Vector3(0f, 0.12f, -0.32f), new Vector3(1.7f, 0.75f, 0.16f), tissu)); foreach (float x in new[] { -0.8f, 0.8f }) Mobile(Poser("Bras", canape, new Vector3(x, 0.12f, 0f), new Vector3(0.14f, 0.5f, 0.75f), tissu));
        var tele = Mobile(Poser("Télévision", m, new Vector3(0.2f, 0f, 1.3f), new Vector3(0.8f, 0.5f, 0.07f), noir)); tele.localRotation = Quaternion.Euler(-12f, 65f, 0f);
        for (int i = 0; i < 2; i++) { var ch = new GameObject("Chaise retournée").transform; ch.SetParent(m, false); ch.SetLocalPositionAndRotation(new Vector3(0.35f, 0.45f, 2.3f + i * 0.7f), Quaternion.Euler(180f, 40f * i, 0f)); Mobile(Poser("Assise", ch, new Vector3(0f, 0.4f, 0f), new Vector3(0.4f, 0.04f, 0.4f), bois)); for (int k = 0; k < 4; k++) Mobile(Poser("Pied", ch, new Vector3(k % 2 == 0 ? -0.17f : 0.17f, 0f, k < 2 ? -0.17f : 0.17f), new Vector3(0.03f, 0.4f, 0.03f), bois)); }

        // Avant la visite, on repeint une seule rue, et on débouche ses bouches
        var v = Suite("Bordure repeinte", s, new Vector3(4f, 0f, 90f), SuiteMeteo.Visite, false);
        for (int i = 0; i < 22; i++) Mobile(Poser("Bordure", v, new Vector3(0f, -0.02f, (i - 11) * 1f), new Vector3(0.24f, 0.17f, 0.98f), i % 2 == 0 ? rouge : blanc));
        foreach (var e in g.GetComponentsInChildren<BoucheEgout>()) e.cortege = e.numero >= 3;

        // Puis un promoteur
        var a = Suite("Bientôt ici", s, new Vector3(7.02f, y + 1.35f, 196.25f), SuiteMeteo.Rachat, false); a.localRotation = Quaternion.Euler(0f, 90f, 0f);
        Mobile(Poser("Affiche", a, new Vector3(0f, -0.45f, 0f), new Vector3(1.7f, 0.9f, 0.02f), blanc));
        Ecrire(a, "VENDU\n<size=60%>BIENTÔT ICI : RÉSIDENCE\n« LES PIEDS AU SEC »</size>", new Vector3(0f, 0f, -0.02f), 0.036f, new Color(0.01f, 0.03f, 0.10f));

        // Le panneau des travaux, planté là depuis trois ans
        var p = new GameObject("Panneau des travaux").AddComponent<PanneauFlottant>(); p.transform.SetParent(s, false); p.transform.SetLocalPositionAndRotation(AuSol(PanneauDesTravaux.x, PanneauDesTravaux.z), Quaternion.Euler(0f, -30f, 0f));
        foreach (float x in new[] { -0.55f, 0.55f }) Mobile(Poser("Pied", p.transform, new Vector3(x, 0f, 0.03f), new Vector3(0.06f, 1.5f, 0.05f), bois));
        Mobile(Poser("Planche", p.transform, new Vector3(0f, 0.75f, 0f), new Vector3(1.5f, 0.95f, 0.03f), blanc)); Mobile(Poser("Bandeau", p.transform, new Vector3(0f, 1.52f, -0.004f), new Vector3(1.5f, 0.18f, 0.03f), rouge));
        Ecrire(p.transform, "TRAVAUX DES ÉGOUTS\n<size=75%>FIN DU CHANTIER : BIENTÔT</size>\n<size=55%>merci de votre patience</size>", new Vector3(0f, 1.1f, -0.025f), 0.025f, new Color(0.02f, 0.02f, 0.03f));

        // Le responsable en bottes neuves et son cameraman
        var o = new GameObject("Visite officielle").AddComponent<ResponsableEnBottes>(); o.transform.SetParent(s, false);
        o.place = Repere("Devant la boue", s, AuSol(PlaceDesBottes.x, PlaceDesBottes.z), Vector3.back);
        o.voiture = Repere("Derrière le coin", s, new Vector3(11f, Pente(193f) * 0.8f + 0.13f, 192f), Vector3.back);
        o.responsable = Figurant("Walid", "Un monsieur en bottes neuves", "responsable_bottes", s, o.voiture.localPosition, 180f, "", 0);
        o.cameraman = Figurant("Nizar", "Le cameraman", "cameraman_bottes", s, o.voiture.localPosition + new Vector3(1.1f, 0f, 0f), 180f, "", 0);
        o.caoutchouc = vert;
        var cam = new GameObject("Caméra d'épaule").transform; cam.SetParent(o.transform, false); o.camera_ = cam;
        Mobile(Poser("Corps", cam, new Vector3(0f, -0.07f, 0.02f), new Vector3(0.11f, 0.16f, 0.34f), noir)); Mobile(Rond("Objectif", cam, new Vector3(0f, 0.01f, 0.25f), 0.085f, 0.13f, Vector3.forward, noir)); Mobile(Poser("Viseur", cam, new Vector3(-0.09f, 0.03f, 0.08f), new Vector3(0.07f, 0.05f, 0.1f), noir));
        foreach (var x in new Object[] { c, p, o }) EditorUtility.SetDirty(x);
    }

    private static Transform Suite(string nom, Transform g, Vector3 place, SuiteMeteo quoi, bool crue)
    {
        var d = new GameObject(nom).AddComponent<DecorDeSuite>();
        d.transform.SetParent(g, false); d.transform.localPosition = place;
        (d.quoi, d.apresUneCrue) = (quoi, crue);
        return d.transform;
    }

    private static void Ecrire(Transform g, string texte, Vector3 place, float taille, Color couleur)
    {
        var t = new GameObject("Texte").AddComponent<TextMesh>();
        t.transform.SetParent(g, false); t.transform.localPosition = place;
        (t.text, t.fontSize, t.characterSize, t.color, t.anchor, t.alignment, t.richText) = (System.Text.RegularExpressions.Regex.Replace(texte, "<size=(\\d+)%>", x => $"<size={int.Parse(x.Groups[1].Value) * 48 / 100}>"), 48, taille, couleur, TextAnchor.MiddleCenter, TextAlignment.Center, true);
    }

    private static Reconnaissance Figurant(string prefab, string nom, string cle, Transform g, Vector3 place, float yaw, string vend, int prix)
    {
        var f = AssetDatabase.LoadAssetAtPath<GameObject>(FabriqueHabitants.Dossier + prefab + ".prefab");
        if (f == null) return null;
        var o = (GameObject)PrefabUtility.InstantiatePrefab(f, g);
        o.name = nom;
        o.transform.SetLocalPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
        var r = o.GetComponent<Reconnaissance>(); var s = new SerializedObject(r);
        s.FindProperty("cle").stringValue = cle; s.FindProperty("nom").stringValue = nom; s.FindProperty("vend").stringValue = vend; s.FindProperty("prix").intValue = prix; s.FindProperty("phraseDeVente").stringValue = ""; s.FindProperty("phraseGarde").stringValue = "";
        s.ApplyModifiedPropertiesWithoutUndo();
        return r;
    }
}
