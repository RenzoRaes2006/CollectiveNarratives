using UnityEngine;

/// <summary>
/// Markering in de scene: de stad heeft kerstsfeer (sneeuw op de grond en daken via de shader CN/SnowyLit,
/// mist, lichtjes in de bomen). Opgebouwd via Tools > Kerst.
/// HomeSnow kijkt hiernaar: ligt er al sneeuw op de stad zelf, dan tekent het zijn eigen vlakke sneeuwlaag
/// niet meer (de colliders blijven, je loopt er nog steeds op).
/// </summary>
public class KerstSfeer : MonoBehaviour
{
    [Tooltip("De stad zelf is al besneeuwd (shader). Dan is de losse witte sneeuwlaag rond het huis niet nodig.")]
    public bool sneeuwOpDeStad = true;

    public static bool StadIsBesneeuwd
    {
        get
        {
            var s = FindFirstObjectByType<KerstSfeer>();
            return s != null && s.isActiveAndEnabled && s.sneeuwOpDeStad;
        }
    }
}
