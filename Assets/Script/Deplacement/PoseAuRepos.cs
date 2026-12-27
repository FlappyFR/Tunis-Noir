using UnityEngine;

/// <summary>
/// Le corps pendant une attente : assis sur un banc ou un muret, adossé à un mur avec un pied contre lui, ou accroupi.
/// Tout part des vraies mesures (hauteur de l'assise, place du mur) : bassin, dos, jambes et mains suivent. Il change de position trois fois.
/// Provisoire : à remplacer par de vraies animations d'attente.
/// </summary>
[DefaultExecutionOrder(56)] // après les pieds et le regard, avant les mains
[RequireComponent(typeof(Squelette), typeof(MainsIK))]
[DisallowMultipleComponent]
public class PoseAuRepos : MonoBehaviour
{
    private Squelette corps;
    private MainsIK mains;
    private Regard regard;
    private MoteurDeplacement moteur;
    private PasserLeTemps attente;
    private bool prise;
    private float poids, etire = -1f, variante;
    private readonly Quaternion[] pieds = new Quaternion[2];
    private readonly Vector3[] chevilles = new Vector3[2]; // avant que le bassin bouge

    /// <summary>Hauteur entre le bassin et l'assise, ou distance entre le dos et le mur, en mètres (essais).</summary>
    public float Ecart { get; private set; }
    /// <summary>0 = debout, 1 = installé.</summary>
    public float Poids => poids;

    private void Awake()
    {
        corps = GetComponent<Squelette>();
        mains = GetComponent<MainsIK>();
        moteur = GetComponent<MoteurDeplacement>();
        TryGetComponent(out regard);
    }

    internal void Prendre(PasserLeTemps a) { (attente, prise, etire, variante) = (a, true, -1f, 0f); }
    /// <summary>Il se relève. etirer : il s'étire d'abord les bras.</summary>
    internal void Rendre(bool etirer) { prise = false; if (etirer && attente.Ou == PasserLeTemps.Endroit.Accroupi) etire = 0f; }

    private static float Doux(float x) => Mathf.SmoothStep(0f, 1f, x);

    private void LateUpdate()
    {
        if (attente == null) return;
        float dt = Time.deltaTime;
        poids = Mathf.MoveTowards(poids, prise ? 1f : 0f, dt / 0.6f);
        if (!corps.Valide || !corps.Animator.enabled) { (poids, etire, attente) = (0f, -1f, null); return; }
        if (etire >= 0f) Etirer(dt);
        if (poids <= 0f) { if (etire < 0f) attente = null; return; }
        // Trois positions pendant l'attente
        float voulue = attente.Actuelle == PasserLeTemps.Etape.Passe ? Mathf.Min(2, Mathf.FloorToInt(attente.Avancement * 3f)) : prise ? 0f : Mathf.Round(variante);
        variante = Mathf.MoveTowards(variante, voulue, dt / 0.55f);
        for (int c = 0; c < 2; c++) (chevilles[c], pieds[c]) = (corps.Jambes[c].bas.position, corps.Jambes[c].bas.rotation);
        float w = Doux(poids), v1 = Doux(Mathf.Clamp01(variante)) * (1f - Doux(Mathf.Clamp01(variante - 1f))), v2 = Doux(Mathf.Clamp01(variante - 1f)), souffle = Mathf.Sin(Time.time * 1.5f);
        switch (attente.Ou)
        {
            case PasserLeTemps.Endroit.Assis: Assis(w, v1, v2, souffle); break;
            case PasserLeTemps.Endroit.Mur: Adosse(w, v1, v2, souffle); break;
            default: Accroupi(w, v1, v2, souffle); break;
        }
    }

    private void Tourner(Quaternion q, float partDeLaTete)
    {
        Quaternion tete = corps.Tete.rotation, part = Quaternion.Slerp(Quaternion.identity, q, 1f / corps.Colonne.Length);
        foreach (var os in corps.Colonne) os.rotation = part * os.rotation;
        corps.Tete.rotation = Quaternion.Slerp(tete, corps.Tete.rotation, partDeLaTete);
    }

    private Vector3 Cheville(int c, Vector3 ou)
    {
        float haut = Mathf.Clamp(chevilles[c].y - transform.position.y, 0.07f, 0.13f);
        if (moteur.Rayon(ou + Vector3.up * 0.4f, Vector3.down, 0.8f, out var h)) ou.y = h.point.y + haut; else ou.y = transform.position.y + haut;
        return ou;
    }

    // v1 : penché, coudes sur les cuisses. v2 : redressé, une main sur le banc, il regarde passer les gens.
    private void Assis(float w, float v1, float v2, float souffle)
    {
        Vector3 f = attente.Face, d = Vector3.Cross(Vector3.up, f), p = attente.Point;
        Vector3 bassin = p - f * 0.15f + Vector3.up * 0.105f;
        // Il descend en reculant : les fesses passent au-dessus du bord, pas à travers
        Vector3 debut = corps.Bassin.position, ici = Vector3.Lerp(debut, bassin, w);
        ici.y = Mathf.Lerp(debut.y, bassin.y, Mathf.Pow(w, 1.35f));
        corps.Bassin.position = ici;
        float leve = Mathf.Sin(w * Mathf.PI) * 26f; // pour s'asseoir ou se lever, il se penche en avant
        corps.Bassin.rotation = Quaternion.AngleAxis(-10f * w + 6f * v1 + leve * 0.5f, d) * corps.Bassin.rotation;
        Tourner(Quaternion.AngleAxis((8f + 34f * v1 - 2f * v2 + souffle * 0.6f) * w + leve, d) * Quaternion.AngleAxis(14f * v2 * w, Vector3.up), 0.35f);
        if (regard != null && v2 > 0.5f) regard.Attirer(6, corps.Tete.position + (f + d * 0.9f) * 6f, 0.2f);
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? -1f : 1f;
            var j = corps.Jambes[c];
            // Un pied un peu plus loin que l'autre
            Vector3 la = Cheville(c, p + f * (0.2f + (c == 0 ? 0.1f * v2 : 0.05f)) + d * (cote * (0.13f + 0.04f * v1)));
            Squelette.DeuxOs(j, Vector3.Lerp(chevilles[c], la, w), f + d * (cote * 0.18f));
            j.bas.rotation = Quaternion.AngleAxis(cote * 10f * w, Vector3.up) * pieds[c];
        }
        Ecart = corps.Bassin.position.y - p.y;
        if (w < 0.35f) return;
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? -1f : 1f;
            var j = corps.Jambes[c];
            Vector3 cuisse = j.milieu.position - j.haut.position, haut = Vector3.ProjectOnPlane(Vector3.up, cuisse).normalized;
            if (v2 > 0.5f && c == 1)
            {
                // La main droite à plat sur le banc
                Vector3 banc = p - f * 0.1f + d * 0.32f;
                if (moteur.Rayon(banc + Vector3.up * 0.3f, Vector3.down, 0.4f, out var h) && Mathf.Abs(h.point.y - p.y) < 0.05f) { mains.Poser(1, h.point, Vector3.up, f + d * 0.5f, 1f, 0.35f, Doigts.Detendus); continue; }
            }
            if (v1 > 0.5f)
            {
                // Penché : les avant-bras sur les cuisses, les mains entre les genoux
                Vector3 genoux = (corps.Jambes[0].milieu.position + corps.Jambes[1].milieu.position) * 0.5f;
                Vector3 poignet = genoux + f * 0.02f + d * (cote * 0.065f) + Vector3.up * (0.03f + c * 0.012f);
                Vector3 doigts = (f * 0.55f - d * (cote * 0.75f) + Vector3.down * 0.45f).normalized;
                mains.PoserLePoignet(c, poignet, Quaternion.LookRotation(doigts, Vector3.ProjectOnPlane(Vector3.up + f * 0.3f, doigts)), 1f, 0.35f, Doigts.Detendus, new Vector3(cote * 0.9f, -0.5f, -0.1f));
            }
            else mains.Poser(c, j.haut.position + cuisse * 0.68f + haut * 0.075f, haut, cuisse.normalized - d * (cote * 0.25f), 1f, 0.35f, Doigts.Detendus);
        }
    }

    // Le dos contre le mur, un pied à plat dessus. v1 : l'autre pied. v2 : il regarde sur le côté, une main à la ceinture.
    private void Adosse(float w, float v1, float v2, float souffle)
    {
        Vector3 n = attente.Face, d = Vector3.Cross(Vector3.up, n), p = attente.Point;
        float loin = Vector3.Dot(corps.Bassin.position - p, n);
        corps.Bassin.position += (-n * (loin - 0.155f) + Vector3.down * 0.035f) * w;
        Transform haut = corps.Colonne[corps.Colonne.Length - 1];
        // Le haut du dos touche le mur
        for (int i = 0; i < 2; i++)
        {
            float manque = Vector3.Dot(haut.position - p, n) - 0.135f;
            Tourner(Quaternion.AngleAxis(-Mathf.Atan2(manque, Mathf.Max(0.2f, haut.position.y - corps.Bassin.position.y)) * Mathf.Rad2Deg * w * 1.3f, d), 0.15f);
        }
        Ecart = Vector3.Dot(haut.position - p, n);
        if (regard != null && v2 > 0.5f) regard.Attirer(6, corps.Tete.position + (n - d * 0.8f) * 6f, 0.2f);
        float gauche = v1; // la jambe levée passe de la droite à la gauche
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? -1f : 1f, plie = (c == 0 ? gauche : 1f - gauche) * w;
            var j = corps.Jambes[c];
            Vector3 sol = Cheville(c, p + n * 0.3f + d * (cote * 0.1f)), mur = p + n * 0.13f + d * (cote * 0.09f) + Vector3.up * (0.4f);
            Vector3 la = Vector3.Lerp(Vector3.Lerp(chevilles[c], sol, w), mur, Doux(plie)) + n * (Mathf.Sin(Mathf.Clamp01(plie) * Mathf.PI) * 0.14f);
            Squelette.DeuxOs(j, la, n + d * (cote * 0.12f));
            j.bas.rotation = Quaternion.AngleAxis(68f * Doux(plie), d) * pieds[c];
        }
        if (w < 0.4f) return;
        Vector3 b = corps.Bassin.position;
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? -1f : 1f;
            if (v2 > 0.5f && c == 0) { mains.Relacher(0); continue; }
            // Une main tient l'autre poignet devant la ceinture
            Vector3 poignet = b + n * (0.165f + c * 0.02f) + d * (cote * 0.075f) + Vector3.up * (0.0f - c * 0.015f + souffle * 0.002f);
            Vector3 doigts = (-d * cote * 0.8f + Vector3.down * 0.55f).normalized;
            mains.PoserLePoignet(c, poignet, Quaternion.LookRotation(doigts, Vector3.ProjectOnPlane(n * 0.8f + Vector3.up * 0.6f, doigts)), 1f, 0.35f, Doigts.Detendus, new Vector3(cote * 0.9f, -0.4f, -0.4f));
        }
    }

    // L'accroupi existe déjà : il balance son poids et regarde ailleurs
    private void Accroupi(float w, float v1, float v2, float souffle)
    {
        Vector3 g = chevilles[0], d1 = chevilles[1], f = transform.forward, d = transform.right;
        corps.Bassin.position += (d * (-0.03f + 0.06f * v1 - 0.02f * v2) + Vector3.down * (0.03f + 0.02f * v2)) * w;
        Tourner(Quaternion.AngleAxis((6f * v1 + 4f * v2 + souffle * 0.6f) * w, d) * Quaternion.AngleAxis((-9f + 20f * v1) * w, Vector3.up), 0.5f);
        Squelette.DeuxOs(corps.Jambes[0], g, corps.Jambes[0].milieu.position - (corps.Jambes[0].haut.position + g) * 0.5f);
        Squelette.DeuxOs(corps.Jambes[1], d1, corps.Jambes[1].milieu.position - (corps.Jambes[1].haut.position + d1) * 0.5f);
        for (int c = 0; c < 2; c++) corps.Jambes[c].bas.rotation = pieds[c];
        if (regard != null) regard.Attirer(6, corps.Tete.position + (f + d * (v1 > 0.5f ? 0.8f : v2 > 0.5f ? 0.1f : -0.7f) - Vector3.up * (v2 > 0.5f ? 0.5f : 0.05f)) * 6f, 0.2f);
        Ecart = corps.Bassin.position.y - transform.position.y;
    }

    // Debout : les bras montent, le dos se cambre, puis tout redescend
    private void Etirer(float dt)
    {
        etire += dt;
        float t = etire - 0.35f;
        if (t > 1.7f) { etire = -1f; mains.Relacher(0); mains.Relacher(1); return; }
        if (t < 0f) return;
        float w = Doux(Mathf.Clamp01(t / 0.6f)) * (1f - Doux(Mathf.Clamp01((t - 1.1f) / 0.6f)));
        Vector3 f = transform.forward, d = transform.right;
        Tourner(Quaternion.AngleAxis(-13f * w, d) * Quaternion.AngleAxis(4f * w * Mathf.Sin(t * 3f), f), 0.75f);
        if (t > 1.15f) { mains.Relacher(0); mains.Relacher(1); return; }
        Vector3 tete = corps.Tete.position;
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? -1f : 1f, monte = Doux(Mathf.Clamp01(t / 0.7f));
            Vector3 poignet = Vector3.Lerp(tete + f * 0.24f + d * (cote * 0.2f) - Vector3.up * 0.12f, tete - f * 0.02f + d * (cote * 0.13f) + Vector3.up * 0.42f, monte);
            Vector3 doigts = (Vector3.up + d * (cote * -0.35f) - f * 0.15f).normalized;
            mains.PoserLePoignet(c, poignet, Quaternion.LookRotation(doigts, Vector3.ProjectOnPlane(-d * cote * 0.6f - f * 0.6f, doigts)), 1f, 0.3f, Doigts.Detendus, new Vector3(cote, 0.1f, 0.25f));
        }
    }
}
