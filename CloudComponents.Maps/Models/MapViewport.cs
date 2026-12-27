namespace AngryMonkey.CloudComponents.Maps.Models;

/// <summary>What the map shows once it settles: its edges and zoom level.</summary>
public sealed record MapViewport(double South, double West, double North, double East, double Zoom)
{
    /// <summary>
    /// Whether a point is on screen, or within <paramref name="margin"/> of it (a share of the view's height and width: 0.25
    /// adds a quarter on every side), so what lies just outside is ready before the map is moved to it.
    /// </summary>
    public bool Contains(double latitude, double longitude, double margin = 0)
    {
        double width = East >= West ? East - West : East - West + 360;
        double fromWest = ((longitude - West) % 360 + 360) % 360;
        if (fromWest > 180 + width / 2)
            fromWest -= 360;

        return latitude >= South - (North - South) * margin && latitude <= North + (North - South) * margin
            && fromWest >= -width * margin && fromWest <= width * (1 + margin);
    }
}
