using UnityEngine;

/// <summary>Un casque arraché par une balle : il vole, rebondit, roule, puis disparaît quand personne ne le regarde.</summary>
[DisallowMultipleComponent]
public class CasqueTombe : MonoBehaviour
{
    private float depuis, dernierChoc, prochain;
    private Rigidbody corps;
    private Renderer rendu;

    public Vector3 Vitesse => corps != null ? corps.linearVelocity : Vector3.zero;

    public static CasqueTombe Detacher(GameObject casque, Transform porteur, Vector3 direction, Vector3 point)
    {
        casque.transform.SetParent(null, true);
        var forme = casque.GetComponent<MeshFilter>().sharedMesh;
        var c = casque.AddComponent<MeshCollider>();
        (c.convex, c.sharedMesh) = (true, forme);
        foreach (var a in porteur.GetComponentsInChildren<Collider>(true)) if (a != c) Physics.IgnoreCollision(c, a, true);
        var r = casque.AddComponent<Rigidbody>();
        (r.mass, r.angularDamping, r.interpolation, r.collisionDetectionMode) = (1.4f, 0.4f, RigidbodyInterpolation.Interpolate, CollisionDetectionMode.ContinuousDynamic);
        direction.y = 0f;
        // La balle le pousse, l'élan de la tête aussi : il monte un peu et tourne
        r.linearVelocity = direction.normalized * Random.Range(2.2f, 3f) + Vector3.up * Random.Range(1.6f, 2.3f);
        Vector3 bras = point - r.worldCenterOfMass;
        r.maxAngularVelocity = 25f;
        r.angularVelocity = Vector3.Cross(bras.normalized, direction.normalized) * Random.Range(7f, 12f) + Random.insideUnitSphere * 3f;
        var t = casque.AddComponent<CasqueTombe>();
        (t.corps, t.rendu, t.depuis) = (r, casque.GetComponent<Renderer>(), Time.time);
        return t;
    }

    private void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude;
        if (v < 0.7f || Time.time - dernierChoc < 0.09f) return;
        dernierChoc = Time.time;
        SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.impactCasque, c.GetContact(0).point, 1.5f, 25f, Mathf.InverseLerp(0.3f, 6f, v) * 0.5f, null, 0.85f);
    }

    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 2f;
        if (Time.time - depuis > 120f && !rendu.isVisible) Destroy(gameObject);
    }
}
