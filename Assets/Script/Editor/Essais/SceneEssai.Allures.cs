using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Pentes de 20, 30 et 50°, escalier (marches de 18 cm), marches de 35 et 50 cm, plafond à 1,5 m.</summary>
    private static void Element02Allures()
    {
        var g = Groupe("Allures", new Vector3(40f, 0f, 0f));
        Pente(g, "Pente 20", new Vector3(0f, 0f, 0f), 20f, 14f);
        Pente(g, "Pente 30", new Vector3(5f, 0f, 0f), 30f, 10f);
        Pente(g, "Pente 50", new Vector3(10f, 0f, 0f), 50f, 8f);
        Escalier(g, "Escalier", new Vector3(16f, 0f, 0f), 16, 0.18f, 0.30f);
        Poser("Marche 35 cm", g, new Vector3(22f, 0f, 1f), new Vector3(3f, 0.34f, 2f));
        Poser("Marche 50 cm", g, new Vector3(27f, 0f, 1f), new Vector3(3f, 0.5f, 2f));
        Bloc("Plafond 1,5 m", g, new Vector3(33f, 1.6f, 4f), new Vector3(4f, 0.2f, 6f));
    }

    /// <summary>Rampe qui monte vers l'avant (z), dont le bas est à « pied ».</summary>
    private static GameObject Pente(Transform parent, string nom, Vector3 pied, float angle, float longueur)
    {
        var o = Bloc(nom, parent, Vector3.zero, new Vector3(4f, 1f, longueur), Matiere("Pente", new Color(0.55f, 0.52f, 0.46f)));
        var r = Quaternion.Euler(-angle, 0f, 0f);
        o.transform.localRotation = r;
        o.transform.localPosition = pied + r * new Vector3(0f, -0.5f, longueur * 0.5f);
        // Palier en haut
        float haut = Mathf.Sin(angle * Mathf.Deg2Rad) * longueur, loin = Mathf.Cos(angle * Mathf.Deg2Rad) * longueur;
        Poser(nom + " palier", parent, pied + new Vector3(0f, 0f, loin + 1.5f), new Vector3(4f, haut, 3f));
        return o;
    }

    private static Transform Escalier(Transform parent, string nom, Vector3 pied, int marches, float hauteur, float giron)
    {
        var e = new GameObject(nom).transform;
        e.SetParent(parent, false);
        e.localPosition = pied;
        for (int i = 0; i < marches; i++)
            Poser("Marche " + (i + 1), e, new Vector3(0f, 0f, (i + 0.5f) * giron), new Vector3(3f, (i + 1) * hauteur, giron), Matiere("Marche", new Color(0.62f, 0.6f, 0.56f)));
        Poser("Palier", e, new Vector3(0f, 0f, marches * giron + 1.5f), new Vector3(3f, marches * hauteur, 3f), Matiere("Marche", Color.gray));
        return e;
    }
}
