using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un passant touché au pas par une voiture : il pose les mains sur la tôle, recule, puis proteste en levant les bras.
/// Ajouté par PedestrianAI au moment du choc. Par-dessus son animation ; ne le déplace pas.
/// </summary>
[DefaultExecutionOrder(60)]
[DisallowMultipleComponent]
public class MainsSurLeCapot : MonoBehaviour
{
    private const float Appui = 0.55f, Proteste = 2.3f, Fin = 2.7f;

    private Squelette corps;
    private EnterableVehicle voiture;
    private float debut = -100f;
    private readonly Vector3[] pose = new Vector3[2], normale = new Vector3[2];
    private readonly List<MeshCollider> tole = new List<MeshCollider>();
    private float tient;

    public bool EnCours => Time.time - debut < Fin;
    /// <summary>Distance entre chaque main et la tôle pendant l'appui, en mètres (essais).</summary>
    public float Manque { get; private set; }
    /// <summary>Ses deux mains sont posées sur la tôle.</summary>
    public bool Appuye { get; private set; }

    /// <summary>Faux s'il a déjà réagi il y a un instant.</summary>
    public bool Commencer(EnterableVehicle v)
    {
        if (EnCours) return false;
        if (corps == null && !TryGetComponent(out corps)) corps = gameObject.AddComponent<Squelette>();
        if (!corps.Valide) return false;
        voiture = v;
        debut = Time.time;
        tient = 1f;
        pose[0] = pose[1] = Vector3.zero;
        // Les formes de la carrosserie, sans le pare-chocs : on ne s'appuie pas si bas
        v.GetComponentsInChildren(tole);
        tole.RemoveAll(c => !c.convex || !c.enabled || c.name.Contains("Bumper") || c.name.Contains("Floor") || c.name.Contains("Mirror") || c.name.Contains("light"));
        return true;
    }

    private void LateUpdate()
    {
        float t = Time.time - debut;
        if (t > Fin || voiture == null || corps == null || !corps.Animator.enabled) return;
        Vector3 vers = Vector3.ProjectOnPlane(voiture.transform.position - transform.position, Vector3.up).normalized, droite = Vector3.Cross(Vector3.up, vers);
        // Les mains sur la tôle, puis en l'air, paumes vers le haut
        float appui = Mathf.SmoothStep(0f, 1f, t / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, (t - Appui) / 0.25f));
        float bras = Mathf.SmoothStep(0f, 1f, (t - Appui) / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (t - Proteste) / (Fin - Proteste)));
        Manque = 0f;
        Appuye = false;
        for (int c = 0; c < 2; c++)
        {
            if (t >= Appui && pose[c] != Vector3.zero) continue;
            Vector3 devant = corps.Bras[c].haut.position + vers * 0.50f - Vector3.up * 0.46f;
            pose[c] = SurLaTole(devant);
            Vector3 n = devant - pose[c];
            normale[c] = n.sqrMagnitude > 0.0001f ? Vector3.Slerp(n.normalized, Vector3.up, 0.4f) : Vector3.up;
        }
        // La voiture ou lui s'est éloigné : les mains la quittent
        float loin = 0f;
        for (int c = 0; c < 2; c++) loin = Mathf.Max(loin, Vector3.Distance(corps.Bras[c].haut.position, pose[c]) - corps.Bras[c].longueur);
        tient = Mathf.MoveTowards(tient, loin > 0.62f ? 0f : 1f, Time.deltaTime / 0.15f);
        // Surpris de côté ou de dos, il se tourne d'abord vers la voiture
        float reste = Vector3.SignedAngle(transform.forward, vers, Vector3.up);
        if (t < Proteste) { float pas = Mathf.Clamp(reste, -450f * Time.deltaTime, 450f * Time.deltaTime); transform.Rotate(0f, pas, 0f, Space.World); reste -= pas; }
        appui *= tient * Mathf.InverseLerp(85f, 35f, Mathf.Abs(reste));
        float tourne = Mathf.Clamp(reste, -40f, 40f) * appui / corps.Colonne.Length;
        foreach (var os in corps.Colonne) os.rotation = Quaternion.AngleAxis(tourne, Vector3.up) * os.rotation;
        SePencher(droite, appui);
        Avancer(vers, appui);
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? -1f : 1f;
            var b = corps.Bras[c];
            Vector3 anime = b.bas.position;
            Quaternion animee = b.bas.rotation;
            // Protester : les avant-bras montent et retombent, chacun à son rythme
            float bat = Mathf.Sin((t - Appui) * 7.5f + c * 0.5f);
            Vector3 leve = b.haut.position + vers * 0.30f + droite * (cote * 0.20f) + Vector3.up * (-0.12f + 0.07f * bat);
            Vector3 cible = Vector3.Lerp(Vector3.Lerp(anime, leve, bras), Poignet(c), appui);
            float poids = Mathf.Max(appui, bras);
            if (poids < 0.001f) continue;
            float manque = Squelette.DeuxOsDirect(b, cible, (-Vector3.up + droite * (cote * 0.6f) - vers * 0.3f).normalized);
            if (t is > 0.15f and < Appui && appui > 0.99f) { Appuye = true; Manque = Mathf.Max(Manque, manque); }
            Quaternion plat = Main(c, -normale[c], (pose[c] - Poignet(c)).normalized + vers * 0.5f), ouverte = Main(c, Vector3.up + vers * 0.35f, vers + droite * (cote * 0.5f));
            b.bas.rotation = Quaternion.Slerp(animee, Quaternion.Slerp(ouverte, plat, appui > bras ? 1f : 0f), poids);
        }
        // Il regarde le conducteur
        float regarde = Mathf.SmoothStep(0f, 1f, t / 0.2f) * (1f - Mathf.SmoothStep(0f, 1f, (t - Proteste) / (Fin - Proteste)));
        Vector3 yeux = voiture.transform.TransformPoint(-0.37f, 1.1f, 0f) - corps.Tete.position;
        float lacet = Mathf.Clamp(Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(yeux, Vector3.up), Vector3.up), -70f, 70f);
        corps.Tete.rotation = Quaternion.AngleAxis(lacet * regarde, Vector3.up) * corps.Tete.rotation;
        // et secoue la tête
        corps.Tete.rotation = Quaternion.AngleAxis(8f * Mathf.Sin((t - Appui) * 9f) * bras, Vector3.up) * corps.Tete.rotation;
    }

    // Le point de la carrosserie le plus proche de cette main
    private Vector3 SurLaTole(Vector3 devant)
    {
        Vector3 pres = voiture.ClosestBodyPoint(devant);
        float d = float.PositiveInfinity;
        foreach (var c in tole)
        {
            if (c == null || !c.enabled) continue;
            Vector3 q = c.ClosestPoint(devant);
            float e = (q - devant).sqrMagnitude;
            if (e < d) (d, pres) = (e, q);
        }
        return pres;
    }

    // Le capot est plus bas que ses bras : le dos se plie, juste ce qu'il faut
    private void SePencher(Vector3 droite, float part)
    {
        if (part < 0.001f) return;
        int os = corps.Colonne.Length;
        for (int essai = 0; essai < 2; essai++)
        {
            float angle = 0f;
            for (int c = 0; c < 2; c++)
            {
                var b = corps.Bras[c];
                Vector3 vise = Poignet(c) - b.haut.position;
                float manque = vise.magnitude - b.longueur * 0.96f;
                float gain = Vector3.Dot(Vector3.Cross(droite, b.haut.position - corps.Colonne[0].position), vise.normalized) * 0.8f;
                if (manque > 0f && gain > 0.05f) angle = Mathf.Max(angle, manque / gain * Mathf.Rad2Deg);
            }
            angle = Mathf.Min(angle, essai == 0 ? 56f : 16f) * part;
            // Surtout au niveau des hanches ; la tête se redresse pour voir la voiture
            for (int i = 0; i < os; i++) corps.Colonne[i].rotation = Quaternion.AngleAxis(angle * (i == 0 ? 0.7f : 0.3f / (os - 1)), droite) * corps.Colonne[i].rotation;
            corps.Tete.rotation = Quaternion.AngleAxis(-angle * 0.45f, droite) * corps.Tete.rotation;
        }
    }

    // Plié en deux, il lui manque encore un peu : le bassin suit, les pieds restent où ils sont et les genoux fléchissent
    private void Avancer(Vector3 vers, float part)
    {
        if (part < 0.001f) return;
        Vector3 pousse = Vector3.zero;
        for (int c = 0; c < 2; c++)
        {
            var b = corps.Bras[c];
            Vector3 vise = Poignet(c) - b.haut.position;
            float manque = vise.magnitude - b.longueur * 0.97f;
            if (manque > 0f && manque * manque > pousse.sqrMagnitude) pousse = vise.normalized * manque;
        }
        if (pousse == Vector3.zero) return;
        float bas = Mathf.Clamp(-pousse.y, 0f, 0.13f), devant = Mathf.Clamp(Vector3.Dot(pousse, vers), 0f, 0.22f);
        for (int j = 0; j < 2; j++) (cheville[j], pied[j]) = (corps.Jambes[j].bas.position, corps.Jambes[j].bas.rotation);
        corps.Bassin.position += (vers * devant + Vector3.down * bas) * part;
        for (int j = 0; j < 2; j++)
        {
            Squelette.DeuxOsDirect(corps.Jambes[j], cheville[j], vers + Vector3.up * 0.1f);
            corps.Jambes[j].bas.rotation = pied[j];
        }
    }
    private readonly Vector3[] cheville = new Vector3[2];
    private readonly Quaternion[] pied = new Quaternion[2];

    // Ses doigts touchent la tôle, le poignet reste un peu plus haut, du côté de l'épaule
    private Vector3 Poignet(int c) => pose[c] + normale[c] * 0.025f + (corps.Bras[c].haut.position - pose[c]).normalized * 0.085f;

    // Main orientée : paume et doigts dans ces directions
    private Quaternion Main(int c, Vector3 paume, Vector3 doigts)
    {
        paume.Normalize();
        doigts = Vector3.ProjectOnPlane(doigts, paume).normalized;
        Vector3 pouce = c == 0 ? Vector3.Cross(doigts, paume) : Vector3.Cross(paume, doigts);
        return Quaternion.LookRotation(doigts, pouce) * Quaternion.Inverse(corps.Doigts[c].Repere);
    }
}
