using System;
using System.Collections.Generic;
using UnityEngine;
#if !VILLE_SANS_ADDRESSABLES
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

/// <summary>Va chercher les carrés de 100 m avec Addressables, et les rend quand on n'en a plus besoin (docs/BATIMENTS.md, partie 17).</summary>
public static class ChargeurVille
{
    /// <summary>Dans l'éditeur, hors du jeu : lit directement le carré. Posé par les outils de l'éditeur.</summary>
    public static Func<Vector2Int, CarreVille> SansJouer;
#if !VILLE_SANS_ADDRESSABLES
    private static readonly Dictionary<Vector2Int, AsyncOperationHandle<CarreVille>> prises = new Dictionary<Vector2Int, AsyncOperationHandle<CarreVille>>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => prises.Clear();
#endif
    public static void Demander(Vector2Int c, Action<CarreVille> recu, bool toutDeSuite)
    {
        if (!Application.isPlaying) { recu(SansJouer?.Invoke(c)); return; }
#if !VILLE_SANS_ADDRESSABLES
        var h = Addressables.LoadAssetAsync<CarreVille>(CarreVille.Nom(c)); prises[c] = h; if (toutDeSuite) h.WaitForCompletion();
        h.Completed += q => { if (q.Status != AsyncOperationStatus.Succeeded) Debug.LogError($"Carré {c} de la ville introuvable. Menu « Tunis Noir → Ville → Bâtiments »."); recu(q.Status == AsyncOperationStatus.Succeeded ? q.Result : null); };
#endif
    }
    public static void Rendre(Vector2Int c)
    {
#if !VILLE_SANS_ADDRESSABLES
        if (prises.TryGetValue(c, out var h)) { prises.Remove(c); if (h.IsValid()) Addressables.Release(h); }
#endif
    }
}
