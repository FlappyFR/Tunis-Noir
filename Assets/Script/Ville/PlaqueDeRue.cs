using UnityEngine;

/// <summary>
/// Une plaque de rue. Provisoire : pour mettre ton modèle Blender, ouvre le prefab, remplace l'enfant « Modele », et cale les rectangles « Nom » sur ta plaque.
/// Chaque « Nom » est un rectangle transparent de 76 × 28,5 cm où le jeu écrit la rue, en arabe et en français.
/// </summary>
[DisallowMultipleComponent]
public class PlaqueDeRue : MonoBehaviour
{
    [Tooltip("Les rectangles où s'écrit le nom : un sur un mur, deux sur un poteau.")] [SerializeField] private MeshFilter[] noms = new MeshFilter[0];
    [Tooltip("Caché quand deux plaques partagent le même poteau. Vide pour une plaque au mur.")] [SerializeField] private GameObject poteau;
    public MeshFilter[] Noms => noms;
    /// <summary>La rue écrite dessus : son rang dans LieuxVille.rues.</summary>
    public int Rue { get; private set; } = -1;
    public void Relier(MeshFilter[] rectangles, GameObject pied) { noms = rectangles; poteau = pied; }
    public void Ecrire(int rue, Mesh nom, bool avecPoteau) { Rue = rue; foreach (var n in noms) if (n != null) n.sharedMesh = nom; if (poteau != null && poteau.activeSelf != avecPoteau) poteau.SetActive(avecPoteau); }
}
