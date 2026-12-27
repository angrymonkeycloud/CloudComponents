using AngryMonkey.CloudComponents.Maps.Models;
using AngryMonkey.CloudComponents.Maps.Options;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

namespace AngryMonkey.CloudComponents.Maps.Components;

/// <summary>
/// Picks a place on a Google map: the pin stays in the middle while the map moves under it.
/// </summary>
/// <remarks>
/// After each move the person makes (drag, zoom, a search result, "locate me"), the address there is looked up part by
/// part (<see cref="LocationAddress"/>: neighbourhood, city, region, street) and shown on the map. The person then picks
/// <b>Use this location and address</b> (the host fills its address from it) or <b>Location only</b> (the host keeps its
/// address fields). With <see cref="ShowAddressActions"/> off, every settled move is reported as chosen, address included.
/// The host's own moves (<see cref="Location"/>, <see cref="SetLocationAsync"/>) are never reported as the person's choice.
/// </remarks>
public partial class LocationPicker
{
    private GoogleMap? _map;
    private MapCoordinate? _pin;
    private LocationAddress? _address;
    private LocationSelection? _selection;
    private bool _placed;
    private bool _resolving;
    private bool _choosing;
    private bool _mapReady;
    private CancellationTokenSource? _lookup;

    // The Location the host gave last, to tell when it changes
    private MapCoordinate? _hostLocation;

    // The pin is where the host put it (a place already chosen): the card shows its address, and the choice buttons come
    // back once the person moves the pin
    private bool _hostPlaced;

    /// <summary>Google Maps browser key; falls back to <c>AddGoogleMaps(...)</c>.</summary>
    [Parameter] public string? ApiKey { get; set; }

    /// <summary>Google cloud Map ID; falls back to <c>AddGoogleMaps(...)</c>.</summary>
    [Parameter] public string? GoogleMapId { get; set; }

    [Parameter] public string Height { get; set; } = "360px";

    /// <summary>The place already chosen, if any: the map opens on it and its address is shown.</summary>
    [Parameter] public MapCoordinate? Location { get; set; }

    /// <summary>Where the map opens when there is no <see cref="Location"/> yet (e.g. the country's capital).</summary>
    [Parameter] public MapCoordinate? DefaultCenter { get; set; }

    [Parameter] public int Zoom { get; set; } = 17;
    [Parameter] public int DefaultZoom { get; set; } = 12;

    /// <summary>
    /// The opening view when there is neither <see cref="Location"/> nor <see cref="DefaultCenter"/>, e.g.
    /// <see cref="InitialMapView.World"/> with a <see cref="LocationLock"/> that zooms to its boundary. Left empty, the
    /// map opens on the device's location (asking first).
    /// </summary>
    [Parameter] public InitialMapView? DefaultView { get; set; }

    /// <summary>Map labels and found addresses are in this language (the first map on a page sets it for the page).</summary>
    [Parameter] public string Language { get; set; } = "en";

    [Parameter] public MapStyle Style { get; set; } = MapStyle.Road;

    /// <summary>The road / satellite button with the map's other buttons (satellite helps find the exact building). On by default.</summary>
    [Parameter] public bool ShowStyleToggle { get; set; } = true;

    [Parameter] public string RoadText { get; set; } = "Road map";
    [Parameter] public string SatelliteText { get; set; } = "Satellite";

    /// <summary>Countries searches look in first (ISO codes, e.g. <c>LB</c>).</summary>
    [Parameter] public string[] SearchCountryCodes { get; set; } = [];

    [Parameter] public LocationLockOptions? LocationLock { get; set; }

    [Parameter] public bool ShowSearch { get; set; } = true;
    [Parameter] public bool ShowCurrentLocationButton { get; set; } = true;
    [Parameter] public bool ShowFullscreenButton { get; set; } = true;
    [Parameter] public bool ShowZoomButtons { get; set; } = true;

    /// <summary>Shows the found address over the map. On by default.</summary>
    [Parameter] public bool ShowAddressCard { get; set; } = true;

    /// <summary>
    /// Shows "Use this location and address" and "Location only" on the card. On by default. Off: each settled move the
    /// person makes is reported through <see cref="OnLocationSelected"/> at once, with its address.
    /// </summary>
    [Parameter] public bool ShowAddressActions { get; set; } = true;

    /// <summary>
    /// Offers "Location only" next to "Use this location and address". On by default; off where the host keeps no point
    /// of its own and only takes the address.
    /// </summary>
    [Parameter] public bool ShowLocationOnlyAction { get; set; } = true;

    [Parameter] public string SearchPlaceholder { get; set; } = "Search for an area, street or place";
    [Parameter] public string MovePinHintText { get; set; } = "Move the map until the pin is on the place";
    [Parameter] public string FindingAddressText { get; set; } = "Finding the address…";
    [Parameter] public string NoAddressText { get; set; } = "No address found here";
    [Parameter] public string UseLocationAndAddressText { get; set; } = "Use this location and address";
    [Parameter] public string UseLocationOnlyText { get; set; } = "Location only";
    [Parameter] public string LocationAndAddressSetText { get; set; } = "Location and address set";
    [Parameter] public string LocationSetText { get; set; } = "Location set";
    [Parameter] public string LocateMeText { get; set; } = "Show my location";
    [Parameter] public string FullscreenText { get; set; } = "Full screen";
    [Parameter] public string ExitFullscreenText { get; set; } = "Exit full screen";
    [Parameter] public string ZoomInText { get; set; } = "Zoom in";
    [Parameter] public string ZoomOutText { get; set; } = "Zoom out";
    [Parameter] public string ZoomHintText { get; set; } = "Hold Ctrl or Shift and scroll to zoom";

    /// <summary>
    /// Lets the mouse wheel zoom without Ctrl or Shift. Off by default, so a map in a page lets the page scroll; on where the
    /// map has nothing to scroll past (a popup, a full-page map).
    /// </summary>
    [Parameter] public bool ScrollWheelZoom { get; set; }

    /// <summary>Keeps the map on these bounds (e.g. one country); falls back to <c>GoogleMapsOptions.Bounds</c>.</summary>
    [Parameter] public MapBounds? Bounds { get; set; }

    /// <summary>
    /// The countries a place may be chosen in (ISO codes, e.g. <c>LB</c>); falls back to
    /// <see cref="GoogleMapsOptions.AllowedCountries"/>, and none means anywhere. The map still moves freely: a pin elsewhere
    /// shows <see cref="OutsideAllowedText"/> and cannot be used, unless <see cref="AllowOutside"/>.
    /// </summary>
    [Parameter] public string[] AllowedCountries { get; set; } = [];

    /// <summary>
    /// Only points out a pin outside <see cref="AllowedCountries"/>: its location may still be used, without the address found
    /// there. Near a border or on the coast the map can name the wrong country, or none.
    /// </summary>
    [Parameter] public bool AllowOutside { get; set; }

    [Parameter] public string OutsideAllowedText { get; set; } = "This place is outside the area you can choose";

    /// <summary>
    /// Shows the street under the place on the card (on by default). Off where the address keeps no street: the card then names
    /// the place alone ("Dar Al Fatwah, Beirut").
    /// </summary>
    [Parameter] public bool ShowStreet { get; set; } = true;

    [Inject] private IOptions<GoogleMapsOptions>? GlobalOptions { get; set; }

    private string[] EffectiveAllowedCountries =>
        AllowedCountries is { Length: > 0 } own ? own : GlobalOptions?.Value.AllowedCountries ?? [];

    private bool IsRefused => IsOutsideAllowedArea && !AllowOutside;

    /// <summary>The pin is outside <see cref="AllowedCountries"/>, or at sea.</summary>
    public bool IsOutsideAllowedArea =>
        _placed && !_resolving && EffectiveAllowedCountries is { Length: > 0 } allowed
        && (_address?.CountryCode is not string code || !allowed.Contains(code, StringComparer.OrdinalIgnoreCase));

    /// <summary>Raised when the person moves the pin (not when the host does).</summary>
    [Parameter] public EventCallback<MapCoordinate> OnPinMoved { get; set; }

    /// <summary>Raised with the address found at the pin (<c>null</c> when none was found).</summary>
    [Parameter] public EventCallback<LocationAddress?> OnAddressResolved { get; set; }

    /// <summary>Raised when the person chooses: the point, with or without its address.</summary>
    [Parameter] public EventCallback<LocationSelection> OnLocationSelected { get; set; }

    [Parameter] public EventCallback<MapCoordinate> OnLocationLockRejected { get; set; }
    [Parameter] public EventCallback<string> OnMapError { get; set; }

    /// <summary>Raised once the map has loaded; <see cref="Map"/> is ready from then on.</summary>
    [Parameter] public EventCallback OnMapReady { get; set; }

    /// <summary>The map under the picker, for anything the picker does not wrap (geocoding, camera moves, layers).</summary>
    public GoogleMap? Map => _map;

    /// <summary>Where the pin is now.</summary>
    public MapCoordinate? Pin => _pin;

    /// <summary>The address found at the pin, once looked up.</summary>
    public LocationAddress? Address => _address;

    private InitialMapView? StartView =>
        Location is MapCoordinate location ? new InitialMapView(location.Latitude, location.Longitude, Zoom)
        : DefaultCenter is MapCoordinate center ? new InitialMapView(center.Latitude, center.Longitude, DefaultZoom)
        : DefaultView;

    private string PlaceText =>
        _resolving ? FindingAddressText
        : _address?.Summary is { Length: > 0 } summary ? summary
        : _address?.FormattedAddress ?? NoAddressText;

    // Without a street, the provider's full address when it says more than the summary
    private string? DetailText =>
        _address?.FormattedAddress is string full && !string.Equals(full, _address.Summary, StringComparison.OrdinalIgnoreCase) ? full
        : null;

    /// <summary>
    /// Follows the host's <see cref="Location"/> after the map opens: a new place moves the pin there (the host's move, not
    /// reported), none clears the pin and goes back to the opening view. The host echoing the person's own move changes nothing.
    /// </summary>
    protected override async Task OnParametersSetAsync()
    {
        if (SamePoint(Location, _hostLocation))
            return;

        _hostLocation = Location;

        if (!_mapReady || _map is null)
            return;

        if (Location is MapCoordinate location)
        {
            if (_placed && SamePoint(location, _pin))
                return;

            _hostPlaced = true;
            await SetLocationAsync(location);
        }
        else
            await ResetAsync();
    }

    /// <summary>No place chosen: the pin is lifted and the map goes back to where it opens.</summary>
    private async Task ResetAsync()
    {
        _lookup?.Cancel();
        _placed = false;
        _hostPlaced = false;
        _address = null;
        _selection = null;
        _resolving = false;
        StateHasChanged();

        if (_map is not null && StartView is InitialMapView view)
            await _map.SetCenterAsync(view.Latitude, view.Longitude, (int)Math.Round(view.Zoom));
    }

    private static bool SamePoint(MapCoordinate? first, MapCoordinate? second) =>
        first is null || second is null
            ? first is null && second is null
            : Math.Abs(first.Value.Latitude - second.Value.Latitude) < 1e-7 && Math.Abs(first.Value.Longitude - second.Value.Longitude) < 1e-7;

    private async Task OnMapReadyAsync()
    {
        _mapReady = true;
        _hostLocation = Location;

        // A place already chosen: show its address, without reporting it as a new choice
        if (Location is MapCoordinate location)
        {
            _pin = location;
            _placed = true;
            _hostPlaced = true;
        }

        await OnMapReady.InvokeAsync();

        if (Location is MapCoordinate placed)
            await LookUpAsync(placed, report: false);
    }

    private async Task OnPinMovedAsync(MapCenterChange change)
    {
        _pin = change.Center;

        if (!change.ByUser)
            return;

        _placed = true;
        _hostPlaced = false;
        _selection = null;
        await OnPinMoved.InvokeAsync(change.Center);
        await LookUpAsync(change.Center, report: true);
    }

    /// <summary>Looks up the address at the pin once the map has rested a moment; a newer move cancels an older lookup.</summary>
    private async Task LookUpAsync(MapCoordinate point, bool report)
    {
        _lookup?.Cancel();
        _lookup = new CancellationTokenSource();
        CancellationToken token = _lookup.Token;

        _resolving = true;
        StateHasChanged();

        LocationAddress? address = null;

        try
        {
            await Task.Delay(350, token);

            if (_map is not null)
                address = await _map.ReverseGeocodeAddressAsync(point.Latitude, point.Longitude);
        }
        catch (TaskCanceledException) { return; }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            await OnMapError.InvokeAsync($"Address lookup failed: {ex.Message}");
        }

        if (token.IsCancellationRequested)
            return;

        _address = address;
        _resolving = false;
        StateHasChanged();

        if (!report)
            return;

        await OnAddressResolved.InvokeAsync(address);

        // Without the buttons every settled move is the choice, address included (never a place outside the allowed area)
        if (!ShowAddressActions && !IsRefused)
        {
            LocationAddress? usable = IsOutsideAllowedArea ? null : address;
            await OnLocationSelected.InvokeAsync(new LocationSelection(point, usable, usable is not null));
        }
    }

    private async Task SelectAsync(bool includeAddress)
    {
        if (_pin is not MapCoordinate pin || _choosing || (includeAddress ? IsOutsideAllowedArea : IsRefused))
            return;

        LocationSelection selection = new(pin, includeAddress ? _address : null, includeAddress && _address is not null);
        _selection = selection;
        _choosing = true;

        try
        {
            await OnLocationSelected.InvokeAsync(selection);
        }
        finally
        {
            _choosing = false;
        }
    }

    /// <summary>
    /// Brings the choice buttons back after the host turned the person's choice down (e.g. a place outside the ones its
    /// form allows), so they can move the pin and choose again.
    /// </summary>
    public void ResetSelection()
    {
        _selection = null;
        _choosing = false;
        StateHasChanged();
    }

    /// <summary>Moves the map to a place; this is the host's move, not reported as the person's choice.</summary>
    public async Task SetLocationAsync(MapCoordinate location, int? zoom = null)
    {
        if (_map is null)
            return;

        _pin = location;
        _placed = true;
        _hostPlaced = true;
        _selection = null;
        await _map.SetCenterAsync(location.Latitude, location.Longitude, zoom ?? Zoom);
        await LookUpAsync(location, report: false);
    }

    /// <summary>Centres the map on the device's location (asking for permission when needed), as "locate me" does.</summary>
    public Task<bool> PinMyLocationAsync() => _map?.PinMyLocationAsync() ?? Task.FromResult(false);

    public void Dispose()
    {
        _lookup?.Cancel();
        _lookup?.Dispose();
    }
}
