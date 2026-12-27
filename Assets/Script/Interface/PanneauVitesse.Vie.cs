using System.Linq;
using UnityEngine;

// Le même panneau (F7), pour la vie de la voiture : sons, pneus, feux, lumière, chaleur, défauts
public partial class PanneauVitesse
{
    private T Sur<T>() where T : Component => Conduite != null && Conduite.TryGetComponent<T>(out var x) ? x : null;

    private void Vie()
    {
        Ajouter("Moteur", () =>
        {
            var m = Sur<SonMoteur>();
            return m == null ? "–" : $"{m.Regime:0} tr/min, rapport {Conduite.Rapport}, charge {m.Charge * 100f:0} %, {string.Join(", ", m.Boucles().Select(b => $"{b.nom.Replace("Moteur_", "").Replace("Echappement_", "éch. ")} {b.volume * 100f:0}"))}";
        });
        AjouterInterrupteur("Vrai son de moteur", () => SonMoteur.Actif, v => SonMoteur.Actif = v);
        Ajouter("Pneus", () => Conduite == null ? "–" : $"glissement {string.Join(", ", Enumerable.Range(0, Conduite.NombreDeRoues).Select(i => Conduite.Roue(i).glissement.ToString("0.00")))}, {TracesPneus.Nombre} morceaux de trace");
        AjouterInterrupteur("Son des pneus", () => SonPneus.Actif, v => SonPneus.Actif = v);
        AjouterInterrupteur("Traces de pneus", () => TracesPneus.Actif, v => TracesPneus.Actif = v);
        AjouterInterrupteur("Fumée des pneus", () => TracesPneus.Fumee, v => TracesPneus.Fumee = v);
        Ajouter("Feux", () => Sur<FeuxVehicule>() is { } f ? $"{(f.Phares ? f.PleinsPhares ? "route" : "croisement" : "éteints")}{(f.Detresse ? ", détresse" : "")}{(f.Hesite != 0 ? ", un phare hésite" : "")}, {HalosFeux.Nombre} halos, {HalosFeux.LumieresAllumees} lumières" : "–");
        AjouterInterrupteur("Feux", () => FeuxVehicule.Actif, v => FeuxVehicule.Actif = v);
        AjouterInterrupteur("Halos des feux", () => HalosFeux.Actif, v => HalosFeux.Actif = v);
        AjouterInterrupteur("Feux qui éclairent la rue", () => HalosFeux.Eclaire, v => HalosFeux.Eclaire = v);
        Ajouter("Air", () => Sur<SonPassage>() is { } a ? $"vent {a.VolumeDuVent:0.00}, murs {a.VolumeDuMur(-1):0.00} et {a.VolumeDuMur(1):0.00}{(a.Couvert ? ", sous un toit" : "")}" : "–");
        AjouterInterrupteur("Vent", () => SonPassage.Vent, v => SonPassage.Vent = v);
        AjouterInterrupteur("Souffle des objets frôlés", () => SonPassage.Actif, v => SonPassage.Actif = v);
        Ajouter("Sillage", () => Sur<SillageVehicule>() is { } a ? $"force {a.Force:0.00}, {ReagitAuSillage.EnMouvement} objets en mouvement, {VehicleFx.RoadPuffs} bouffées de poussière" : "–");
        AjouterInterrupteur("Sillage", () => SillageVehicule.Actif, v => SillageVehicule.Actif = v);
        AjouterInterrupteur("Poussière de la route", () => SillageVehicule.Poussiere, v => SillageVehicule.Poussiere = v);
        AjouterInterrupteur("Passants frôlés", () => SillageVehicule.Passants, v => SillageVehicule.Passants = v);
        Ajouter("Nuit", () => $"nuit {HalosFeux.Nuit:0.00}, traînées {LumieresNuit.Etire:0.00}, {LumieresNuit.Allumees} lampadaires sur la voiture");
        AjouterInterrupteur("Traînées des lumières", () => LumieresNuit.Trainees, v => LumieresNuit.Trainees = v);
        AjouterInterrupteur("Balayage des lampadaires", () => LumieresNuit.Balayage, v => LumieresNuit.Balayage = v);
        Ajouter("Soleil", () => $"contre-jour {LumiereConduite.ContreJour:0.00}, voile {LumiereConduite.ForceDuVoile:0.00}, ciel {LumiereConduite.Ciel:P0}, luminosité {LumiereConduite.Exposition:+0.00;-0.00;0}, pare-brise {(Sur<PareBriseSale>() is { } s ? s.Visible.ToString("0.00") : "–")}");
        AjouterInterrupteur("Éblouissement", () => LumiereConduite.Voile, v => LumiereConduite.Voile = v);
        AjouterInterrupteur("Réflexes face au soleil", () => LumiereConduite.Reflexes, v => LumiereConduite.Reflexes = v);
        AjouterInterrupteur("Yeux qui s'habituent", () => LumiereConduite.Adaptation, v => LumiereConduite.Adaptation = v);
        AjouterInterrupteur("Pare-brise sale", () => PareBriseSale.Actif, v => PareBriseSale.Actif = v);
        Ajouter("Chaleur", () => $"{AirChaud.Temperature:0}°, l'air tremble de {AirChaud.Pixels.x:0.0} px sur la route, {AirChaud.Pixels.y:0.0} au capot, {AirChaud.Pixels.z:0.0} à l'échappement");
        AjouterInterrupteur("Air chaud", () => AirChaud.Actif, v => AirChaud.Actif = v);
        Ajouter("Défaut", () => Sur<DefautVehicule>() is { } d ? $"{(DefautVehicule.Impose is { } i ? $"{i} (choisi)" : d.Liste.Count == 0 ? "aucun" : string.Join(", ", d.Liste))}, {d.Bruits} bruits" : "–");
        AjouterInterrupteur("Petits défauts", () => DefautVehicule.Actif, v => DefautVehicule.Actif = v);
        AjouterInterrupteur("Défauts × 10 (test)", () => DefautVehicule.Loupe, v => DefautVehicule.Loupe = v);
        AjouterInterrupteur("Défaut suivant (test)", () => DefautVehicule.Impose != null, _ => DefautVehicule.Impose = DefautVehicule.Impose switch { null => 0, DefautVehicule.Genre.Ventilateur => null, var g => g + 1 });
        Ajouter("Rue", () => $"résonance {ResonanceRue.Valeur:0.00}{(ResonanceRue.Couvert ? ", couverte" : "")}, étouffé à {SonHabitacle.Etouffe:0} Hz");
        AjouterInterrupteur("Résonance des rues", () => ResonanceRue.Actif, v => ResonanceRue.Actif = v);
        Ajouter("Mélange", () => string.Join(", ", new[] { RangSon.Pneus, RangSon.Moteur, RangSon.Radio, RangSon.Vent }.Select(r => $"{r} {Mixage.Niveau(r):0} dB")));
        AjouterInterrupteur("Mélange des sons", () => Mixage.Actif, v => Mixage.Actif = v);
    }
}
