using UnityEngine;

// Every number with a unit on it that a pilot sees goes through here. The game
// runs in metres and seconds; nobody is shown those raw.
//   Under a sky, or on the carrier's approach: m and km, km/h.
//   Between worlds: AU, and AU a minute, so distance over speed is minutes.
//   Thrust: g.
public static class Units
{
    const float PerAU = 10000f; // a tenth of an AU to the game kilometre: Korrath is half an AU out

    public static string Distance(float metres, bool space)
    {
        if (space) return (metres / PerAU).ToString(metres < PerAU * 0.1f ? "0.000" : "0.00") + " AU";
        return metres < 1000f ? metres.ToString("0") + " m" : (metres / 1000f).ToString("0.0") + " km";
    }

    public static string Speed(float metresPerSecond, bool space)
        => space ? (metresPerSecond * 60f / PerAU).ToString("0.00") + " AU/min" : (metresPerSecond * 3.6f).ToString("0") + " km/h";

    public static string Thrust(float metresPerSecond2) => (metresPerSecond2 / 9.81f).ToString("0.0") + " g";
}
