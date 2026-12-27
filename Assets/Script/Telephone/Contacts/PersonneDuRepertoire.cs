using System.Collections.Generic;
using UnityEngine;

/// <summary>Posé sur quelqu'un de la ville : c'est lui, ce contact. S'il meurt, il ne répond plus. S'il est à côté, il sort son propre téléphone.</summary>
[DisallowMultipleComponent]
public class PersonneDuRepertoire : MonoBehaviour
{
    [SerializeField] private FicheContact contact;
    public FicheContact Contact { get => contact; set => contact = value; }

    internal static readonly List<PersonneDuRepertoire> Toutes = new List<PersonneDuRepertoire>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Toutes.Clear();
    private void OnEnable() => Toutes.Add(this);
    private void OnDisable() => Toutes.Remove(this);

    public static PersonneDuRepertoire De(FicheContact c)
    {
        foreach (var p in Toutes) if (p != null && p.contact == c) return p;
        return null;
    }

    private EtatBlesse blesse;
    private void Start() => TryGetComponent(out blesse);
    private void Update() { if (blesse != null && contact != null && !blesse.EstVivant && !Repertoire.Etat(contact).mort) Repertoire.Etat(contact).mort = true; }
}
