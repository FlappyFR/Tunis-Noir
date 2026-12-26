using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Ce qu'une balle a touché : change le trou, la poussière et le bruit.</summary>
public enum MatiereTouchee { Pierre, Metal, Bois, Terre, Verre }

/// <summary>
/// Trous laissés par les balles. Chacun est projeté sur la surface : il épouse les arrondis, ne dépasse pas des bords,
/// et reste collé à ce qu'il a touché (voiture qui roule, portière arrachée, mannequin qui bascule).
/// Un nombre limité est gardé (réglages du tir) : le plus ancien disparaît.
///
/// La matière est devinée : voiture = métal, terrain = terre, et sinon d'après le nom du matériau
/// (« Bois », « Wood », « Metal », « Terre »...). Sans indice : béton.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class ImpactsDeBalles : MonoBehaviour
{
    private const string Materiau = "Impacts/Impacts";

    private class Trou
    {
        public DecalProjector projecteur;
        public Collider support;
        public Vector3 position;
        public Quaternion rotation;
    }

    private static ImpactsDeBalles instance;
    private readonly List<Trou> trous = new List<Trou>();
    private Material materiau;
    private int prochain;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null; // le projet ne recharge pas les scripts en entrant en Play

    /// <summary>Nombre de trous visibles (tests).</summary>
    public static int Nombre
    {
        get
        {
            int n = 0;
            if (instance != null) foreach (var t in instance.trous) if (t.projecteur.gameObject.activeSelf) n++;
            return n;
        }
    }

    /// <summary>Laisse un trou. normale : direction qui sort de la surface.</summary>
    public static void Laisser(Collider support, Vector3 point, Vector3 normale, MatiereTouchee matiere)
    {
        int maximum = ReglagesTir.ParDefaut.trousMaximum;
        // La terre se referme, le verre a ses propres fissures
        if (maximum <= 0 || support == null || matiere == MatiereTouchee.Terre || matiere == MatiereTouchee.Verre || normale == Vector3.zero) return;
        if (SurUneRoue(support, point)) return;
        if (instance == null)
        {
            instance = new GameObject("Trous de balles").AddComponent<ImpactsDeBalles>();
            instance.materiau = Resources.Load<Material>(Materiau);
            if (instance.materiau == null) Debug.LogWarning("Matériau des impacts de balles introuvable : Resources/" + Materiau);
        }
        if (instance.materiau != null) instance.Placer(maximum, support, point, normale.normalized, matiere);
    }

    /// <summary>Efface les trous d'un objet et de ses enfants (voiture réparée, mannequin remis à neuf).</summary>
    public static void Effacer(Transform objet)
    {
        if (instance == null) return;
        foreach (var t in instance.trous)
            if (t.support != null && t.support.transform.IsChildOf(objet)) Cacher(t);
    }

    // Un trou resterait immobile pendant que la roue tourne : on n'en laisse pas sur les pneus
    private static bool SurUneRoue(Collider support, Vector3 point)
    {
        var voiture = support.GetComponentInParent<CarController>();
        if (voiture == null) return false;
        for (int i = 0; i < voiture.WheelCount; i++)
        {
            var roue = voiture.GetWheelCollider(i);
            if (roue == null || !roue.enabled) continue;
            roue.GetWorldPose(out Vector3 centre, out _);
            Vector3 ecart = point - centre, essieu = roue.transform.right;
            float lateral = Vector3.Dot(ecart, essieu);
            if (Mathf.Abs(lateral) < 0.35f && (ecart - essieu * lateral).magnitude < roue.radius + 0.03f) return true;
        }
        return false;
    }

    private void Placer(int maximum, Collider support, Vector3 point, Vector3 normale, MatiereTouchee matiere)
    {
        // L'image contient 16 trous : 8 de béton (deux lignes), 4 de métal, 4 de matière tendre. Largeur réelle d'une case, en mètres
        int numero;
        float largeur;
        switch (matiere)
        {
            case MatiereTouchee.Metal: numero = Random.Range(8, 12); largeur = 0.041f * Random.Range(0.92f, 1.1f); break;
            case MatiereTouchee.Bois: numero = Random.Range(12, 16); largeur = 0.037f * Random.Range(0.92f, 1.08f); break;
            default: numero = Random.Range(0, 8); largeur = 0.064f * Random.Range(0.8f, 1.3f); break;
        }
        // Une forme de collision simplifiée (voiture, mannequin) n'est pas exactement sur la surface visible : on projette plus loin
        bool exacte = support is BoxCollider || (support is MeshCollider m && !m.convex);
        float profondeur = exacte ? 0.12f : 0.4f;

        var trou = Prendre(maximum);
        trou.support = support;
        Vector3 cote = Mathf.Abs(normale.y) > 0.9f ? Vector3.forward : Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(-normale, cote) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        trou.position = support.transform.InverseTransformPoint(point);
        trou.rotation = Quaternion.Inverse(support.transform.rotation) * rotation;

        var p = trou.projecteur;
        p.transform.SetPositionAndRotation(point, rotation);
        p.size = new Vector3(largeur, largeur, profondeur);
        p.uvScale = new Vector2(0.25f, 0.25f);
        p.uvBias = new Vector2(numero % 4 * 0.25f, (3 - numero / 4) * 0.25f);
        p.gameObject.SetActive(true);
    }

    private Trou Prendre(int maximum)
    {
        if (trous.Count < maximum)
        {
            // Une place libérée (objet détruit) sert d'abord
            foreach (var t in trous) if (!t.projecteur.gameObject.activeSelf) return t;
            var objet = new GameObject("Trou " + (trous.Count + 1));
            objet.SetActive(false);
            objet.transform.SetParent(transform, false);
            var projecteur = objet.AddComponent<DecalProjector>();
            projecteur.material = materiau;
            projecteur.pivot = Vector3.zero;       // centré sur la surface
            projecteur.drawDistance = 70f;         // au-delà, un trou est plus petit qu'un pixel
            projecteur.fadeScale = 0.85f;
            projecteur.startAngleFade = 70f;       // rien sur les faces de côté ni au dos
            projecteur.endAngleFade = 88f;
            var nouveau = new Trou { projecteur = projecteur };
            trous.Add(nouveau);
            return nouveau;
        }
        prochain %= trous.Count;
        return trous[prochain++];
    }

    private static void Cacher(Trou trou)
    {
        trou.support = null;
        trou.projecteur.gameObject.SetActive(false);
    }

    // Après les animations et la physique : les trous suivent leur support
    private void LateUpdate()
    {
        foreach (var t in trous)
        {
            if (!t.projecteur.gameObject.activeSelf) continue;
            if (t.support == null || !t.support.enabled || !t.support.gameObject.activeInHierarchy) { Cacher(t); continue; }
            if (t.support.gameObject.isStatic) continue;
            Transform s = t.support.transform;
            t.projecteur.transform.SetPositionAndRotation(s.TransformPoint(t.position), s.rotation * t.rotation);
        }
    }

    // ------------------------------------------------------------------
    // Matière
    // ------------------------------------------------------------------

    private static readonly (string mot, MatiereTouchee matiere)[] indices =
    {
        // Dans l'ordre : « sandstone » est une pierre avant d'être du sable
        ("concrete", MatiereTouchee.Pierre), ("beton", MatiereTouchee.Pierre), ("béton", MatiereTouchee.Pierre), ("stone", MatiereTouchee.Pierre),
        ("pierre", MatiereTouchee.Pierre), ("brick", MatiereTouchee.Pierre), ("brique", MatiereTouchee.Pierre), ("rock", MatiereTouchee.Pierre),
        ("wood", MatiereTouchee.Bois), ("bois", MatiereTouchee.Bois), ("plank", MatiereTouchee.Bois), ("planche", MatiereTouchee.Bois),
        ("bark", MatiereTouchee.Bois), ("trunk", MatiereTouchee.Bois), ("table", MatiereTouchee.Bois), ("mannequin", MatiereTouchee.Bois),
        ("metal", MatiereTouchee.Metal), ("métal", MatiereTouchee.Metal), ("steel", MatiereTouchee.Metal), ("acier", MatiereTouchee.Metal),
        ("iron", MatiereTouchee.Metal), ("tole", MatiereTouchee.Metal), ("tôle", MatiereTouchee.Metal),
        ("dirt", MatiereTouchee.Terre), ("terre", MatiereTouchee.Terre), ("soil", MatiereTouchee.Terre), ("mud", MatiereTouchee.Terre),
        ("grass", MatiereTouchee.Terre), ("herbe", MatiereTouchee.Terre), ("sand", MatiereTouchee.Terre), ("sable", MatiereTouchee.Terre),
        ("glass", MatiereTouchee.Verre), ("verre", MatiereTouchee.Verre), ("vitre", MatiereTouchee.Verre),
    };

    /// <summary>Matière d'une surface, d'après ce qu'elle est puis d'après le nom de son matériau.</summary>
    public static MatiereTouchee MatiereDe(Collider collider)
    {
        if (collider is TerrainCollider) return MatiereTouchee.Terre;
        if (collider.GetComponentInParent<BreakableGlass>() != null) return MatiereTouchee.Verre;
        if (collider.GetComponentInParent<CarController>() != null || collider.GetComponentInParent<DetachedPart>() != null) return MatiereTouchee.Metal;
        if (collider.sharedMaterial != null && Reconnaitre(collider.sharedMaterial.name, out var matiere)) return matiere;
        if (collider.TryGetComponent<Renderer>(out var rendu))
            foreach (var m in rendu.sharedMaterials)
                if (m != null && Reconnaitre(m.name, out matiere)) return matiere;
        return MatiereTouchee.Pierre;
    }

    private static bool Reconnaitre(string nom, out MatiereTouchee matiere)
    {
        foreach (var (mot, m) in indices)
        {
            if (nom.IndexOf(mot, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            matiere = m;
            return true;
        }
        matiere = MatiereTouchee.Pierre;
        return false;
    }
}
