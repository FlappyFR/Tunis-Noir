using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le vrai corps du joueur ou d'un PNJ, pour les balles : la tête, le tronc et les membres, à l'endroit exact de ses os.
/// À couvert, une balle touche donc ce qui dépasse vraiment du mur, et rien d'autre (docs/DEPLACEMENT.md, partie 8).
/// Aucun collider : le calcul se fait seulement quand une balle est tirée.
/// </summary>
[RequireComponent(typeof(Squelette))]
[DisallowMultipleComponent]
public class CorpsTouchable : MonoBehaviour
{
    public static readonly List<CorpsTouchable> Tous = new List<CorpsTouchable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Tous.Clear();

    public struct Touche
    {
        public CorpsTouchable corps;
        public float distance;
        public Vector3 point, normale;
        public ZoneTouchee zone;
        public Transform os;
    }

    /// <summary>Une balle vient de le toucher.</summary>
    public event System.Action<Touche> Touchee;

    public Sante Sante { get; private set; }
    private Squelette corps;
    private readonly List<(Vector3 a, Vector3 b, float rayon, bool tete, Transform os)> parties = new List<(Vector3, Vector3, float, bool, Transform)>(14);

    private void Awake()
    {
        corps = GetComponent<Squelette>();
        Sante = GetComponent<Sante>();
    }

    private void OnEnable() => Tous.Add(this);
    private void OnDisable() => Tous.Remove(this);

    /// <summary>Les parties du corps, à l'instant présent (capsules).</summary>
    public IReadOnlyList<(Vector3 a, Vector3 b, float rayon, bool tete, Transform os)> Parties()
    {
        parties.Clear();
        if (!corps.Valide) return parties;
        Vector3 haut = corps.Tete.rotation * Quaternion.Inverse(corps.ReposTete) * Vector3.up;
        Vector3 crane = corps.Tete.position + haut * 0.09f;
        parties.Add((crane - haut * 0.02f, crane + haut * 0.02f, 0.105f, true, corps.Tete));
        var dos = corps.Colonne;
        parties.Add((corps.Bassin.position, dos[dos.Length - 1].position, 0.135f, false, dos[0]));
        parties.Add((dos[dos.Length - 1].position, corps.Cou != null ? corps.Cou.position : corps.Tete.position, 0.11f, false, dos[dos.Length - 1]));
        for (int c = 0; c < 2; c++)
        {
            var b = corps.Bras[c];
            parties.Add((b.haut.position, b.milieu.position, 0.055f, false, b.haut));
            parties.Add((b.milieu.position, b.bas.position, 0.042f, false, b.milieu));
            if (b.pointe != null) parties.Add((b.bas.position, b.pointe.position, 0.04f, false, b.bas));
            var j = corps.Jambes[c];
            parties.Add((j.haut.position, j.milieu.position, 0.08f, false, j.haut));
            parties.Add((j.milieu.position, j.bas.position, 0.055f, false, j.milieu));
            if (j.pointe != null) parties.Add((j.bas.position, j.pointe.position, 0.045f, false, j.bas));
        }
        return parties;
    }

    /// <summary>Le premier corps traversé par ce rayon, sauf celui du tireur.</summary>
    public static bool Chercher(Vector3 depart, Vector3 direction, float maximum, Transform sauf, out Touche touche)
    {
        touche = default;
        float mieux = maximum;
        direction.Normalize();
        foreach (var c in Tous)
        {
            if (c == null || c.transform == sauf || !c.corps.Valide) continue;
            Vector3 centre = c.corps.Bassin.position - depart;
            if (Vector3.Cross(direction, centre).sqrMagnitude > 2.25f) continue; // passe à plus de 1,5 m
            foreach (var p in c.Parties())
            {
                if (!Traverse(depart, direction, p.a, p.b, p.rayon, out float d, out Vector3 n) || d >= mieux) continue;
                mieux = d;
                touche = new Touche { corps = c, distance = d, point = depart + direction * d, normale = n, zone = p.tete ? ZoneTouchee.Tete : ZoneTouchee.Corps, os = p.os };
            }
        }
        return touche.corps != null;
    }

    // Rayon contre capsule
    public static bool Traverse(Vector3 o, Vector3 d, Vector3 a, Vector3 b, float r, out float t, out Vector3 normale)
    {
        t = 0f;
        normale = -d;
        Vector3 ab = b - a, oa = o - a;
        float abab = Vector3.Dot(ab, ab), abd = Vector3.Dot(ab, d), aboa = Vector3.Dot(ab, oa);
        float qa = abab - abd * abd, qb = abab * Vector3.Dot(oa, d) - aboa * abd, qc = abab * Vector3.Dot(oa, oa) - aboa * aboa - r * r * abab;
        float h = qb * qb - qa * qc;
        if (abab > 1e-8f && qa > 1e-8f && h >= 0f)
        {
            t = (-qb - Mathf.Sqrt(h)) / qa;
            float y = aboa + t * abd;
            if (y > 0f && y < abab && t > 0f)
            {
                normale = (o + d * t - (a + ab * (y / abab))).normalized;
                return true;
            }
        }
        // Les deux bouts ronds
        bool touche = false;
        float mieux = float.PositiveInfinity;
        for (int i = 0; i < 2; i++)
        {
            Vector3 c = i == 0 ? a : b, oc = o - c;
            float sb = Vector3.Dot(oc, d), sc = Vector3.Dot(oc, oc) - r * r, sh = sb * sb - sc;
            if (sh < 0f) continue;
            float s = -sb - Mathf.Sqrt(sh);
            if (s <= 0f || s >= mieux) continue;
            (mieux, touche, normale) = (s, true, (o + d * s - c).normalized);
        }
        t = mieux;
        return touche;
    }

    /// <summary>Reçoit une balle. Les dégâts sont déjà calculés par l'arme.</summary>
    public void Recevoir(in Touche t, float degats, GameObject tireur)
    {
        if (Sante != null) Sante.RecevoirDegats(degats, tireur, true);
        Touchee?.Invoke(t);
    }
}
