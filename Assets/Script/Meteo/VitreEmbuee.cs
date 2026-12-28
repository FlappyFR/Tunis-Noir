using UnityEngine;

/// <summary>La vitrine d'un café plein, l'hiver (docs/METEO.md, partie 6) : on n'y devine que des silhouettes. À poser sur un carré (Quad) devant la vitre, l'axe bleu vers l'intérieur.</summary>
[RequireComponent(typeof(MeshRenderer))]
[DisallowMultipleComponent]
public class VitreEmbuee : MonoBehaviour
{
    [Tooltip("Embuée entre ces deux heures : quand il y a du monde.")] public Vector2 heures = new Vector2(7f, 23f);
    /// <summary>De 0 à 1.</summary>
    public float Valeur { get; private set; }
    private MeshRenderer rendu;
    private MaterialPropertyBlock bloc;
    private float prochain;

    private void Start()
    {
        rendu = GetComponent<MeshRenderer>(); rendu.sharedMaterial = Buee.Matiere; rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rendu.enabled = false;
        bloc = new MaterialPropertyBlock();
        Vector3 s = transform.lossyScale;
        bloc.SetMatrix("_VersPlan", Matrix4x4.Scale(s)); bloc.SetVector("_Bords", new Vector4(0f, 0f, s.x * 0.5f, s.y * 0.5f)); bloc.SetFloat("_Dehors", -1f); bloc.SetFloat("_Clair", 0f);
    }

    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1f;
        float h = HeureJeu.Heure, avant = Valeur;
        Valeur = Meteo.Actif && Buee.Actif && h >= heures.x && h < heures.y ? 0.95f * (1f - EtatMeteo.Passage(9f, 14f, Meteo.Etat.temperature)) : 0f;
        rendu.enabled = Valeur > 0.01f;
        if (rendu.enabled && !Mathf.Approximately(avant, Valeur)) { bloc.SetFloat("_Buee", Valeur); rendu.SetPropertyBlock(bloc); }
    }
}
