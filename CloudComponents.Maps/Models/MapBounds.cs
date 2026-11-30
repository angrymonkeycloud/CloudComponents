namespace AngryMonkey.CloudComponents.Maps.Models;

/// <summary>
/// A rectangle on the map, by its edges in degrees: e.g. one country, to keep a map on it
/// (<see cref="Options.GoogleMapsOptions.Bounds"/>, <c>GoogleMap.Bounds</c>).
/// </summary>
public readonly record struct MapBounds(double South, double West, double North, double East);
