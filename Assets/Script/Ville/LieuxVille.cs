using System;
using System.Collections.Generic;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>
/// Le registre de la ville : ce qu'est chaque bâtiment et où sont tous les lieux, même là où rien n'est chargé. Fait pour la future carte du jeu.
/// Écrit par « Tunis Noir → Ville → Registre des lieux ». Ne se modifie pas à la main : on note un bâtiment dans la fenêtre « Bâtiments ».
/// </summary>
public class LieuxVille : ScriptableObject
{
    [Tooltip("Un par bâtiment.")] public BlocVille[] blocs = new BlocVille[0];
    [Tooltip("Banques, cafés, écoles, plages, gares… Plusieurs peuvent être dans le même bâtiment.")] public LieuVille[] lieux = new LieuVille[0];
    [NonSerialized] private Dictionary<long, int> parId;

    /// <summary>Le registre de la ville affichée, ou null.</summary>
    public static LieuxVille Actif => AffichageVille.Active != null && AffichageVille.Active.Reglages != null ? AffichageVille.Active.Reglages.lieux : null;
    private void OnEnable() => parId = null;
    private void OnValidate() => parId = null;

    public bool Bloc(long id, out BlocVille b)
    {
        if (parId == null) { parId = new Dictionary<long, int>(blocs.Length); for (int i = 0; i < blocs.Length; i++) parId[blocs[i].id] = i; }
        if (parId.TryGetValue(id, out int k)) { b = blocs[k]; return true; } b = default; return false;
    }
    /// <summary>Tous les lieux de ce genre (« banque ») ou de cette famille. sansLesSupposes : seulement ce que la carte ou l'équipe dit.</summary>
    public IEnumerable<LieuVille> DuGenre(string genre, bool sansLesSupposes = false) { foreach (var l in lieux) if (l.genre == genre && !(sansLesSupposes && l.origine == OrigineLieu.Suppose)) yield return l; }
    public IEnumerable<LieuVille> DeLaFamille(FamilleLieu f, bool sansLesSupposes = false) { foreach (var l in lieux) if (l.famille == f && !(sansLesSupposes && l.origine == OrigineLieu.Suppose)) yield return l; }
    /// <summary>Le lieu de ce genre le plus proche, à vol d'oiseau. Faux s'il n'y en a pas.</summary>
    public bool PlusProche(string genre, Vector3 p, out LieuVille lieu, bool sansLesSupposes = false)
    {
        float mieux = float.MaxValue; lieu = default; for (int i = 0; i < lieux.Length; i++) { if (lieux[i].genre != genre || sansLesSupposes && lieux[i].origine == OrigineLieu.Suppose) continue; float d = (new Vector2(lieux[i].place.x, lieux[i].place.z) - new Vector2(p.x, p.z)).sqrMagnitude; if (d < mieux) { mieux = d; lieu = lieux[i]; } } return mieux < float.MaxValue;
    }
    /// <summary>La couleur d'une famille, la même sur toutes les cartes.</summary>
    public static Color32 Couleur(FamilleLieu f) { uint c = Couleurs[(int)f]; return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255); }
    // Dans l'ordre de FamilleLieu
    private static readonly uint[] Couleurs = { 0xC9C3B8, 0xF28E2B, 0xE15759, 0x2E9E5B, 0xB07AA1, 0xE83E8C, 0xEDC948, 0x4E79A7, 0x1F3A68, 0x6B4FBB, 0x17A2B8, 0x8C6D5A, 0x0B7A75, 0x9C3D10, 0x9ACD32, 0x7FBF7F, 0xE3DFD7, 0x8A8A8A };
}

/// <summary>Un bâtiment sur la carte : sa forme, son contour au sol et ses lieux (lieux[premierLieu] et les suivants).</summary>
[Serializable]
public struct BlocVille
{
    public long id; [Tooltip("Ce qu'on affiche : « banque », ou « immeuble » s'il n'y a pas de lieu.")] public string genre; [Tooltip("maison, immeuble, entrepôt…")] public string forme; public FamilleLieu famille; public OrigineLieu origine;
    public string adresse, quartier; public Vector3 centre; public float hauteur; public int niveaux; public Vector2[] contour; public int premierLieu, lieux;
}

/// <summary>Un lieu sur la carte. batiment vaut 0 pour une plage, un parc, une gare sans bâtiment.</summary>
[Serializable]
public struct LieuVille { public string genre; public FamilleLieu famille; public OrigineLieu origine; public long batiment; public string adresse, quartier; public Vector3 place; [Tooltip("Le tour du terrain, s'il y en a un.")] public Vector2[] contour; }
