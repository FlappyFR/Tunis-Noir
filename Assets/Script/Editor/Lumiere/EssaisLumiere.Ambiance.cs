using UnityEngine;

public static partial class EssaisLumiere
{
    /// <summary>Clarté moyenne de ce que voit le joueur, de 0 à 1, dans la partie donnée de l'image (fractions de l'écran).</summary>
    internal static float Clarte(Banc b, Rect ou)
    {
        var rt = RenderTexture.GetTemporary(192, 108, 24, RenderTextureFormat.ARGB32); var avant = b.Oeil.targetTexture;
        var large = RenderTexture.GetTemporary(192, 108, 24, RenderTextureFormat.ARGBHalf); b.Oeil.targetTexture = large; b.Oeil.Render(); b.Oeil.targetTexture = avant; Graphics.Blit(large, rt); RenderTexture.ReleaseTemporary(large);
        var t = new Texture2D(192, 108, TextureFormat.RGB24, false); var act = RenderTexture.active; RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, 192, 108), 0, 0); t.Apply(); RenderTexture.active = act; RenderTexture.ReleaseTemporary(rt);
        float s = 0f; int n = 0;
        for (int x = (int)(ou.xMin * 192); x < (int)(ou.xMax * 192); x++) for (int y = (int)(ou.yMin * 108); y < (int)(ou.yMax * 108); y++) { s += t.GetPixel(x, y).grayscale; n++; }
        Object.DestroyImmediate(t);
        return s / Mathf.Max(1, n);
    }

    [Essai("LumAmbiance", 1360)]
    public static async Awaitable PiecesEtAmbiance(Banc b)
    {
        Vector3 p = SceneEssai.PieceSombre; var g = GameObject.Find("Coin lumière");
        var intrus = System.Array.FindAll(Physics.OverlapBox(SceneEssai.CoinLumiere + new Vector3(1f, 3f, 5f), new Vector3(13f, 2.6f, 8f)), c => !c.transform.IsChildOf(g.transform));
        b.Vrai("la place était libre", intrus.Length == 0, intrus.Length > 0 ? intrus[0].name : "");
        var zone = g.GetComponentInChildren<ZoneInterieure>(); var porte = zone.portes[0]; var lampe = zone.transform.parent.GetComponentInChildren<Light>(true);
        try
        {
            await b.Placer(p + new Vector3(0f, 0.05f, -5f), 0f); JeuNormal(true, 12.3f); await b.Attendre(1f);
            Color c = RenderSettings.ambientSkyColor.linear, s = RenderSettings.ambientGroundColor.linear; float Y(Color k) => 0.2126f * k.r + 0.7152f * k.g + 0.0722f * k.b;
            b.Egal("le sol rend 60 % du ciel", Y(s) / Y(c), 0.6f, 0.02f);
            b.Egal("dehors", ZoneInterieure.De(p + new Vector3(0f, 1f, -2f)), 0f, 0.001f); b.Egal("sur le seuil", ZoneInterieure.De(p + Vector3.up), 0.5f, 0.1f); b.Egal("au fond", ZoneInterieure.De(p + new Vector3(0f, 1f, 3f)), 1f, 0.001f);
            float saut = 0f, avant = 0f; for (float z = -2f; z < 3f; z += 0.05f) { float v = ZoneInterieure.De(p + new Vector3(0f, 1f, z)); saut = Mathf.Max(saut, Mathf.Abs(v - avant)); avant = v; }
            b.Vrai("passage sans saut", saut < 0.08f, saut);
            var corps = b.Joueur.GetComponentInChildren<SkinnedMeshRenderer>();
            b.Vrai("dehors, le joueur est éclairé par les lampes du dehors", (corps.renderingLayerMask & GroupesLumiere.Tous) == GroupesLumiere.Exterieur);
            b.OuvrirPlanche(640, 360, 3, 2); b.PhotoVue();
            await b.Placer(p + new Vector3(0.3f, 0.05f, 2f), 180f); await b.Attendre(2.5f);
            b.Vrai("dedans, par celles de la pièce", (corps.renderingLayerMask & GroupesLumiere.Tous) == GroupesLumiere.Interieur);
            b.Egal("l'image s'éclaircit de 0,8", ExpositionJeu.Lieu, ExpositionJeu.Interieur, 0.02f); b.PhotoVue();
            b.Vrai("porte fermée : rien ne passe", !zone.Ouverte && GroupesLumiere.Lire(lampe) == GroupesLumiere.Interieur);
            // La lampe, porte fermée puis ouverte, vue de la rue la nuit
            JeuNormal(true, 23f); lampe.enabled = true; await b.Attendre(1f); b.PhotoVue();
            await b.Placer(p + new Vector3(0f, 0.05f, -5f), 0f); await b.Attendre(2f); b.PhotoVue();
            var devant = new Rect(0.4f, 0.05f, 0.2f, 0.25f); float ferme = Clarte(b, devant);
            for (int i = 0; i < 90; i++) { porte.Pousser(100f); await b.Image(); } b.PhotoVue();
            b.Vrai("porte ouverte : la lampe éclaire la rue, avec une ombre", zone.Ouverte && GroupesLumiere.Lire(lampe) == GroupesLumiere.Tous && lampe.shadows != LightShadows.None);
            b.Note($"clarté devant la porte : {ferme:0.000} → {Clarte(b, devant):0.000}");
            await b.Placer(SceneEssai.RuelleBlanche + new Vector3(0f, 0.05f, -2f), 0f); JeuNormal(true, 12.3f); await b.Attendre(1f); b.PhotoVue();
            b.FermerPlanche("lum_ambiance");
        }
        finally { lampe.enabled = false; porte.Remettre(); JeuNormal(false); }
    }

}
