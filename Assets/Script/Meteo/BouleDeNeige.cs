using UnityEngine;

/// <summary>Une boule de neige (docs/METEO.md, partie 8) : elle vole, elle s'écrase, elle ne fait mal à personne.</summary>
[AddComponentMenu("")]
public class BouleDeNeige : MonoBehaviour
{
    public static int EnVol { get; private set; }
    public static int Touchees { get; private set; }
    private static Material blanche;
    private static ParticleSystem poudre;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { EnVol = Touchees = 0; blanche = null; poudre = null; }

    private Vector3 vitesse;
    private Transform lanceur;
    private float age;

    /// <summary>De cette main vers ce point, en cloche.</summary>
    public static BouleDeNeige Lancer(Vector3 de, Vector3 vers, Transform qui)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name = "Boule de neige"; Destroy(o.GetComponent<Collider>());
        if (blanche == null) { blanche = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave }; blanche.SetColor("_BaseColor", new Color(0.86f, 0.90f, 0.95f)); blanche.SetFloat("_Smoothness", 0.15f); }
        o.GetComponent<Renderer>().sharedMaterial = blanche;
        o.transform.position = de; o.transform.localScale = Vector3.one * 0.08f;
        var b = o.AddComponent<BouleDeNeige>(); b.lanceur = qui;
        float t = Mathf.Clamp(Vector3.Distance(de, vers) / 11f, 0.25f, 1.4f);
        b.vitesse = (vers - de) / t - 0.5f * t * Physics.gravity;
        EnVol++;
        return b;
    }
    private void OnDestroy() => EnVol--;

    private static readonly RaycastHit[] vus = new RaycastHit[6];
    private void Update()
    {
        float dt = Time.deltaTime; age += dt;
        Vector3 pas = vitesse * dt; vitesse += Physics.gravity * dt;
        int n = Physics.SphereCastNonAlloc(transform.position, 0.04f, pas.normalized, vus, pas.magnitude, ~0, QueryTriggerInteraction.Ignore), proche = -1;
        for (int i = 0; i < n; i++) if (vus[i].distance > 0f && (lanceur == null || !vus[i].transform.IsChildOf(lanceur)) && (proche < 0 || vus[i].distance < vus[proche].distance)) proche = i;
        if (proche >= 0) { Ecraser(vus[proche]); return; }
        transform.position += pas;
        if (age > 4f) Destroy(gameObject);
    }

    private void Ecraser(in RaycastHit h)
    {
        if (poudre == null) { poudre = EffetsEau.Creer("Poudre de neige", 200, ParticleSystemRenderMode.Billboard, 0.5f); EffetsEau.Disparaitre(poudre, 0.4f); }
        for (int i = 0; i < 14; i++) poudre.Emit(new ParticleSystem.EmitParams { position = h.point + h.normal * 0.03f, velocity = (h.normal + Random.insideUnitSphere) * Random.Range(0.4f, 1.6f), startSize = Random.Range(0.05f, 0.16f), startLifetime = Random.Range(0.4f, 0.9f), startColor = new Color(0.92f, 0.95f, 1f, 0.75f) }, 1);
        SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.pasDansLaNeige, h.point, 1.5f, 14f, 0.8f, null, 1.25f, RangSon.Autres);
        var c = h.collider.GetComponentInParent<CorpsPNJ>();
        if (c != null) { Touchees++; JeuxDeNeige.Touche(c, lanceur); }
        else if (h.collider.GetComponentInParent<ThirdPersonController>() != null) Touchees++;
        Destroy(gameObject);
    }
}
