namespace AngryMonkey.CloudComponents.Maps.Models;

/// <summary>
/// The address found at a point on the map, part by part: the neighbourhood (<see cref="Area"/>, e.g. "Achrafieh"),
/// the city ("Beirut"), the region, the country, and the street when there is one.
/// </summary>
/// <remarks>
/// Each part is taken from the most precise result the geocoder returns that has it. A point in a city's neighbourhood
/// gives both the neighbourhood and the city, so callers can store "Achrafieh, Beirut" rather than only "Beirut".
/// </remarks>
public sealed record LocationAddress
{
    /// <summary>ISO 3166-1 alpha-2 country code, e.g. <c>LB</c>.</summary>
    public string? CountryCode { get; init; }

    public string? CountryName { get; init; }

    /// <summary>The first-level region (state, province, governorate) as the provider names it, e.g. "Mount Lebanon".</summary>
    public string? SubdivisionName { get; init; }

    /// <summary>The provider's short code for the region when it has one (e.g. <c>CA</c> for California).</summary>
    public string? SubdivisionCode { get; init; }

    /// <summary>The second-level region (county, district, caza), e.g. "Keserwan".</summary>
    public string? District { get; init; }

    /// <summary>The city, town or village, e.g. "Beirut".</summary>
    public string? City { get; init; }

    /// <summary>The neighbourhood or part of the city, e.g. "Achrafieh". Empty where the point is not in a named area.</summary>
    public string? Area { get; init; }

    public string? Street { get; init; }

    public string? StreetNumber { get; init; }

    public string? PostalCode { get; init; }

    /// <summary>The provider's full one-line address.</summary>
    public string? FormattedAddress { get; init; }

    /// <summary>The place in a few words, neighbourhood first: "Achrafieh, Beirut" (repeats dropped).</summary>
    public string Summary => Join(Area, City ?? District, City is null && District is null ? SubdivisionName : null);

    /// <summary>The street line: "12 Hamra Street", or the street alone.</summary>
    public string? StreetLine => Street is null ? null : string.IsNullOrWhiteSpace(StreetNumber) ? Street : $"{StreetNumber} {Street}";

    /// <summary>
    /// The same address in the <see cref="ReverseGeocodeResult"/> shape, for code written against
    /// <c>ReverseGeocodeAsync</c>: the area goes to <see cref="ReverseGeocodeResult.MunicipalitySubdivision"/>.
    /// </summary>
    public ReverseGeocodeResult ToReverseGeocodeResult() => new(
        CountryCode,
        SubdivisionCode ?? SubdivisionName,
        District,
        City,
        Area,
        PostalCode,
        City ?? Area,
        FormattedAddress);

    private static string Join(params string?[] parts)
    {
        List<string> kept = [];

        foreach (string? part in parts)
            if (!string.IsNullOrWhiteSpace(part) && !kept.Contains(part.Trim(), StringComparer.OrdinalIgnoreCase))
                kept.Add(part.Trim());

        return string.Join(", ", kept);
    }
}

/// <summary>
/// What the person chose on a <c>LocationPicker</c>: the point, and the address found there when they asked for it
/// (<see cref="IncludesAddress"/>). "Location only" keeps the host's address fields as they are.
/// </summary>
public sealed record LocationSelection(MapCoordinate Location, LocationAddress? Address, bool IncludesAddress);

/// <summary>A settled move of a center-pin map: where it stopped, and whether the person moved it (not the host's code).</summary>
public readonly record struct MapCenterChange(MapCoordinate Center, bool ByUser);
