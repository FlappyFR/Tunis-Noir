using System;
using UnityEngine;

/// <summary>La radio d'une voiture : allumée ou non, station, volume. Les gestes du conducteur l'appellent au moment où le doigt touche le bouton.</summary>
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class EmetteurRadio : MonoBehaviour
{
    public const int CranMaximum = 10;

    [Range(0, CranMaximum)] [SerializeField] private int cran = 6;

    public bool Allumee { get; private set; }
    /// <summary>Position du bouton de volume, de 0 à 10.</summary>
    public int Cran => cran;
    /// <summary>Combien de fois la station a changé, vers l'avant moins vers l'arrière.</summary>
    public int Rang { get; private set; }

    public event Action Change;

    public void Basculer() { Allumee = !Allumee; Change?.Invoke(); }
    public void ChangerDeStation(int sens) { if (!Allumee) return; Rang += Math.Sign(sens); Change?.Invoke(); }
    public void ReglerLeVolume(int crans) { cran = Mathf.Clamp(cran + crans, 0, CranMaximum); Change?.Invoke(); }
}
