using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// À 50 km/h une roue fait 47° entre deux images : elle semble hachée, ou tourner à l'envers. Au-dessus de 20 km/h, la jante laisse donc la place à
/// 12 positions tournées de sa propre photo, prise une seule fois par modèle. Chaque roue suit sa vraie rotation : bloquée au frein à main, elle est nette ;
/// si elle patine à l'arrêt, elle est floue. La rotation vient de LectureConduite.Roue : celle de la physique s'emballe dès qu'on accélère.
/// Pneu, disque et étrier ne changent pas. Posé sur tous les véhicules par EnterableVehicle.
/// </summary>
[DefaultExecutionOrder(120)] // après la place des roues
[RequireComponent(typeof(CarController), typeof(LectureConduite))]
[DisallowMultipleComponent]
public class RoueFloue : MonoBehaviour
{
    public static bool Actif { get; set; } = true;

    private class Photo { public RenderTexture couleur, relief; public float rayon, metal, lisse; }
    private class Roue
    {
        public Transform modele;
        public WheelCollider physique;
        public readonly List<Renderer> jante = new List<Renderer>();
        public Photo photo;
        public Transform disque;
        public Renderer rendu;
        public MaterialPropertyBlock bloc = new MaterialPropertyBlock();
        public Vector3 centre, axe, haut; // repère du modèle
        public float tour, angle;
        public bool aDroite;
        public bool floue;
    }

    // Rangées par modèle de roue, et non par maillage : chaque voiture a sa propre copie du sien, pour pouvoir se déformer
    private static readonly Dictionary<string, Photo> photos = new Dictionary<string, Photo>();
    /// <summary>Photos gardées en mémoire (tests).</summary>
    public static int NombreDePhotos => photos.Count;
    private static Mesh carre;
    private static Material matiere;
    private Roue[] roues;
    private CarController voiture;
    private LectureConduite conduite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre()
    {
        Actif = true;
        foreach (var p in photos.Values) { CoreUtils.Destroy(p.couleur); CoreUtils.Destroy(p.relief); }
        photos.Clear();
    }

    /// <summary>Angle de flou de cette roue, en degrés (0 = nette).</summary>
    public float Angle(int i) => roues != null && i < roues.Length && roues[i] != null && roues[i].floue ? roues[i].angle : 0f;
    /// <summary>Angle dont la jante a semblé tourner à la dernière image, en degrés (jamais en arrière quand elle avance).</summary>
    public float Pas(int i) => roues != null && roues[i] != null ? pas[i] : 0f;
    private float[] pas;

    private void Awake() { voiture = GetComponent<CarController>(); conduite = GetComponent<LectureConduite>(); }
    private void OnDisable() { if (roues != null) foreach (var r in roues) if (r != null) Montrer(r, false); }

    private void Preparer()
    {
        roues = new Roue[voiture.WheelCount];
        pas = new float[roues.Length];
        // Le milieu de la voiture d'après ses roues : l'origine du modèle n'est pas toujours centrée
        float gauche = float.PositiveInfinity, droite = float.NegativeInfinity;
        for (int i = 0; i < roues.Length; i++) if (voiture.GetWheelCollider(i) is { } c) { float x = Cote(c); gauche = Mathf.Min(gauche, x); droite = Mathf.Max(droite, x); }
        for (int i = 0; i < roues.Length; i++)
        {
            var m = voiture.GetWheelMesh(i);
            var w = voiture.GetWheelCollider(i);
            if (m == null || w == null) continue;
            var r = new Roue { modele = m, physique = w, aDroite = Cote(w) > (gauche + droite) * 0.5f };
            Vector3 dehors = Axe(w) * (r.aDroite ? 1f : -1f);
            r.axe = m.InverseTransformDirection(dehors).normalized;
            r.haut = Vector3.Cross(r.axe, Mathf.Abs(r.axe.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            r.centre = Vector3.zero;
            Trier(r, w.radius);
            if (r.jante.Count > 0) roues[i] = r;
        }
    }

    private float Cote(WheelCollider w) => transform.InverseTransformPoint(w.transform.TransformPoint(w.center)).x;

    // La jante : ce qui est assez grand sans être le pneu, ou assez en dehors (les écrous). Le moyeu et le disque de frein restent en vrai.
    private void Trier(Roue r, float rayon)
    {
        var tous = new List<(Renderer r, float large, float dehors, Bounds b)>();
        foreach (var x in r.modele.GetComponentsInChildren<MeshRenderer>(true))
        {
            var f = x.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) continue;
            var b = Dans(r.modele, x, f.sharedMesh.bounds);
            Vector3 a = new Vector3(Mathf.Abs(r.axe.x), Mathf.Abs(r.axe.y), Mathf.Abs(r.axe.z));
            Vector3 t = Vector3.Scale(b.size, r.modele.lossyScale);
            float large = Mathf.Max(t.x * (1f - a.x), t.y * (1f - a.y), t.z * (1f - a.z));
            tous.Add((x, large, Vector3.Dot(b.center, r.axe) + Vector3.Dot(b.extents, a), b));
        }
        float bord = float.NegativeInfinity;
        foreach (var x in tous) if (x.large > rayon * 1.1f && x.large < rayon * 1.6f) bord = Mathf.Max(bord, x.dehors);
        if (float.IsNegativeInfinity(bord)) return;
        float echelle = Mathf.Max(0.001f, Mathf.Abs(r.modele.lossyScale.x)), plusGrand = 0f;
        foreach (var x in tous)
        {
            if (x.large >= rayon * 1.6f || (x.large <= rayon * 1.1f && x.dehors < bord - 0.03f / echelle)) continue;
            r.jante.Add(x.r);
            if (x.large > plusGrand) { plusGrand = x.large; r.centre = x.b.center - r.axe * Vector3.Dot(x.b.center, r.axe) + r.axe * bord; }
        }
    }

    private static Bounds Dans(Transform repere, Renderer x, Bounds b)
    {
        var m = repere.worldToLocalMatrix * x.transform.localToWorldMatrix;
        var o = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
        for (int i = 0; i < 8; i++) o.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
        return o;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool utile = Actif && OeilDuJoueur.Pres(transform.position, 60f);
        if (roues == null) { if (!utile || voiture.SpeedKmh < 10f && !Tourne()) return; Preparer(); }
        var regl = ReglagesVitesse.ParDefaut;
        for (int i = 0; i < roues.Length; i++)
        {
            var r = roues[i];
            if (r == null) continue;
            if (r.modele == null || !r.modele.IsChildOf(transform)) { Montrer(r, false); roues[i] = null; continue; } // arrachée
            float vraie = conduite.Roue(i).rotation, degres = vraie * dt, tours = Mathf.Abs(vraie) / 360f;
            // Comparée à la vitesse de la voiture : 20 et 45 km/h, en tours de cette roue
            float kmh = tours * 2f * Mathf.PI * r.physique.radius * 3.6f;
            bool floue = utile && kmh > (r.floue ? regl.vitesseDesRoues.x * 0.9f : regl.vitesseDesRoues.x);
            if (floue != r.floue) Montrer(r, floue);
            // Floue, elle ne tourne jamais assez vite à l'image pour sembler aller à l'envers
            pas[i] = r.floue ? Mathf.Clamp(degres, -regl.pasDesRoues, regl.pasDesRoues) : degres;
            if (Actif)
            {
                // Le modèle vient d'être tourné par la physique : on remplace seulement son tour de roue
                r.physique.GetWorldPose(out var centre, out var pose);
                Quaternion droit = r.physique.transform.rotation * Quaternion.Euler(0f, r.physique.steerAngle, 0f);
                Vector3 h = Quaternion.Inverse(droit) * (pose * Vector3.up);
                float physique = Mathf.Atan2(h.z, h.y) * Mathf.Rad2Deg;
                r.tour = Mathf.Repeat(r.tour + pas[i], 360f);
                r.modele.RotateAround(centre, r.modele.TransformDirection(r.axe) * (r.aDroite ? 1f : -1f), r.tour - physique);
            }
            if (!r.floue) continue;
            r.angle = Mathf.Min(regl.angleDesRoues, tours * 360f / regl.pose) * ReglagesVitesse.Passage(regl.vitesseDesRoues.x * 0.7f, regl.vitesseDesRoues.y, kmh);
            // Le disque prend la place de la jante, dans la même position
            r.disque.SetPositionAndRotation(r.modele.TransformPoint(r.centre), Quaternion.LookRotation(r.modele.TransformDirection(r.axe), r.modele.TransformDirection(r.haut)));
            r.bloc.SetFloat(AngleId, r.angle * Mathf.Deg2Rad);
            r.rendu.SetPropertyBlock(r.bloc);
        }
    }

    private bool Tourne()
    {
        for (int i = 0; i < voiture.WheelCount; i++) { var w = voiture.GetWheelCollider(i); if (w != null && Mathf.Abs(w.rpm) > 80f) return true; }
        return false;
    }

    /// <summary>L'essieu, vers la droite de la voiture.</summary>
    private static Vector3 Axe(WheelCollider w) => w.transform.rotation * Quaternion.Euler(0f, w.steerAngle, 0f) * Vector3.right;

    private static readonly int AngleId = Shader.PropertyToID("_Angle"), CouleurId = Shader.PropertyToID("_Couleur"), ReliefId = Shader.PropertyToID("_Relief"),
        MetalId = Shader.PropertyToID("_Metal"), LisseId = Shader.PropertyToID("_Lisse"), TeinteId = Shader.PropertyToID("_Teinte"), ImageId = Shader.PropertyToID("_Image"),
        VersDisque = Shader.PropertyToID("_VersDisque"), VersPhoto = Shader.PropertyToID("_VersPhoto"), Profondeur = Shader.PropertyToID("_Profondeur");

    private void Montrer(Roue r, bool floue)
    {
        if (floue && r.disque == null)
        {
            r.photo = Photographier(r);
            if (matiere == null) matiere = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("Vitesse/JanteFloue"));
            var o = new GameObject("Jante floue");
            o.transform.SetParent(transform, false);
            r.disque = o.transform;
            o.AddComponent<MeshFilter>().sharedMesh = Carre();
            r.rendu = o.AddComponent<MeshRenderer>();
            r.rendu.sharedMaterial = matiere;
            r.rendu.shadowCastingMode = ShadowCastingMode.Off;
            o.transform.localScale = Vector3.one * (r.photo.rayon * 2f / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x)));
            r.bloc.SetTexture(CouleurId, r.photo.couleur);
            r.bloc.SetTexture(ReliefId, r.photo.relief);
            r.bloc.SetFloat(MetalId, r.photo.metal);
            r.bloc.SetFloat(LisseId, r.photo.lisse);
        }
        r.floue = floue;
        if (r.rendu != null) r.rendu.enabled = floue;
        foreach (var x in r.jante) if (x != null) x.forceRenderingOff = floue;
    }

    private static Mesh Carre()
    {
        if (carre != null) return carre;
        carre = new Mesh { name = "Jante floue", hideFlags = HideFlags.DontSave };
        carre.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
        carre.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        carre.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        carre.RecalculateBounds();
        return carre;
    }

    // De face, sans perspective, depuis l'extérieur de la voiture. Seulement le modèle le plus détaillé.
    private static Photo Photographier(Roue r)
    {
        Renderer grand = null;
        float taille = 0f;
        int tris = 0;
        foreach (var x in r.jante)
        {
            var m = x.GetComponent<MeshFilter>().sharedMesh;
            int n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += (int)m.GetIndexCount(s);
            if (n > tris) (tris, grand) = (n, x);
        }
        var maillage = grand.GetComponent<MeshFilter>().sharedMesh;
        string cle = $"{maillage.name.Replace("(Clone)", "").Replace("Instance", "").Trim()}/{maillage.vertexCount}/{tris}/{(grand.sharedMaterial != null ? grand.sharedMaterial.name.Replace("(Instance)", "").Trim() : "")}";
        if (photos.TryGetValue(cle, out var p) && p.couleur != null) return p;
        p = new Photo();
        // Repère du disque : z vers l'extérieur, origine au centre
        Vector3 dehors = r.modele.TransformDirection(r.axe).normalized, haut = r.modele.TransformDirection(r.haut).normalized;
        var disque = Matrix4x4.TRS(r.modele.TransformPoint(r.centre), Quaternion.LookRotation(dehors, haut), Vector3.one).inverse;
        var aPrendre = new List<Renderer>();
        foreach (var x in r.jante)
        {
            // Un seul niveau de détail à la fois
            if (x != grand && x.name.Contains("LOD") && !x.name.EndsWith("LOD0")) continue;
            aPrendre.Add(x);
            var b = x.GetComponent<MeshFilter>().sharedMesh.bounds;
            var m = disque * x.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 q = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                taille = Mathf.Max(taille, Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)));
            }
        }
        p.rayon = taille * 1.01f;
        RenderTexture Image(string nom, RenderTextureFormat f, bool srgb)
        {
            var d = new RenderTextureDescriptor(512, 512, f, 24) { msaaSamples = 4, useMipMap = true, autoGenerateMips = true, sRGB = srgb };
            var t = new RenderTexture(d) { name = nom, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.Create();
            return t;
        }
        p.couleur = Image("Jante, couleur", RenderTextureFormat.ARGB32, true);
        p.relief = Image("Jante, relief", RenderTextureFormat.ARGB32, false);
        var prise = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("Vitesse/JantePhoto"));
        var projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-p.rayon, p.rayon, -p.rayon, p.rayon, -0.05f, 0.45f), true);
        using (var c = new CommandBuffer { name = "Photo de jante" })
        {
            c.SetRenderTarget(new RenderTargetIdentifier[] { p.couleur, p.relief }, p.couleur.depthBuffer);
            c.ClearRenderTarget(true, true, Color.clear);
            c.SetGlobalMatrix(VersDisque, disque);
            c.SetGlobalMatrix(VersPhoto, projection);
            c.SetGlobalFloat(Profondeur, 0.12f);
            float surface = 0f;
            foreach (var x in aPrendre)
            {
                var m = x.GetComponent<MeshFilter>().sharedMesh;
                var mats = x.sharedMaterials;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                {
                    var o = mats[s];
                    if (o == null) continue;
                    float n = m.GetIndexCount(s);
                    c.SetGlobalColor(TeinteId, Lire(o, "_BaseColor", "baseColorFactor").linear);
                    c.SetGlobalTexture(ImageId, Texture(o));
                    p.metal += Nombre(o, "_Metallic", "metallicFactor", 0.5f) * n;
                    p.lisse += (o.HasProperty("roughnessFactor") ? 1f - o.GetFloat("roughnessFactor") : Nombre(o, "_Smoothness", null, 0.5f)) * n;
                    surface += n;
                    c.DrawMesh(m, x.transform.localToWorldMatrix, prise, s, 0);
                }
            }
            Graphics.ExecuteCommandBuffer(c);
            if (surface > 0f) { p.metal = Mathf.Min(0.35f, p.metal / surface); p.lisse = Mathf.Min(0.7f, p.lisse / surface); }
        }
        CoreUtils.Destroy(prise);
        photos[cle] = p;
        return p;
    }

    private static Color Lire(Material m, string a, string b) => m.HasProperty(a) ? m.GetColor(a) : m.HasProperty(b) ? m.GetColor(b) : Color.gray;
    private static float Nombre(Material m, string a, string b, float sinon) => m.HasProperty(a) ? m.GetFloat(a) : b != null && m.HasProperty(b) ? m.GetFloat(b) : sinon;
    private static Texture Texture(Material m)
    {
        foreach (var n in new[] { "_BaseMap", "baseColorTexture" }) if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n);
        return Texture2D.whiteTexture;
    }
}
