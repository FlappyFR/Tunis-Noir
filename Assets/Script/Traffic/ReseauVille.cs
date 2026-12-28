using UnityEngine;

/// <summary>Ce qu'une voiture doit faire en arrivant au bout d'une rue.</summary>
public enum RegleCarrefour { Priorite, Cedez, Stop }

/// <summary>
/// Les rues de la ville pour la circulation (LA_GOULETTE_ROUTES.md, partie 11) : carrefours, sens, largeurs, priorités et passages piétons.
/// L'outil de la ville l'écrit avec les mêmes données que le sol et les marquages ; RoadNetwork le lit au lieu de la peinture du Terrain.
/// </summary>
public class ReseauVille : ScriptableObject
{
    [System.Serializable] public struct Rue
    {
        public string nom; [Tooltip("Numéros des carrefours au début et à la fin.")] public int a, b; [Tooltip("On ne roule que de a vers b.")] public bool sensUnique; public float largeur;
        [Tooltip("La règle pour qui arrive en a, puis en b.")] public RegleCarrefour versA, versB; public Vector3[] points;
    }
    [System.Serializable] public struct PassagePieton { public string rue; public Vector3 place; [Tooltip("Le sens de la rue.")] public Vector3 sens; }

    public Vector3[] noeuds = new Vector3[0]; public Rue[] rues = new Rue[0]; public PassagePieton[] passages = new PassagePieton[0];
    [Tooltip("Rues laissées de côté : trop étroites ou sans issue à cause d'un sens unique.")] public int laissees;
}
