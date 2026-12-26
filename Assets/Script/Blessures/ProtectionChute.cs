using UnityEngine;

/// <summary>
/// Conscient, il se protège en tombant (docs/REACTIONS_AUX_BALLES.md, partie 5) : la main la plus proche va au sol avant le torse, la tête se rentre.
/// Garde aussi le corps au-dessus du vrai sol pendant la chute animée. Mort ou inconscient : rien de tout cela.
/// </summary>
[DefaultExecutionOrder(49)] // après la pose et les réactions, avant les pieds et les mains
[RequireComponent(typeof(CorpsPNJ))]
[DisallowMultipleComponent]
public class ProtectionChute : MonoBehaviour
{
    [Tooltip("Il voit venir le sol ce temps à l'avance, en secondes.")] [SerializeField] private float prevoit = 0.42f;
    [Tooltip("La main y va en ce temps.")] [SerializeField] private float duree = 0.14f;

    /// <summary>Main qui va au sol : 0 gauche, 1 droite, -1 aucune.</summary>
    public int Main { get; private set; } = -1;
    /// <summary>Il s'est protégé pendant cette chute.</summary>
    public bool SEstProtege { get; private set; }
    /// <summary>Temps prévu avant que le torse touche, en secondes.</summary>
    public float TempsAvantLeSol { get; private set; } = 9f;

    private CorpsPNJ corps;
    private Blessures blessures;
    private ArmePNJ arme;
    private AppuiDecor appui;
    private Vector3 point, avant;
    private float vitesseY, soulevement, rentre;
    private bool chute, vue;

    private void Awake() { corps = GetComponent<CorpsPNJ>(); TryGetComponent(out blessures); }
    private void OnEnable() => corps.Tombe += Commencer;
    private void OnDisable() => corps.Tombe -= Commencer;

    private void Commencer()
    {
        (Main, SEstProtege, vue, vitesseY, soulevement, rentre, TempsAvantLeSol) = (-1, false, false, 0f, 0f, 0f, 9f);
        if (arme == null) TryGetComponent(out arme);
    }

    private ReactionBalle reaction;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!corps.EnChute || dt <= 0f) { Main = -1; return; }
        var s = corps.Squelette;
        CalmerLesBras(s);
        ResterAuDessus(s, dt);
        Transform buste = s.Colonne[^1];
        Vector3 p = buste.position, v = vue ? (p - avant) / dt : Vector3.zero;
        vitesseY = vue ? Mathf.Lerp(vitesseY, v.y, 0.5f) : 0f;
        avant = p;
        vue = true;
        if (!corps.ChuteConsciente || !corps.Proche) return;
        if (reaction == null) TryGetComponent(out reaction);
        if (reaction != null && reaction.Niveau != Detail.Complet) { Main = -1; return; }
        // Il va toucher le sol dans tant de secondes
        corps.Sol(p, out float sol, out Vector3 normale);
        float h = Mathf.Max(0f, p.y - sol - 0.16f), g = 9.81f, bas = Mathf.Max(0f, -vitesseY);
        TempsAvantLeSol = (-bas + Mathf.Sqrt(bas * bas + 2f * g * h)) / g;
        if (TempsAvantLeSol < prevoit && Main < 0) Choisir(s, p, v);
        if (Main >= 0)
        {
            Vector3 epaule = s.Bras[Main].haut.position, vers = Vector3.ProjectOnPlane(point - epaule, Vector3.up);
            float portee = s.Bras[Main].longueur * 0.95f, bras = Mathf.Sqrt(Mathf.Max(0.01f, portee * portee - Mathf.Pow(Mathf.Max(0f, epaule.y - sol), 2f)));
            if (vers.magnitude > Mathf.Max(0.12f, bras)) point = epaule + vers.normalized * Mathf.Max(0.12f, bras); // à sa portée, sinon la main reste en l'air
            corps.Sol(new Vector3(point.x, epaule.y, point.z), out float y, out normale);
            point.y = y;
            corps.Mains.Poser(Main, point, normale, Vector3.ProjectOnPlane(vers + transform.forward * 0.05f, normale).normalized, 1f, duree);
            corps.Mains.Reserver(Main);
            SEstProtege = true;
        }
        // La tête se rentre et se tourne
        rentre = Mathf.MoveTowards(rentre, TempsAvantLeSol < prevoit ? 1f : 0f, dt / 0.2f);
        if (rentre > 0f)
        {
            bool enAvant = Vector3.Dot(s.Tete.rotation * Quaternion.Inverse(s.ReposTete) * Vector3.forward, Vector3.down) > 0f;
            Quaternion debout = s.Tete.rotation * Quaternion.Inverse(s.ReposTete);
            float cote = Main == 0 ? 1f : -1f;
            s.Tete.rotation = Quaternion.AngleAxis(rentre * (enAvant ? -18f : 24f), debout * Vector3.right) * Quaternion.AngleAxis(rentre * 32f * cote, debout * Vector3.up) * s.Tete.rotation;
        }
    }

    // Sobre : un bras ne part pas en l'air comme au théâtre
    private void CalmerLesBras(Squelette s)
    {
        for (int c = 0; c < 2; c++)
        {
            var b = s.Bras[c];
            Vector3 d = (b.milieu.position - b.haut.position).normalized, haut = (s.Tete.position - s.Bassin.position).normalized;
            float monte = 90f - Vector3.Angle(d, haut); // angle au-dessus de l'épaule, par rapport au buste
            if (monte > -10f) b.haut.rotation = Quaternion.AngleAxis((monte + 10f) * 0.75f, Vector3.Cross(haut, d).normalized) * b.haut.rotation;
        }
    }

    // La plus proche de l'endroit où il tombe, si elle peut servir
    private void Choisir(Squelette s, Vector3 p, Vector3 v)
    {
        v.y = 0f;
        Vector3 la = p + Vector3.ClampMagnitude(v, 2f) * TempsAvantLeSol, axe = Vector3.ProjectOnPlane(p - s.Bassin.position, Vector3.up);
        float mieux = 9f;
        for (int c = 0; c < 2; c++)
        {
            if (!EstBonne(c)) continue;
            // À côté du torse, pas dessous
            Vector3 cote = Vector3.ProjectOnPlane(s.Bras[c].haut.position - s.Bras[1 - c].haut.position, Vector3.up).normalized;
            Vector3 q = la + cote * 0.24f + Vector3.ClampMagnitude(axe, 1f) * 0.12f;
            float d = Vector3.Distance(s.Bras[c].haut.position, q);
            if (d < mieux) (mieux, Main, point) = (d, c, q);
        }
    }

    private bool EstBonne(int c)
    {
        if (appui == null) TryGetComponent(out appui);
        if (appui != null && appui.Main == c) return false;
        if (arme != null && arme.EnMain != null && c == (arme.MainGauche ? 0 : 1)) return false;
        if (blessures != null) foreach (var q in blessures.Plaies) if (q.cote == c && CalculImpact.EstUnBras(q.zone) && !q.soignee) return false;
        return true;
    }

    // Le vrai sol monte parfois plus haut que celui de l'animation : pente, marche, trottoir
    private void ResterAuDessus(Squelette s, float dt)
    {
        float manque = 0f;
        Verifier(s.Bassin.position, 0.1f, ref manque);
        Verifier(s.Colonne[^1].position, 0.11f, ref manque);
        Verifier(s.Tete.position, 0.1f, ref manque);
        for (int c = 0; c < 2; c++) { Verifier(s.Jambes[c].milieu.position, 0.07f, ref manque); Verifier(s.Jambes[c].bas.position, 0.085f, ref manque); Verifier(s.Bras[c].milieu.position, 0.04f, ref manque); Verifier(s.Bras[c].bas.position, 0.03f, ref manque); }
        soulevement = manque > soulevement ? Mathf.MoveTowards(soulevement, manque, 2.5f * dt) : Mathf.MoveTowards(soulevement, manque, 0.5f * dt);
        soulevement = Mathf.Max(soulevement, manque - 0.025f);
        if (soulevement > 0f) s.Bassin.position += Vector3.up * soulevement;
    }

    private void Verifier(Vector3 p, float rayon, ref float manque)
    {
        if (corps.Sol(p, out float y, out _) && y + rayon - p.y < 0.45f) manque = Mathf.Max(manque, y + rayon - p.y);
    }
}
