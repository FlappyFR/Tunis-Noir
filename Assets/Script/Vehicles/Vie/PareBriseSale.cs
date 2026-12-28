using UnityEngine;

/// <summary>
/// La poussière du pare-brise (docs/VIE_DE_LA_VOITURE.md, partie 5) : discrète, sauf face au soleil. Chaque voiture a la sienne, d'après son numéro.
/// Les essuie-glaces ne nettoient que leur arc : elle reste dans les coins. Ajouté à toutes les voitures par EnterableVehicle.
/// </summary>
[DefaultExecutionOrder(156)] // après ReponseCaisse
[DisallowMultipleComponent]
public class PareBriseSale : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { Actif = true; matiere = null; }
    private static Material matiere;

    /// <summary>De 0 (propre) à 1.</summary>
    public float Salete { get; set; }
    /// <summary>Sable du chéhili sur cette vitre, de 0 à 1.</summary>
    public float Sable { get; private set; }
    /// <summary>Ce qu'un enfant y a écrit du doigt : LAVE-MOI. De 0 à 1.</summary>
    public float Mot { get; private set; }
    /// <summary>Passages de balai à sec (essais).</summary>
    public int Grincements { get; private set; }
    private PareBriseMouille eau;
    private float prochainSable, dernierGrincement;
    private int numero;
    // Il se dépose dehors, comme sur le sol ; à l'abri, il reste ce qu'il y avait. La pluie le lave
    private void Ensabler()
    {
        if (Time.time < prochainSable) return;
        prochainSable = Time.time + 1f;
        float s = SolMouille.Sable;
        if (s <= 0f && Sable <= 0f) return;
        bool dessous = CarteAbri.Abrite(transform.position + Vector3.up * 1.6f);
        if (s < Sable || !dessous) { if (s > Sable + 0.02f) for (int i = 0; i < 2; i++) { propre[i].x = Mathf.Min(propre[i].x, 1f - s); propre[i].y = Mathf.Min(propre[i].y, 1f - s); } Sable = s; }
        // Après la tempête, une voiture garée sur trois
        bool ecrit = Sable > 0.45f && Meteo.Etat.poussiere < 0.05f && (conduite == null || conduite.VitesseKmh < 0.5f) && numero % 3 == 0 && propre[0].x < 0.2f && propre[1].x < 0.2f;
        if (Mot > 0f && (Sable < 0.2f || propre[0].x > 0.2f || propre[1].x > 0.2f)) Mot = 0f;
        else if (ecrit && Mot <= 0f && !OeilDuJoueur.Pres(transform.position, 12f)) Mot = 1f; // jamais sous les yeux du joueur
    }

    /// <summary>Ce qu'on en voit : saleté × (0,15 + 0,85 × contre-jour).</summary>
    public float Visible { get; private set; }
    /// <summary>Part essuyée sous chaque balai (tests).</summary>
    public float Essuye(int i) => propre[i].x;

    // Pour la pluie (PareBriseMouille) : la même vitre, les mêmes arcs
    internal MeshFilter Source => source;
    internal MaterialPropertyBlock Bloc => bloc;
    internal Matrix4x4 VersPlan { get; private set; }
    internal Vector4[] Axes => axes;
    internal Vector4[] Angles => angles;
    internal bool Montree => original != null && original.enabled && (verres == null || verres.GetState(Nom) != VehicleGlassState.Broken);
    /// <summary>Où en est ce balai, de 0 à 1.</summary>
    internal float Balai(int i) { float course = h != null ? h.Course(Balais[i]) : 0f; return course > 0f ? h.Valeur(Balais[i]) / course : 0f; }

    private static readonly PieceVehicule[] Balais = { PieceVehicule.BalaiGauche, PieceVehicule.BalaiDroit };
    private const string Nom = "Glass_Windshield";
    private Habitacle h;
    private LectureConduite conduite;
    private VehicleGlassDamage verres;
    private MeshFilter source, copie;
    private Renderer original;
    private MeshRenderer rendu;
    private MaterialPropertyBlock bloc;
    private readonly Vector4[] axes = new Vector4[2], angles = new Vector4[2], propre = new Vector4[2];
    private readonly float[] avant = new float[2];

    private void Start()
    {
        TryGetComponent(out h); TryGetComponent(out conduite); TryGetComponent(out verres);
        numero = IdentiteVehicule.De(this).Numero / 7; TryGetComponent(out eau);
        // Même numéro, même saleté : d'à peine poussiéreux à très sale
        Salete = Mathf.Lerp(0.25f, 0.75f, (IdentiteVehicule.De(this).Numero / 7 % 1000) / 999f);
        var t = VehicleDamageManager.FindDeep(transform, Nom);
        source = t != null ? t.GetComponentInChildren<MeshFilter>() : null;
        if (source == null || source.sharedMesh == null || !source.TryGetComponent(out original)) { enabled = false; return; }
        Mesurer();
    }

    // Le plan de la vitre, et l'arc de chaque balai, lus sur le modèle
    private void Mesurer()
    {
        Matrix4x4 voiture = transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
        var m = source.sharedMesh;
        Vector3 haut = Vector3.zero, bas = Vector3.zero; float yh = -99f, yb = 99f;
        if (!m.isReadable) { enabled = false; return; }
        var points = System.Array.ConvertAll(m.vertices, p => voiture.MultiplyPoint3x4(p));
        foreach (var p in points) { if (Mathf.Abs(p.x) > 0.2f) continue; if (p.y > yh) (yh, haut) = (p.y, p); if (p.y < yb) (yb, bas) = (p.y, p); }
        Vector3 monte = haut - bas; monte.x = 0f; monte.Normalize();
        Vector3 normale = Vector3.Cross(monte, Vector3.right);
        Matrix4x4 plan = Matrix4x4.TRS(bas, Quaternion.LookRotation(normale, monte), Vector3.one);
        if ((plan.MultiplyVector(Vector3.right)).x < 0f) plan = Matrix4x4.TRS(bas, Quaternion.LookRotation(-normale, monte), Vector3.one);
        Matrix4x4 vers = plan.inverse;
        Vector2 min = Vector2.one * 99f, max = -min;
        foreach (var p in points) { Vector2 q = vers.MultiplyPoint3x4(p); min = Vector2.Min(min, q); max = Vector2.Max(max, q); }

        for (int i = 0; i < 2 && h != null; i++)
        {
            Transform b = h.Objet(Balais[i]);
            var f = b != null ? b.GetComponentInChildren<MeshFilter>() : null;
            if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
            Vector2 axe = vers.MultiplyPoint3x4(transform.InverseTransformPoint(b.position));
            Matrix4x4 local = vers * transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var bouts = System.Array.ConvertAll(f.sharedMesh.vertices, p => (Vector2)local.MultiplyPoint3x4(p) - axe);
            float loin = 0f; foreach (var p in bouts) loin = Mathf.Max(loin, p.magnitude);
            // Le caoutchouc commence au quart de sa portée
            float Angle(float de, float a) { Vector2 s = Vector2.zero; foreach (var p in bouts) if (p.magnitude >= de && p.magnitude <= a) s += p.normalized; return Mathf.Atan2(s.y, s.x); }
            axes[i] = new Vector4(axe.x, axe.y, loin * 0.26f, loin);
            angles[i] = new Vector4(Angle(loin * 0.24f, loin * 0.4f), Angle(loin * 0.9f, loin), h.Course(Balais[i]) * Mathf.Deg2Rad, 0f);
        }
        bloc = new MaterialPropertyBlock();
        bloc.SetMatrix("_VersPlan", VersPlan = vers * voiture);
        bloc.SetVectorArray("_Balai", axes);
        bloc.SetVector("_Bords", new Vector4((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, (max.x - min.x) * 0.5f, (max.y - min.y) * 0.5f));
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Ensabler();
        bool sec = Sable > 0.12f && (eau == null || eau.Eau < 0.08f);
        for (int i = 0; i < 2; i++)
        {
            float course = h != null ? h.Course(Balais[i]) : 0f, u = course > 0f ? h.Valeur(Balais[i]) / course : 0f;
            // Ce passage enlève un peu plus de la moitié de ce qui reste ; en haut, tout l'arc est fait
            if (u > avant[i] && u > 0.01f) propre[i].y = Mathf.Min(0.93f, propre[i].x + (1f - propre[i].x) * (sec ? 0.18f : 0.55f)); // à sec, ils étalent plus qu'ils n'enlèvent
            if (sec && i == 0 && (avant[i] <= 0.01f && u > 0.01f || avant[i] >= 0.98f && u < 0.98f) && Time.time - dernierGrincement > 0.35f) { dernierGrincement = Time.time; Grincements++; SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.balaiSec, source.transform.position, 0.8f, 9f, 0.35f + 0.4f * Sable, transform, 1f, RangSon.Defauts); }
            if (u < avant[i] && propre[i].y > propre[i].x && u < 0.98f) propre[i].x = propre[i].y;
            avant[i] = u;
            angles[i].w = propre[i].y > propre[i].x ? u * angles[i].z : 0f;
            // Elle revient en un quart d'heure de route
            if (conduite != null && conduite.VitesseKmh > 5f && u <= 0f) { float x = dt / 900f; propre[i].x = Mathf.Max(0f, propre[i].x - x); propre[i].y = propre[i].x; }
        }
        var cam = OeilDuJoueur.Camera;
        bool oui = Actif && (Salete > 0f || Sable > 0f) && original != null && original.enabled && cam != null && (cam.transform.position - transform.position).sqrMagnitude < 625f
                   && (verres == null || verres.GetState(Nom) != VehicleGlassState.Broken);
        Visible = oui ? Mathf.Max(Salete * (0.15f + 0.85f * LumiereConduite.ContreJourDe(conduite)), Sable * 0.7f) : 0f; // sous le sable, un voile (voir _Sable)
        if (rendu == null) { if (!oui) return; Poser(); }
        if (rendu.enabled != oui) rendu.enabled = oui;
        if (!oui) return;
        if (copie.sharedMesh != source.sharedMesh) copie.sharedMesh = source.sharedMesh;
        bloc.SetVectorArray("_Angle", angles);
        bloc.SetVectorArray("_Propre", propre);
        bloc.SetFloat("_Visible", Visible); bloc.SetFloat("_Mot", Mot); bloc.SetFloat("_Sable", Sable);
        rendu.SetPropertyBlock(bloc);
    }

    private void Poser()
    {
        var o = new GameObject("Poussière du pare-brise") { layer = source.gameObject.layer };
        o.transform.SetParent(source.transform, false);
        copie = o.AddComponent<MeshFilter>();
        rendu = o.AddComponent<MeshRenderer>();
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (matiere == null) { matiere = new Material(Resources.Load<Shader>("Vitesse/PareBriseSale")); matiere.SetTexture("_Poussiere", Resources.Load<Texture2D>("Vitesse/PoussiereDeVitre")); }
        rendu.sharedMaterial = matiere;
    }
}
