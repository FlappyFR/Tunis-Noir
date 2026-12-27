using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le support du téléphone, collé sur le tableau de bord (docs/TELEPHONE.md, « En voiture »). Une forme simple, fabriquée ici là où le dit la fiche
/// du véhicule (contacts SupportTelephone et PiedDuSupport). Sa rotule tourne quand il cadre une photo.
/// Ajouté à la voiture que le joueur conduit. Aucun effet sur la conduite.
/// </summary>
[DisallowMultipleComponent]
public class SupportTelephone : MonoBehaviour
{
    // L'écran : 67,6 × 146,5 mm, à 4,1 mm devant le centre du téléphone
    private static readonly Vector3 Ecran = new Vector3(0.0676f, 0.1465f, -0.0041f);

    private Transform tete;
    private GameObject objet;
    private Renderer ecran;
    private Light lueur;
    private MaterialPropertyBlock bloc;
    private Vector3 centre;
    private Quaternion repos;
    private Vector2 tourne;

    /// <summary>Le téléphone est sur le support.</summary>
    public bool Pose { get; private set; }
    /// <summary>L'objet téléphone, posé ou dans la main. Null : dans la poche.</summary>
    public Transform Telephone => objet != null && objet.activeSelf ? objet.transform : null;
    /// <summary>Rotule tournée par sa main (photo) : degrés vers la droite, puis vers le haut.</summary>
    public Vector2 Rotule { get; set; }

    /// <summary>Celui de cette voiture. Null si sa fiche ne dit pas où le mettre.</summary>
    public static SupportTelephone De(Habitacle h)
    {
        if (h == null || h.Fiche == null || !h.AContact(ContactVehicule.SupportTelephone)) return null;
        return h.TryGetComponent(out SupportTelephone s) ? s : h.gameObject.AddComponent<SupportTelephone>();
    }

    private void Awake()
    {
        var h = GetComponent<Habitacle>();
        var f = h.Fiche.contacts.Find(c => c.contact == ContactVehicule.SupportTelephone);
        centre = f.point;
        repos = Quaternion.LookRotation(-f.normale, f.doigts);
        Vector3 pied = h.PointAuRepos(ContactVehicule.PiedDuSupport), rotule = centre + repos * new Vector3(0f, -0.012f, 0.028f);
        var noir = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Support du téléphone", color = new Color(0.035f, 0.035f, 0.038f) };
        noir.SetFloat("_Smoothness", 0.32f);
        // Une ventouse, un bras coudé, une rotule
        Vector3 haut = pied + Vector3.up * 0.030f;
        base_ = Morceau("Support du téléphone", transform, noir, m =>
        {
            Tube(m, pied - Vector3.up * 0.002f, pied + Vector3.up * 0.006f, 0.027f, 0.024f);
            Tube(m, pied + Vector3.up * 0.006f, haut, 0.014f, 0.0085f);
            Tube(m, haut - (rotule - haut).normalized * 0.004f, rotule, 0.0065f, 0.0065f);
        });
        tete = Morceau("Pince du téléphone", base_, noir, m =>
        {
            Boite(m, new Vector3(0f, -0.004f, 0.0095f), new Vector3(0.052f, 0.066f, 0.007f));
            Tube(m, new Vector3(0f, -0.012f, 0.012f), new Vector3(0f, -0.012f, 0.031f), 0.013f, 0.010f);
            foreach (float s in new[] { -1f, 1f })
            {
                Boite(m, new Vector3(s * 0.033f, 0.004f, 0.0085f), new Vector3(0.024f, 0.022f, 0.005f));
                Boite(m, new Vector3(s * 0.0395f, 0.004f, 0.0015f), new Vector3(0.0045f, 0.022f, 0.017f));
            }
            Boite(m, new Vector3(0f, -0.0775f, 0.004f), new Vector3(0.030f, 0.0045f, 0.018f));
            Boite(m, new Vector3(0f, -0.056f, 0.0095f), new Vector3(0.016f, 0.045f, 0.005f));
        });
        Orienter(1f);
    }
    private Transform base_;

    private static Transform Morceau(string nom, Transform parent, Material matiere, System.Action<List<CombineInstance>> forme)
    {
        var o = new GameObject(nom, typeof(MeshFilter), typeof(MeshRenderer)) { layer = parent.gameObject.layer };
        o.transform.SetParent(parent, false);
        var morceaux = new List<CombineInstance>();
        forme(morceaux);
        var m = new Mesh { name = nom };
        m.CombineMeshes(morceaux.ToArray(), true, true);
        m.RecalculateBounds();
        o.GetComponent<MeshFilter>().sharedMesh = m;
        o.GetComponent<MeshRenderer>().sharedMaterial = matiere;
        return o.transform;
    }

    private static void Boite(List<CombineInstance> m, Vector3 milieu, Vector3 taille) =>
        m.Add(new CombineInstance { mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"), transform = Matrix4x4.TRS(milieu, Quaternion.identity, taille) });

    // Un tube un peu conique, fermé aux deux bouts
    private static void Tube(List<CombineInstance> m, Vector3 a, Vector3 b, float ra, float rb)
    {
        const int N = 20;
        var p = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        Quaternion q = Quaternion.FromToRotation(Vector3.up, b - a);
        for (int i = 0; i <= N; i++)
        {
            Vector3 d = q * new Vector3(Mathf.Cos(i * Mathf.PI * 2f / N), 0f, Mathf.Sin(i * Mathf.PI * 2f / N));
            p.Add(a + d * ra); p.Add(b + d * rb); n.Add(d); n.Add(d);
            if (i < N) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 }); }
        }
        foreach (bool dessus in new[] { false, true })
        {
            int c = p.Count;
            p.Add(dessus ? b : a); n.Add(q * (dessus ? Vector3.up : Vector3.down));
            for (int i = 0; i <= N; i++) { p.Add(p[i * 2 + (dessus ? 1 : 0)]); n.Add(n[c]); if (i < N) t.AddRange(dessus ? new[] { c, c + 2 + i, c + 1 + i } : new[] { c, c + 1 + i, c + 2 + i }); }
        }
        var maille = new Mesh();
        maille.SetVertices(p); maille.SetNormals(n); maille.SetTriangles(t, 0);
        m.Add(new CombineInstance { mesh = maille, transform = Matrix4x4.identity });
    }

    // ------------------------------------------------------------------
    // Le téléphone
    // ------------------------------------------------------------------

    /// <summary>Place et orientation du téléphone sur le support, dans le repère de la voiture.</summary>
    public Pose Place => new Pose(centre, repos * Quaternion.Euler(-tourne.y, tourne.x, 0f));

    /// <summary>Un endroit de l'écran (0 à 1, depuis le coin en bas à gauche), dans le repère de la voiture. devant : à cette distance du verre.</summary>
    public Vector3 PointDeLEcran(Vector2 uv, float devant = 0f)
    {
        var p = Place;
        return p.position + p.rotation * new Vector3((uv.x - 0.5f) * Ecran.x, (uv.y - 0.5f) * Ecran.y, Ecran.z - devant);
    }

    /// <summary>L'objet apparaît, dans sa main ou sur le support.</summary>
    public void Montrer(Color coque)
    {
        var R = ReglagesTelephone.ParDefaut;
        if (objet == null)
        {
            objet = R.modele != null ? Instantiate(R.modele, tete, false) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            objet.name = "Téléphone sur son support";
            objet.transform.SetParent(tete, false);
            foreach (var c in objet.GetComponentsInChildren<Collider>()) Destroy(c);
            if (R.modele == null) objet.transform.localScale = new Vector3(0.0718f, 0.1502f, 0.0082f);
            var e = objet.transform.Find("Ecran");
            ecran = e != null ? e.GetComponent<Renderer>() : null;
            lueur = objet.GetComponentInChildren<Light>(true);
            bloc = new MaterialPropertyBlock();
        }
        objet.SetActive(true);
        if (R.modele != null && objet.TryGetComponent<Renderer>(out var r))
        {
            var b = new MaterialPropertyBlock();
            b.SetColor("_BaseColor", coque);
            r.SetPropertyBlock(b, 2);
            b.SetColor("_BaseColor", Color.Lerp(coque, Color.black, 0.25f));
            r.SetPropertyBlock(b, 0);
        }
        Eclairer(null, false);
    }

    public void Poser() { if (objet == null) return; Pose = true; objet.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); }
    /// <summary>Il le reprend : l'objet suit sa main.</summary>
    public void Prendre() => Pose = false;
    public void Tenir(Vector3 position, Quaternion rotation) { if (objet != null && !Pose) objet.transform.SetPositionAndRotation(position, rotation); }
    /// <summary>Dans sa poche.</summary>
    public void Retirer() { Pose = false; Rotule = Vector2.zero; if (objet != null) objet.SetActive(false); }

    public void Eclairer(Texture image, bool allume)
    {
        if (objet == null) return;
        var R = ReglagesTelephone.ParDefaut;
        if (ecran != null)
        {
            bloc.SetColor("_EmissionColor", Color.white * (allume ? R.luminosite : 0f));
            if (image != null) bloc.SetTexture("_EmissionMap", image);
            ecran.SetPropertyBlock(bloc);
        }
        if (lueur != null) { lueur.enabled = allume; lueur.intensity = R.lueur; }
    }

    private void Orienter(float part)
    {
        tourne = Vector2.Lerp(tourne, Rotule, part);
        var p = Place;
        tete.SetLocalPositionAndRotation(p.position, p.rotation);
    }

    private void Update() { if ((tourne - Rotule).sqrMagnitude > 0.0001f) Orienter(1f - Mathf.Exp(-Time.deltaTime / 0.08f)); }
}
