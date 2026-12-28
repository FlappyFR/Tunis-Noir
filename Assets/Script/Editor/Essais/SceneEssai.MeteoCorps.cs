using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Le café vitré, le carrelage et le climatiseur du faux quartier (docs/METEO.md, partie 6).</summary>
    public static readonly Vector3 CafeVitre = new Vector3(7.6f, 0.14f, 91f), Carreaux = new Vector3(-16f, 0.13f, 96f), BlocClimatiseur = new Vector3(7.35f, 3.4f, 40f);

    static partial void CorpsDuQuartier(Transform g)
    {
        var c = new GameObject("Corps et météo").transform; c.SetParent(g, false);
        var mur = MatiereRue("Façade blanche", "Enduit", 3f, new Color(1f, 0.98f, 0.94f)); var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f)); var gris = Matiere("Rideau", new Color(0.42f, 0.43f, 0.45f));
        // Une salle, une grande vitre sur la rue, l'entrée au fond
        float z = CafeVitre.z;
        new Maconnerie().Bloc(7.6f, 7.8f, 0f, 0.9f, z - 3f, z + 3f).Bloc(7.6f, 7.8f, 2.5f, 3.2f, z - 3f, z + 3f).Bloc(7.6f, 7.8f, 0.9f, 2.5f, z - 3f, z - 2.4f).Bloc(7.6f, 7.8f, 0.9f, 2.5f, z + 2.4f, z + 3f)
            .Bloc(7.8f, 12.8f, 0f, 3.2f, z - 3f, z - 2.8f).Bloc(7.8f, 12.8f, 0f, 3.2f, z + 2.8f, z + 3f).Bloc(12.6f, 12.8f, 0f, 3.2f, z - 2.8f, z + 1.2f).Bloc(12.6f, 12.8f, 2.4f, 3.2f, z + 1.2f, z + 2.8f)
            .Bloc(7.6f, 12.8f, 3.2f, 3.4f, z - 3f, z + 3f).Bloc(7.8f, 12.6f, 0f, 0.15f, z - 2.8f, z + 2.8f).Finir("Café vitré", c, mur);
        foreach (float d in new[] { -1.4f, 0.6f }) { Mobile(Rond("Guéridon", c, new Vector3(9.4f, 0.86f, z + d), 0.65f, 0.03f, Vector3.up, bois)); Mobile(Rond("Pied", c, new Vector3(9.4f, 0.5f, z + d), 0.06f, 0.7f, Vector3.up, bois)); }
        var lampe = new GameObject("Lampe du café").AddComponent<Light>(); lampe.transform.SetParent(c, false); lampe.transform.localPosition = new Vector3(10.4f, 2.8f, z);
        (lampe.type, lampe.range, lampe.intensity, lampe.color, lampe.shadows) = (LightType.Point, 8f, 6f, new Color(1f, 0.82f, 0.6f), LightShadows.None);
        var v = GameObject.CreatePrimitive(PrimitiveType.Quad); v.name = "Vitre du café"; Object.DestroyImmediate(v.GetComponent<Collider>());
        v.transform.SetParent(c, false); v.transform.SetLocalPositionAndRotation(new Vector3(7.7f, 1.7f, z), Quaternion.Euler(0f, 90f, 0f)); v.transform.localScale = new Vector3(4.8f, 1.6f, 1f);
        v.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.02f);
        v.AddComponent<VitreEmbuee>();
        // Douze mètres de carrelage
        Poser("Carrelage", c, Carreaux, new Vector3(12f, 0.04f, 12f), Matiere("Carrelage", new Color(0.62f, 0.78f, 0.82f))).AddComponent<SolLisse>();
        var bloc = Mobile(Bloc("Climatiseur", c, BlocClimatiseur, new Vector3(0.32f, 0.55f, 0.8f), gris)); bloc.gameObject.AddComponent<Climatiseur>();
    }
}
