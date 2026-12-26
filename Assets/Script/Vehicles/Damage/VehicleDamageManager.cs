using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reçoit chaque choc de VehicleDeformation et le distribue aux pièces détachables et aux vitres.
/// C'est le seul composant à régler sur une nouvelle voiture : lui donner un fichier VehicleDamageData.
/// Les points de vie, le moteur, les roues et la réparation complète sont gérés par VehicleDamage.
///
/// Pour essayer sans conduire : en Play, menu ⋮ de VehicleDeformation → « Simuler un choc ».
/// </summary>
[RequireComponent(typeof(VehicleDeformation), typeof(VehicleDetachableParts), typeof(VehicleGlassDamage))]
public class VehicleDamageManager : MonoBehaviour
{
    [Tooltip("Pièces détachables et vitres de ce modèle de voiture.")]
    [SerializeField] private VehicleDamageData data;

    public VehicleDetachableParts Parts { get; private set; }
    public VehicleGlassDamage Glass { get; private set; }

    private VehicleDeformation deformation;

    // Un gros choc casse vingt choses à la fois : on décide tout de suite, mais on crée les éclats et les pièces
    // sur quelques images (au moins une chose par image), pour que le jeu ne saccade pas
    private const double BudgetSeconds = 0.002;
    private readonly Queue<Action> work = new Queue<Action>();

    private void Awake()
    {
        deformation = GetComponent<VehicleDeformation>();
        Parts = GetComponent<VehicleDetachableParts>();
        Glass = GetComponent<VehicleGlassDamage>();
    }

    private void Start()
    {
        if (data == null)
        {
            Debug.LogWarning($"{name} : VehicleDamageManager n'a pas de fichier de réglages, les pièces et les vitres ne casseront pas.", this);
            return;
        }
        Parts.Init(data, work);
        Glass.Init(data, work);
        if (TryGetComponent<VehicleWheelDamage>(out var wheels)) wheels.UseDebris(data.debrisModel);
        ready = true;
        deformation.Crushed += OnCrushed;
    }

    private void OnDestroy()
    {
        if (deformation != null) deformation.Crushed -= OnCrushed;
    }

    private bool ready;

    /// <summary>Remet les pièces en place et les vitres à neuf (appelé par VehicleDamage.Repair).</summary>
    public void Repair()
    {
        work.Clear();
        if (!ready) return;
        Parts.Repair();
        Glass.Repair();
    }

    private void OnCrushed(CrushImpact[] impacts, int count)
    {
        // Les vitres d'abord : celle d'une portière doit recevoir le choc avant que la portière ne parte
        Glass.ApplyImpacts(impacts, count);
        Parts.ApplyImpacts(impacts, count);
    }

    private void Update()
    {
        double end = Time.realtimeSinceStartupAsDouble + BudgetSeconds;
        while (work.Count > 0)
        {
            work.Dequeue()();
            if (Time.realtimeSinceStartupAsDouble > end) return;
        }
    }

    // ------------------------------------------------------------------
    // Utilitaires partagés
    // ------------------------------------------------------------------

    internal static Transform FindDeep(Transform root, string objectName)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == objectName) return t;
        return null;
    }

    /// <summary>Boîte de tout ce que contient "part", dans le repère de la voiture.</summary>
    internal static Bounds BoundsInCar(Transform car, Transform part)
    {
        Bounds result = default;
        bool any = false;
        foreach (var r in part.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = r.localBounds;
            Matrix4x4 toCar = car.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 p = toCar.MultiplyPoint3x4(corner);
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return any ? result : new Bounds(car.InverseTransformPoint(part.position), Vector3.zero);
    }
}
