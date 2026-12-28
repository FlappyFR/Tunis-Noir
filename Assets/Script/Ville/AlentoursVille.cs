using UnityEngine;

/// <summary>Ce qui entoure la ville, prêt à être affiché : fond de la mer, terres voisines, Boukornine, échelles des quais. Fabriqué à l'import (docs/TERRAIN.md).</summary>
public class AlentoursVille : ScriptableObject
{
    public Mesh[] fonds = new Mesh[0]; public Mesh terres, boukornine; [Tooltip("La terre hors de La Goulette : une plaine grise et vide.")] public Mesh dehors; public Vector3 sommet;
    public EchelleDeQuai[] echelles = new EchelleDeQuai[0];
}
[System.Serializable] public struct EchelleDeQuai { public Vector3 pied; public Vector3 versLEau; public float hauteur; }
