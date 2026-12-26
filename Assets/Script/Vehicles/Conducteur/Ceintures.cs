using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Les sangles des deux ceintures avant : le modèle n'a que les fentes et les boucles. Une bande de tissu souple avec sa languette en métal,
/// recalculée quand elle bouge. Rangée le long du montant, elle se balance avec la voiture.
/// </summary>
[DefaultExecutionOrder(140)] // après le corps, avant ReponseCaisse
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class Ceintures : MonoBehaviour
{
    [SerializeField] private float largeur = 0.046f;
    [Tooltip("Ancrage du bas, près de la portière (côté gauche ; l'autre est son miroir).")] [SerializeField] private Vector3 ancrageBas = new Vector3(-0.755f, 0.30f, -0.545f);
    [Tooltip("Où pend la languette quand la ceinture est rangée, de l'ancrage du haut à celui du bas.")] [SerializeField] private float languetteRangee = 0.42f;
    [Tooltip("Combien la sangle rangée suit les mouvements.")] [SerializeField] private float mollesse = 0.18f;

    private const int Points = 40;

    private class Sangle
    {
        public int cote;
        public Transform objet, languette;
        public Mesh maillage;
        public Vector3 haut, bas, ecart, elan;
        public bool dessinee;
        public readonly Vector3[] trace = new Vector3[Points], face = new Vector3[Points];
    }

    private readonly Sangle[] sangles = new Sangle[2];
    private readonly List<Vector3> sommets = new List<Vector3>(), normales = new List<Vector3>();
    private readonly List<Vector2> uv = new List<Vector2>();
    private Habitacle habitacle;
    private ObjetsSuspendus suspendus;

    /// <summary>Balancement de la sangle rangée, en mètres, dans le repère de la voiture.</summary>
    public Vector3 Balancement(int cote) => sangles[cote]?.ecart ?? Vector3.zero;

    private void Start()
    {
        habitacle = GetComponent<Habitacle>();
        suspendus = GetComponent<ObjetsSuspendus>();
        Material tissu = Matiere("C406_BlackPlastic"), metal = Matiere("C406_Chrome");
        for (int c = 0; c < 2; c++)
        {
            var contact = c == 0 ? ContactVehicule.CeintureHauteGauche : ContactVehicule.CeintureHauteDroite;
            if (!habitacle.AContact(contact)) continue;
            var o = new GameObject(c == 0 ? "Ceinture_L" : "Ceinture_R", typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(transform, false);
            o.layer = gameObject.layer;
            var s = sangles[c] = new Sangle { cote = c, objet = o.transform, maillage = new Mesh { name = o.name }, haut = habitacle.PointAuRepos(contact), bas = Vector3.Scale(ancrageBas, new Vector3(c == 0 ? 1f : -1f, 1f, 1f)) };
            s.maillage.MarkDynamic();
            Preparer(s.maillage);
            o.GetComponent<MeshFilter>().sharedMesh = s.maillage;
            o.GetComponent<MeshRenderer>().sharedMaterial = tissu;
            var l = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(l.GetComponent<Collider>()); // jamais de collision ajoutée à la voiture
            l.name = "Languette";
            l.GetComponent<MeshRenderer>().sharedMaterial = metal;
            l.transform.SetParent(o.transform, false);
            l.transform.localScale = new Vector3(largeur * 1.15f, 0.035f, 0.004f);
            s.languette = l.transform;
        }
    }

    private void OnDestroy() { foreach (var s in sangles) if (s != null) Destroy(s.maillage); }

    private Material Matiere(string nom)
    {
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials) if (m != null && m.name.StartsWith(nom)) return m;
        return null;
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || suspendus == null) return;
        foreach (var s in sangles)
        {
            if (s == null) continue;
            Vector3 a = suspendus.Poussee + Vector3.up * 9.81f; a.y = 0f;
            bool avant = s.ecart.sqrMagnitude > 1e-8f || s.elan.sqrMagnitude > 1e-6f || !s.dessinee;
            int pas = Mathf.CeilToInt(dt / 0.01f);
            for (int i = 0; i < pas; i++)
            {
                s.elan += (a * mollesse - 60f * s.ecart - 4f * s.elan) * (dt / pas);
                s.ecart = Vector3.ClampMagnitude(s.ecart + s.elan * (dt / pas), 0.045f);
            }
            // Elle ne rentre pas dans le montant
            float dehors = s.cote == 0 ? -1f : 1f;
            if (s.ecart.x * dehors > 0.004f) { s.ecart.x = 0.004f * dehors; if (s.elan.x * dehors > 0f) s.elan.x *= -0.2f; }
            if (avant) Tracer(s);
        }
    }

    // Du haut vers la languette, puis vers le bas ; le milieu se balance
    private void Tracer(Sangle s)
    {
        s.dessinee = true;
        Vector3 interieur = new Vector3(s.cote == 0 ? 1f : -1f, 0f, 0f);
        for (int i = 0; i < Points; i++)
        {
            float t = i / (Points - 1f);
            s.trace[i] = Vector3.Lerp(s.haut, s.bas, t) + interieur * 0.006f + s.ecart * Mathf.Sin(t * Mathf.PI);
            s.face[i] = interieur;
        }
        Dessiner(s);
        int k = Mathf.RoundToInt(languetteRangee * (Points - 1));
        Vector3 long_ = (s.trace[k + 1] - s.trace[k - 1]).normalized;
        s.languette.SetLocalPositionAndRotation(s.trace[k] + interieur * 0.004f, Quaternion.LookRotation(interieur, -long_));
    }

    // ------------------------------------------------------------------
    // La bande de tissu
    // ------------------------------------------------------------------

    private static void Preparer(Mesh m)
    {
        // Deux faces : on la voit des deux côtés
        m.SetVertices(new Vector3[Points * 4]);
        var tri = new int[(Points - 1) * 12];
        for (int i = 0, k = 0; i < Points - 1; i++)
        {
            int a = i * 4;
            foreach (int v in new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5, a + 2, a + 3, a + 6, a + 3, a + 7, a + 6 }) tri[k++] = v;
        }
        m.SetTriangles(tri, 0, false);
    }

    private void Dessiner(Sangle s)
    {
        sommets.Clear(); normales.Clear(); uv.Clear();
        float longueur = 0f;
        for (int i = 0; i < Points; i++)
        {
            Vector3 suivant = s.trace[Mathf.Min(i + 1, Points - 1)], avant = s.trace[Mathf.Max(i - 1, 0)];
            Vector3 travers = Vector3.Cross((suivant - avant).normalized, s.face[i]).normalized * (largeur * 0.5f);
            Vector3 n = s.face[i];
            if (i > 0) longueur += (s.trace[i] - s.trace[i - 1]).magnitude;
            sommets.Add(s.trace[i] - travers + n * 0.0008f); sommets.Add(s.trace[i] + travers + n * 0.0008f);
            sommets.Add(s.trace[i] - travers - n * 0.0008f); sommets.Add(s.trace[i] + travers - n * 0.0008f);
            normales.Add(n); normales.Add(n); normales.Add(-n); normales.Add(-n);
            for (int k = 0; k < 4; k++) uv.Add(new Vector2(k % 2, longueur / largeur));
        }
        s.maillage.SetVertices(sommets); s.maillage.SetNormals(normales); s.maillage.SetUVs(0, uv);
        s.maillage.RecalculateTangents();
        s.maillage.RecalculateBounds(MeshUpdateFlags.Default);
    }
}
