using AngryMonkey.CloudComponents.Maps.Models;

namespace AngryMonkey.CloudComponents.Maps.Options;

/// <summary>
/// Library-wide Google Maps configuration, normally registered through
/// <c>builder.Services.AddGoogleMaps(...)</c>.
/// </summary>
public sealed class GoogleMapsOptions
{
    /// <summary>Browser API key used to load the Google Maps JavaScript API.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Vector Map ID used by Advanced Markers and cloud-based map styling.</summary>
    public string MapId { get; set; } = string.Empty;

    /// <summary>
    /// Keeps every map on these bounds, e.g. the one country an app works in: the map cannot be panned away from them, nor
    /// zoomed out further than showing them whole. A map's own <c>Bounds</c> takes precedence. None by default.
    /// </summary>
    public MapBounds? Bounds { get; set; }

    /// <summary>
    /// Countries every map's place search looks in (ISO codes, e.g. <c>LB</c>) when the map names none of its own
    /// (<c>SearchCountryCodes</c>). None by default: the whole world.
    /// </summary>
    public string[] SearchCountryCodes { get; set; } = [];

    /// <summary>
    /// Countries a place may be chosen in on a <c>LocationPicker</c> (ISO codes, e.g. <c>LB</c>) when the picker names none
    /// of its own. The map still moves freely; a pin elsewhere says so and cannot be used. None by default: anywhere.
    /// </summary>
    public string[] AllowedCountries { get; set; } = [];
}
