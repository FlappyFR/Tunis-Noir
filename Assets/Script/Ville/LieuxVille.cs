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
    [Tooltip("Toutes les rues, avec leur nom en français et en arabe.")] public RueVille[] rues = new RueVille[0];
    [Tooltip("Chaque coin où deux rues se croisent : la place des futures plaques.")] public CoinDeRue[] coins = new CoinDeRue[0];
    [Tooltip("Les plaques de rue posées dans la ville.")] public PanneauDeRue[] panneaux = new PanneauDeRue[0];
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
    /// <summary>La rue sous ce point ou à côté, jusqu'à cette distance de son milieu. Faux s'il n'y en a pas.</summary>
    public bool RueEn(Vector3 p, out RueVille rue, float max = 25f)
    {
        var q = new Vector2(p.x, p.z); float mieux = max * max; int r = -1; for (int i = 0; i < rues.Length; i++) { var b = rues[i].boite; if (p.x < b.xMin - max || p.x > b.xMax + max || p.z < b.yMin - max || p.z > b.yMax + max) continue; foreach (var t in rues[i].traits) for (int k = 1; k < t.points.Length; k++) { Vector2 a = t.points[k - 1], d = t.points[k] - a; float d2 = (a + d * Mathf.Clamp01(Vector2.Dot(q - a, d) / Mathf.Max(1e-4f, d.sqrMagnitude)) - q).sqrMagnitude; if (d2 < mieux) { mieux = d2; r = i; } } }
        rue = r < 0 ? default : rues[r]; return r >= 0;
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

/// <summary>Une rue : ses deux noms, comme sur une plaque tunisienne, et son tracé.</summary>
[Serializable]
public struct RueVille
{
    public string nom, nomArabe; [Tooltip("Invente : nom de fiction, à remplacer dès qu'on connaît le vrai.")] public OrigineNom origine; public string quartier; public float longueur, chaussee; public Rect boite; public TraitDeRue[] traits;
}
[Serializable] public struct TraitDeRue { public Vector2[] points; }
/// <summary>Un coin où passe une rue nommée et où elle en croise une autre. rue : son rang dans LieuxVille.rues. vers : la direction où elle part.</summary>
[Serializable] public struct CoinDeRue { public int rue; public Vector3 place; public Vector2 vers; }

/// <summary>Une plaque de rue. rue : son rang dans LieuxVille.rues. place : le milieu de la plaque sur un mur, le pied du poteau sinon. angle : où elle regarde, en degrés.</summary>
[Serializable] public struct PanneauDeRue { public int rue; public Vector3 place; public float angle; public SupportPanneau support; }

/// <summary>Un lieu sur la carte. batiment vaut 0 pour une plage, un parc, une gare sans bâtiment.</summary>
[Serializable]
public struct LieuVille { public string genre; public FamilleLieu famille; public OrigineLieu origine; public long batiment; public string adresse, quartier; public Vector3 place; [Tooltip("Le tour du terrain, s'il y en a un.")] public Vector2[] contour; }
