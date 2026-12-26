using UnityEngine;

/// <summary>
/// Le corps subit la voiture : lancé vers l'extérieur en virage, vers l'avant au freinage, collé au siège à l'accélération, soulevé sur les bosses.
/// Tout passe par des ressorts : le corps a toujours un peu de retard, dépasse un peu, puis revient. La tête garde les yeux droits.
/// </summary>
[DefaultExecutionOrder(66)]
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class PoidsConducteur : MonoBehaviour
{
    [Header("Penchement, en degrés par m/s²")]
    [SerializeField] private float lateral = 1.2f;
    [SerializeField] private float lateralMaximum = 9f;
    [SerializeField] private float avant = 1f;
    [SerializeField] private float avantMaximum = 10f;
    [Tooltip("Le dossier arrête le dos : il ne s'enfonce que de tant de degrés.")] [SerializeField] private float mousseDuDossier = 1.5f;

    [Header("Ressort")]
    [Tooltip("Plus grand = plus vif.")] [SerializeField] private float vivacite = 12f;
    [Tooltip("Moins de 1 : il dépasse un peu avant de revenir.")] [SerializeField] private float amorti = 0.55f;

    [Header("Tête")]
    [Tooltip("Part du penchement que la tête compense pour garder les yeux droits.")] [Range(0f, 1f)] [SerializeField] private float compensation = 0.6f;
    [Tooltip("La nuque plie avec les à-coups, en degrés par m/s².")] [SerializeField] private float hochement = 0.55f;

    [Header("Ceinture")]
    [SerializeField] private float freinageQuiBloque = 6f;

    [Header("Bosses")]
    [Tooltip("Le bassin quitte le siège, en mètres au plus.")] [SerializeField] private Vector2 debattement = new Vector2(0.022f, 0.045f);

    private struct Ressort
    {
        public float x, v;
        public void Vers(float cible, float w, float z, float dt)
        {
            // Pas courts : stable même à 20 images par seconde
            for (float reste = Mathf.Min(dt, 0.1f); reste > 0f; reste -= 0.008f)
            {
                float d = Mathf.Min(reste, 0.008f);
                v += ((cible - x) * w * w - 2f * z * w * v) * d;
                x += v * d;
            }
        }
    }

    private CorpsConducteur corps;
    private Ressort cote, face, nuque, nuqueCote, bassin;

    /// <summary>Ceinture attachée : elle retient le buste.</summary>
    public bool Ceinture { get; set; }
    /// <summary>Penchement actuel, en degrés : x vers l'avant, z vers la droite.</summary>
    public Vector3 Penchement { get; private set; }
    /// <summary>Hauteur du bassin au-dessus de sa place, en mètres.</summary>
    public float Souleve => bassin.x;

    private void Awake() => corps = GetComponent<CorpsConducteur>();

    private void OnDisable() => Oublier();

    private void Oublier() => (cote, face, nuque, nuqueCote, bassin) = (default, default, default, default, default);

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!corps.Assis || corps.Libre.HasValue || dt <= 0f) { if (dt > 0f) { Oublier(); corps.Bassin = corps.Hochement = corps.TetePenchee = 0f; } return; }
        Transform v = corps.Voiture.transform;
        // Ce que ressent le corps : l'accélération de la voiture, et la pesanteur quand elle penche (roue sur un trottoir, dévers)
        Vector3 pente = -v.InverseTransformDirection(Physics.gravity), a = corps.Voiture.Conduite.Acceleration;
        float droite = a.x + pente.x, devant = a.z + pente.z;

        float versLaDroite = Mathf.Clamp(-droite * lateral, -lateralMaximum, lateralMaximum);
        float versLAvant = Mathf.Clamp(-devant * avant, -mousseDuDossier, avantMaximum);
        if (Ceinture && versLAvant > 0f)
        {
            versLAvant *= 0.5f;
            if (-devant > freinageQuiBloque) versLAvant = Mathf.Min(versLAvant, freinageQuiBloque * avant * 0.5f); // l'enrouleur se bloque
        }
        cote.Vers(versLaDroite, vivacite, amorti, dt);
        face.Vers(versLAvant, vivacite, amorti, dt);
        face.x = Mathf.Max(face.x, -mousseDuDossier * 1.6f);

        // Sur une bosse, le bassin quitte un peu le siège et le ventre se contracte
        float masse = -a.y * 0.55f;
        bassin.v += masse * dt;
        bassin.Vers(0f, 17f, 0.38f, dt);
        if (bassin.x < -debattement.x) { bassin.x = -debattement.x; bassin.v = Mathf.Max(0f, bassin.v); }
        if (bassin.x > debattement.y) { bassin.x = debattement.y; bassin.v = Mathf.Min(0f, bassin.v); }

        // La nuque plie plus vite que le dos, puis se redresse
        nuque.Vers(Mathf.Clamp(-devant * hochement, -5f, 8f) + Mathf.Clamp(a.y * 0.35f, -5f, 6f), 15f, 0.45f, dt);
        nuqueCote.Vers(versLaDroite * (1f - compensation), 14f, 0.5f, dt);

        Penchement = new Vector3(face.x, 0f, cote.x);
        corps.BustePoids = new Vector3(face.x + Mathf.Max(0f, bassin.x) * 90f, 0f, cote.x);
        corps.Bassin = bassin.x;
        corps.Hochement = nuque.x;
        corps.TetePenchee = nuqueCote.x;
    }
}
