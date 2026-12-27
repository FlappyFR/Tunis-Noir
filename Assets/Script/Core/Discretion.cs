using UnityEngine;

/// <summary>Le joueur voit-il cet endroit ? Rien n'apparaît ni ne disparaît sous ses yeux.</summary>
public static class Discretion
{
    private static readonly Vector3[] points = { new Vector3(0f, 1.3f, 0f), new Vector3(1f, 0.9f, 0f), new Vector3(-1f, 0.9f, 0f) };

    /// <summary>demi : moitié de la largeur de l'objet, en mètres (2 = une voiture). pres : toujours vu à moins de cette distance.</summary>
    public static bool Vue(Vector3 place, Transform joueur, Transform objet = null, float demi = 2f, float pres = 18f)
    {
        float d = Vector3.Distance(place, joueur.position);
        if (d < pres) return true;
        if (d > 300f) return false;
        var oeil = RepereDeLieu.Oeil;
        if (oeil == null) return true;
        if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(oeil), new Bounds(place + Vector3.up * 0.8f, new Vector3(demi * 2f + 1f, 2f, demi * 2f + 1f)))) return false;
        // Dans l'image : caché seulement si un mur est devant, à trois endroits
        Vector3 cote = Vector3.Cross(Vector3.up, place - oeil.transform.position).normalized;
        foreach (var p in points)
        {
            Vector3 vers = place + cote * p.x * demi + Vector3.up * p.y - oeil.transform.position;
            bool cache = false;
            foreach (var t in Physics.RaycastAll(oeil.transform.position, vers.normalized, vers.magnitude - 0.5f, ~0, QueryTriggerInteraction.Ignore))
                if (!(objet != null && t.transform.IsChildOf(objet)) && !t.transform.IsChildOf(joueur) && t.rigidbody == null) { cache = true; break; }
            if (!cache) return true;
        }
        return false;
    }
}
