using UnityEngine;
using UnityEngine.UI;

/// <summary>Un repère discret vers un endroit : un petit losange et la distance. Il disparaît tout seul quand le joueur arrive près. Un seul à la fois.</summary>
[DefaultExecutionOrder(210)] // après toutes les caméras
[DisallowMultipleComponent]
public class RepereDeLieu : MonoBehaviour
{
    private static RepereDeLieu actuel;
    private static Camera oeil;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { actuel = null; oeil = null; }

    /// <summary>La caméra du joueur, à pied ou en voiture (elle n'a pas l'étiquette MainCamera).</summary>
    public static Camera Oeil
    {
        get
        {
            if (oeil == null || !oeil.isActiveAndEnabled) { var c = FindAnyObjectByType<ThirdPersonCamera>(FindObjectsInactive.Include); oeil = c != null ? c.GetComponent<Camera>() : Camera.main; }
            return oeil;
        }
    }

    public static string Montre => actuel != null && actuel.cle != "" ? actuel.cle : "";
    public static float Distance => actuel != null ? actuel.distance : 0f;

    private string cle = "";
    private Vector3 place;
    private float fin, opacite, distance;
    private RectTransform racine;
    private CanvasGroup groupe;
    private Text texte;

    /// <summary>fin : il s'efface à cette distance, en mètres.</summary>
    public static void Montrer(string cle, Vector3 place, float fin = 30f)
    {
        if (actuel == null) actuel = Creer();
        (actuel.cle, actuel.place, actuel.fin) = (cle, place, fin);
        actuel.gameObject.SetActive(true);
    }

    public static void Retirer(string cle) { if (actuel != null && actuel.cle == cle) actuel.cle = ""; }

    private static RepereDeLieu Creer()
    {
        var r = InterfaceJeu.Cadre("Repère de lieu", InterfaceJeu.Racine, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 60f));
        r.SetAsFirstSibling(); // derrière le reste de l'interface
        var o = r.gameObject.AddComponent<RepereDeLieu>();
        o.racine = r;
        o.groupe = r.gameObject.AddComponent<CanvasGroup>();
        o.groupe.interactable = o.groupe.blocksRaycasts = false;
        var ombre = InterfaceJeu.Rectangle("Ombre", r, new Vector2(0.5f, 0.5f), new Vector2(0f, 9f), new Vector2(17f, 17f), new Color(0f, 0f, 0f, 0.55f));
        var point = InterfaceJeu.Rectangle("Losange", r, new Vector2(0.5f, 0.5f), new Vector2(0f, 9f), new Vector2(11f, 11f), Color.white);
        ombre.rectTransform.localRotation = point.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        o.texte = InterfaceJeu.Texte("Distance", r, new Vector2(0.5f, 0.5f), new Vector2(0f, -17f), new Vector2(120f, 26f), 19, TextAnchor.MiddleCenter, Color.white);
        o.texte.font = ReglagesTelephone.ParDefaut.Police(2);
        o.texte.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
        return o;
    }

    private void LateUpdate()
    {
        var c = Oeil;
        if (c == null || Telephone.DuJoueur == null) { groupe.alpha = 0f; return; }
        distance = Vector3.Distance(Telephone.DuJoueur.transform.position, place);
        if (distance <= fin) cle = "";
        opacite = Mathf.MoveTowards(opacite, cle != "" ? 0.8f : 0f, Time.deltaTime / 0.4f);
        groupe.alpha = opacite;
        if (opacite <= 0f) { gameObject.SetActive(false); return; }
        Vector3 v = c.WorldToViewportPoint(place + Vector3.up * 1.7f);
        Vector2 p = new Vector2(v.x - 0.5f, v.y - 0.5f);
        if (v.z < 0f) p = -p;
        // Hors de l'image : il glisse le long du bord, du bon côté
        const float Bord = 0.44f;
        float plus = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
        if (v.z < 0f && plus < Bord) p *= Bord / Mathf.Max(plus, 0.001f);
        else if (plus > Bord) p *= Bord / plus;
        Vector2 taille = ((RectTransform)InterfaceJeu.Racine).rect.size;
        racine.anchoredPosition = Vector2.Scale(p, taille);
        string s = distance < 1000f ? $"{Mathf.RoundToInt(distance / 5f) * 5} m" : $"{distance / 1000f:0.0} km".Replace('.', ',');
        if (texte.text != s) texte.text = s;
    }
}
