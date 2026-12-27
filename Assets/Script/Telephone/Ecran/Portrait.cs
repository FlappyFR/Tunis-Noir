using UnityEngine;
using UnityEngine.UI;

/// <summary>Le rond d'un contact : sa photo, ou son initiale sur sa couleur.</summary>
public static class Portrait
{
    public static RectTransform Dessiner(Transform parent, FicheContact c, float x, float y, float cote)
    {
        var rond = PageTelephone.Forme(parent, x, y, cote, cote, c != null ? c.couleur : Color.gray, ThemeTelephone.Arrondi(Mathf.RoundToInt(cote * 0.5f)), "Portrait");
        if (c != null && c.photo != null)
        {
            rond.color = Color.white;
            rond.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            PageTelephone.Photo(rond.transform, 0f, 0f, cote, cote, c.photo);
        }
        else if (c != null && (c.Groupe || c.secours)) PageTelephone.Icone(rond.transform, c.secours ? "e548" : "e7ef", 0f, 0f, cote, Mathf.RoundToInt(cote * 0.56f), Color.white);
        else PageTelephone.Ecrire(rond.transform, c != null ? c.Initiale : "?", 0f, 0f, cote, cote, Mathf.RoundToInt(cote * 0.46f), Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        return rond.rectTransform;
    }
}
