using UnityEngine;
using UnityEngine.UI;

/// <summary>Une case de la roue des armes : une part d'anneau. Dessinée seulement quand elle change.</summary>
[AddComponentMenu("")] // créé par RoueDesArmes
[RequireComponent(typeof(CanvasRenderer))]
public class SecteurDeRoue : MaskableGraphic
{
    private float rayonInterieur, rayonExterieur, angleCentre, largeur, ecart;

    /// <summary>angleCentre : 0 = en haut, dans le sens des aiguilles d'une montre. ecart : espace entre deux cases, en pixels.</summary>
    public void Definir(float interieur, float exterieur, float centre, float angle, float espace)
    {
        rayonInterieur = interieur;
        rayonExterieur = exterieur;
        angleCentre = centre;
        largeur = angle;
        ecart = espace;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int pas = Mathf.Max(2, Mathf.CeilToInt(largeur / 3f));
        for (int i = 0; i <= pas; i++)
        {
            Ajouter(vh, rayonInterieur, i / (float)pas);
            Ajouter(vh, rayonExterieur, i / (float)pas);
            if (i == 0) continue;
            int k = i * 2;
            vh.AddTriangle(k - 2, k - 1, k + 1);
            vh.AddTriangle(k - 2, k + 1, k);
        }
    }

    private void Ajouter(VertexHelper vh, float rayon, float t)
    {
        // L'espace entre deux cases garde la même épaisseur près du centre et au bord
        float retrait = ecart * 0.5f / rayon * Mathf.Rad2Deg;
        float angle = (angleCentre + Mathf.Lerp(-largeur * 0.5f + retrait, largeur * 0.5f - retrait, t)) * Mathf.Deg2Rad;
        vh.AddVert(new Vector3(Mathf.Sin(angle) * rayon, Mathf.Cos(angle) * rayon), color, Vector2.zero);
    }
}
