using UnityEngine;

/// <summary>
/// En pleine course, il percute quelqu'un : une épaule en avant, le buste redressé, les deux mains sur l'autre pour se retenir.
/// Sans cela, sa tête entrerait dans la poitrine de l'autre pendant qu'il trébuche. Déclenché par Desequilibre.
/// </summary>
[DefaultExecutionOrder(46)] // après l'animation, avant MainsIK
[RequireComponent(typeof(Squelette), typeof(MainsIK))]
[DisallowMultipleComponent]
public class HeurterQuelquUn : MonoBehaviour
{
    [Tooltip("Le buste se redresse de cet angle, puis tourne de celui-ci, en degrés.")] [SerializeField] private Vector2 angles = new Vector2(34f, 26f);
    [SerializeField] private float duree = 0.55f, mainsPosees = 0.34f;

    public bool EnCours => temps < duree;

    private Squelette corps;
    private MainsIK mains;
    private Transform poitrine;
    private float temps = 99f, cote;

    private void Awake() { corps = GetComponent<Squelette>(); mains = GetComponent<MainsIK>(); }

    public void Commencer(Animator autre)
    {
        temps = 0f;
        poitrine = null;
        if (autre != null && autre.isHuman) { poitrine = autre.GetBoneTransform(HumanBodyBones.UpperChest); if (poitrine == null) poitrine = autre.GetBoneTransform(HumanBodyBones.Chest); }
        // L'épaule du côté où l'autre dépasse le plus
        cote = autre != null && transform.InverseTransformPoint(autre.transform.position).x < 0f ? -1f : 1f;
    }

    private void LateUpdate()
    {
        if (!EnCours || !corps.Valide || !corps.Animator.enabled) return;
        temps += Time.deltaTime;
        float w = Mathf.SmoothStep(0f, 1f, temps / 0.05f) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(duree * 0.5f, duree, temps));
        var dos = corps.Colonne;
        Quaternion tourne = Quaternion.AngleAxis(-cote * angles.y * w / dos.Length, Vector3.up) * Quaternion.AngleAxis(-angles.x * w / dos.Length, transform.right);
        foreach (var os in dos) os.rotation = tourne * os.rotation;
        if (corps.Cou != null) corps.Cou.rotation = Quaternion.AngleAxis(cote * angles.y * w * 0.8f, Vector3.up) * corps.Cou.rotation;
        if (poitrine == null || temps > mainsPosees) return;
        // Les mains arrivent sur sa poitrine et le repoussent
        Vector3 vers = Vector3.ProjectOnPlane(poitrine.position - transform.position, Vector3.up).normalized, droite = Vector3.Cross(Vector3.up, vers);
        for (int c = 0; c < 2; c++)
            mains.Poser(c, poitrine.position - vers * 0.15f + droite * (c == 0 ? -0.13f : 0.13f) + Vector3.down * 0.03f, -vers, Vector3.up + droite * (c == 0 ? -0.25f : 0.25f), 1f, 0.07f);
    }
}
