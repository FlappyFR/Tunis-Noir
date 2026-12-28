using System.Collections.Generic;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>
/// Montre les plaques de rue proches du joueur. Où elles sont : LieuxVille.panneaux. Tout vient d'une réserve faite au départ : rien n'est créé en roulant.
/// Les noms sont dans une seule image, rangés dans l'ordre de LieuxVille.rues.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public class PanneauxVille : MonoBehaviour
{
    /// <summary>Les cases de l'image des noms : colonnes, pixels d'une case, côté de l'image.</summary>
    public const int Colonnes = 10, CaseX = 408, CaseY = 153, Image = 4096; public const float Large = 0.76f, Haut = Large * CaseY / CaseX;
    [SerializeField] private PlaqueDeRue mur, poteau; [Tooltip("Une plaque se montre à partir de cette distance, en mètres.")] [SerializeField, Min(20f)] private float portee = 90f;
    public static PanneauxVille Actif { get; private set; }
    public void Regler(PlaqueDeRue auMur, PlaqueDeRue surPoteau) { mur = auMur; poteau = surPoteau; Vider(); }

    private LieuxVille registre; private PlaqueDeRue[] posees; private Mesh[] noms; private readonly Stack<PlaqueDeRue> mursLibres = new Stack<PlaqueDeRue>(), poteauxLibres = new Stack<PlaqueDeRue>();
    /// <summary>La plaque affichée en ce moment pour ce panneau, ou null.</summary>
    public PlaqueDeRue Posee(int panneau) => posees != null && panneau >= 0 && panneau < posees.Length ? posees[panneau] : null;
    public int Affichees { get; private set; }

    private void OnEnable() { Actif = this; Vider(); }
    private void OnDisable() { Vider(); if (Actif == this) Actif = null; }
    private void Vider()
    {
        for (int i = transform.childCount - 1; i >= 0; i--) Jeter(transform.GetChild(i).gameObject); if (noms != null) foreach (var m in noms) Jeter(m); noms = null; posees = null; registre = null; mursLibres.Clear(); poteauxLibres.Clear(); Affichees = 0;
    }
    private static void Jeter(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

    /// <summary>Appelé par AffichageVille quatre fois par seconde.</summary>
    public void Suivre(Vector3 oeil, LieuxVille r)
    {
        if (r == null || mur == null || poteau == null) return; if (registre != r || posees == null || posees.Length != r.panneaux.Length) Preparer(r);
        float dedans = portee * portee, dehors = (portee + 10f) * (portee + 10f); var l = r.panneaux;
        for (int i = 0; i < l.Length; i++)
        {
            float d = (l[i].place - oeil).sqrMagnitude; bool la = posees[i] != null; if (la && d > dehors) { (l[i].support == SupportPanneau.Mur ? mursLibres : poteauxLibres).Push(posees[i]); posees[i].gameObject.SetActive(false); posees[i] = null; Affichees--; }
            else if (!la && d < dedans) { var p = Prendre(l[i].support); p.transform.SetLocalPositionAndRotation(l[i].place, Quaternion.Euler(0f, l[i].angle, 0f)); p.Ecrire(l[i].rue, noms[l[i].rue], l[i].support != SupportPanneau.PoteauPartage); p.gameObject.SetActive(true); posees[i] = p; Affichees++; }
        }
    }
    private void Preparer(LieuxVille r)
    {
        Vider(); registre = r; var l = r.panneaux; posees = new PlaqueDeRue[l.Length]; noms = new Mesh[r.rues.Length]; for (int i = 0; i < noms.Length; i++) noms[i] = Nom(i);
        // Autant de plaques d'avance qu'à l'endroit le plus chargé de la ville
        float d2 = (portee + 10f) * (portee + 10f); int murs = 0, pieds = 0; for (int i = 0; i < l.Length; i++) { int m = 0, p = 0; for (int j = 0; j < l.Length; j++) if ((l[i].place - l[j].place).sqrMagnitude < d2) { if (l[j].support == SupportPanneau.Mur) m++; else p++; } murs = Mathf.Max(murs, m); pieds = Mathf.Max(pieds, p); }
        for (int i = 0; i < murs + 4; i++) mursLibres.Push(Neuve(mur)); for (int i = 0; i < pieds + 4; i++) poteauxLibres.Push(Neuve(poteau));
    }
    private PlaqueDeRue Prendre(SupportPanneau s) { var libres = s == SupportPanneau.Mur ? mursLibres : poteauxLibres; return libres.Count > 0 ? libres.Pop() : Neuve(s == SupportPanneau.Mur ? mur : poteau); }
    private PlaqueDeRue Neuve(PlaqueDeRue modele) { var p = Instantiate(modele, transform, false); p.gameObject.SetActive(false); foreach (var t in p.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave; return p; }

    /// <summary>Le rectangle qui montre la case de cette rue. Il regarde vers l'avant (Z).</summary>
    public static Mesh Nom(int rue)
    {
        float x0 = (rue % Colonnes * CaseX + 0.5f) / Image, x1 = ((rue % Colonnes + 1) * CaseX - 0.5f) / Image, y1 = 1f - (rue / Colonnes * CaseY + 0.5f) / Image, y0 = 1f - ((rue / Colonnes + 1) * CaseY - 0.5f) / Image; const float l = Large * 0.5f, h = Haut * 0.5f;
        var m = new Mesh { name = "Nom de rue " + rue, hideFlags = HideFlags.DontSave }; m.SetVertices(new[] { new Vector3(-l, -h), new Vector3(l, -h), new Vector3(l, h), new Vector3(-l, h) }); m.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward }); m.SetTangents(new[] { new Vector4(-1f, 0f, 0f, -1f), new Vector4(-1f, 0f, 0f, -1f), new Vector4(-1f, 0f, 0f, -1f), new Vector4(-1f, 0f, 0f, -1f) });
        // Vu de face, la droite de celui qui lit est à gauche de la plaque
        m.SetUVs(0, new[] { new Vector2(x1, y0), new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1) }); m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); m.RecalculateBounds(); return m;
    }
}
