using AngryMonkey.CloudComponents.Maps.Models;
using AngryMonkey.CloudComponents.Maps.Options;
using AngryMonkey.CloudComponents.Maps.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace AngryMonkey.CloudComponents.Maps.Components;

/// <summary>
/// Google Maps Blazor component. Encapsulates the Google Maps Web SDK behind a
/// strongly-typed C# surface with full options, runtime setters, and events.
/// </summary>
public partial class GoogleMap : ComponentBase, IAsyncDisposable
{
    private const string ModulePath = "./_content/AngryMonkey.CloudComponents.Maps/googleMapInterop.js";

    private IJSObjectReference? _module;
    private IJSObjectReference? _controller;
    private DotNetObjectReference<GoogleMap>? _selfRef;
    private bool _isLocating;
    private bool _isInitializing = true;
    private bool _loadFailed;
    private bool _retryingLoad;
    private bool _showPermissionPrompt;
    private TaskCompletionSource<bool>? _permissionPromptTcs;
    private MapStyle _appliedStyle;
    private MapStyle _styleParameter;
    private bool _appliedTrafficFlow;
    private bool _appliedTrafficIncidents;
    private (bool DragPan, bool DragRotate, bool ScrollZoom, bool DblClickZoom, bool BoxZoom, bool Keyboard, bool Touch) _appliedInteractions;
    private (MapControlOption Zoom, MapControlOption Compass, MapControlOption Pitch, MapControlOption Style, MapControlOption Fullscreen, MapControlOption Scale) _appliedControls = default!;
    private MarkerAddTrigger _appliedAddMarkerTrigger;

    private readonly Dictionary<string, MapMarker> _markersById = [];
    private readonly List<RegionLegendItem> _regionLegendEntries = [];

    private sealed record RegionLegendItem(string Label, string Fill, string Stroke);

    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private IOptions<GoogleMapsOptions>? GlobalOptions { get; set; }

    /// <summary>Optional. When registered, the built-in "locate me" button is enabled.</summary>
    [Inject] private ILocationService? Locator { get; set; }

    /// <summary>Unique DOM id for the map container.</summary>
    public string MapId { get; } = $"gmap-{Guid.NewGuid():N}";

    /// <summary>
    /// Google Maps browser API key. Optional — when omitted, the value is taken from
    /// <see cref="GoogleMapsOptions"/> registered via <c>AddGoogleMaps(...)</c>.
    /// </summary>
    [Parameter] public string? ApiKey { get; set; }

    /// <summary>
    /// Google Maps cloud Map ID used by vector maps, Advanced Markers, and data-driven
    /// styling. Optional when it is registered globally through <c>AddGoogleMaps(...)</c>.
    /// </summary>
    [Parameter] public string? GoogleMapId { get; set; }

    [Parameter] public string Height { get; set; } = "500px";
    [Parameter] public string Width { get; set; } = "100%";

    /// <summary>
    /// Initial camera (center + zoom). When <c>null</c>, the component asks the
    /// browser for the current location; if that fails, it falls back to
    /// <see cref="InitialMapView.World"/>.
    /// </summary>
    [Parameter] public InitialMapView? InitialView { get; set; }

    /// <summary>
    /// Keeps the map on these bounds (e.g. one country): it cannot be panned away from them, nor zoomed out further than
    /// showing them whole. Falls back to <see cref="GoogleMapsOptions.Bounds"/>; none keeps the whole world.
    /// </summary>
    [Parameter] public MapBounds? Bounds { get; set; }

    private MapBounds? EffectiveBounds => Bounds ?? GlobalOptions?.Value.Bounds;

    /// <summary>
    /// The base map to start with; <see cref="ShowStyleToggle"/> lets the user switch between road and satellite. Changing this
    /// value later restyles the map, but re-rendering the host with the same value does not undo a style the user picked.
    /// </summary>
    [Parameter] public MapStyle Style { get; set; } = MapStyle.Satellite;

    /// <summary>Shows the road / satellite button with the map's other buttons (right). On by default; turn it off where the host draws its own.</summary>
    [Parameter] public bool ShowStyleToggle { get; set; } = true;

    /// <summary>The road / satellite button's label when it switches to the road map.</summary>
    [Parameter] public string RoadText { get; set; } = "Road map";

    /// <summary>The road / satellite button's label when it switches to satellite.</summary>
    [Parameter] public string SatelliteText { get; set; } = "Satellite";
    [Parameter] public string Language { get; set; } = "en-US";
    [Parameter] public string View { get; set; } = "Auto";

    [Parameter] public double Pitch { get; set; } = 0;
    [Parameter] public double Bearing { get; set; } = 0;
    [Parameter] public double? MinZoom { get; set; }
    [Parameter] public double? MaxZoom { get; set; }

    [Parameter] public bool ShowTrafficFlow { get; set; }
    [Parameter] public bool ShowTrafficIncidents { get; set; }

    /// <summary>
    /// Google's own zoom control. Off by default: the map draws its own zoom buttons (<see cref="ShowZoomButtons"/>), which
    /// zoom around the centre like every other zoom on this map.
    /// </summary>
    [Parameter] public MapControlOption ZoomControl { get; set; } = new(false, MapControlPosition.TopRight);
    [Parameter] public MapControlOption CompassControl { get; set; } = new(false, MapControlPosition.TopRight);
    [Parameter] public MapControlOption PitchControl { get; set; } = new(false, MapControlPosition.TopRight);
    [Parameter] public MapControlOption StyleControl { get; set; } = new(false, MapControlPosition.TopLeft);
    [Parameter] public MapControlOption FullscreenControl { get; set; } = new(false, MapControlPosition.TopRight);
    [Parameter] public MapControlOption ScaleControl { get; set; } = new(false, MapControlPosition.BottomLeft);

    [Parameter] public bool Interactive { get; set; } = true;
    [Parameter] public bool DragPanInteraction { get; set; } = true;
    [Parameter] public bool DragRotateInteraction { get; set; } = true;

    /// <summary>
    /// Zooms with a plain mouse wheel or trackpad scroll. Defaults to <c>false</c> so a map in a page never hijacks page
    /// scrolling: the wheel then zooms only with Ctrl, Shift or ⌘ held (a hint says so), or in fullscreen. Set to
    /// <c>true</c> for a full-page map.
    /// </summary>
    [Parameter] public bool ScrollZoomInteraction { get; set; } = false;

    /// <summary>
    /// Every zoom (wheel, double click, pinch, the zoom buttons) turns around the centre of the map, so the place in the
    /// middle (a center pin, a chosen point) stays where it is. When <c>null</c> (default) it does for a center pin only;
    /// other maps zoom toward the cursor (wheel, double click) or the fingers (pinch).
    /// </summary>
    [Parameter] public bool? KeepCenterOnZoom { get; set; }

    /// <summary>Shown over the map when someone scrolls over it without Ctrl or Shift. Empty to show nothing.</summary>
    [Parameter] public string ZoomHintText { get; set; } = "Hold Ctrl or Shift and scroll to zoom";

    /// <summary>Shows the map's own zoom in / zoom out buttons (bottom right). On by default.</summary>
    [Parameter] public bool ShowZoomButtons { get; set; } = true;

    /// <summary>Shows the fullscreen button (top right). On by default; in fullscreen the wheel zooms freely and Esc exits.</summary>
    [Parameter] public bool ShowFullscreenButton { get; set; } = true;

    [Parameter] public string ZoomInText { get; set; } = "Zoom in";
    [Parameter] public string ZoomOutText { get; set; } = "Zoom out";
    [Parameter] public string FullscreenText { get; set; } = "Full screen";
    [Parameter] public string ExitFullscreenText { get; set; } = "Exit full screen";

    /// <summary>
    /// One finger moves the map on touch screens. When <c>null</c> (default) it does for a center pin (where moving the
    /// map is the point) and in fullscreen; otherwise two fingers are needed so the page still scrolls under one finger.
    /// </summary>
    [Parameter] public bool? OneFingerPan { get; set; }

    /// <summary>Raised when the map enters or leaves fullscreen.</summary>
    [Parameter] public EventCallback<bool> OnFullscreenChanged { get; set; }

    /// <summary>
    /// Center-pin mode: raised each time the map settles, with whether the person moved it (dragging, zooming, a search
    /// result, their location) or the host's code did (<see cref="SetCenterAsync"/>, the first view).
    /// </summary>
    [Parameter] public EventCallback<MapCenterChange> OnCenterPinMoved { get; set; }

    [Parameter] public string LocateMeText { get; set; } = "Show my location";

    /// <summary>Content laid over the map, inside its frame (so it stays visible in fullscreen), e.g. a location card.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    public bool IsFullscreen { get; private set; }
    [Parameter] public bool DblClickZoomInteraction { get; set; } = true;
    [Parameter] public bool BoxZoomInteraction { get; set; } = true;
    [Parameter] public bool KeyboardInteraction { get; set; } = true;
    [Parameter] public bool TouchInteraction { get; set; } = true;

    [Parameter] public IReadOnlyList<MapMarker>? Markers { get; set; }

    /// <summary>Optional region overlays rendered directly on the map as boundary polygons.
    /// For address-based zones that are resolved and rendered automatically, use <see cref="Zones"/> instead.</summary>
    [Parameter] public IReadOnlyList<MapRegion>? Regions { get; set; }

    /// <summary>
    /// Shows the region/zone legend (swatch + label) in the corner of the map when any
    /// labelled region or zone is drawn. Defaults to <c>true</c>; set to <c>false</c> to
    /// keep the map clean where the legend is redundant.
    /// </summary>
    [Parameter] public bool ShowLegend { get; set; } = true;

    /// <summary>
    /// How users add markers by interacting with the map. Opt-in: defaults to
    /// <see cref="MarkerAddTrigger.Disabled"/> so the map doesn't create markers unless you ask it to.
    /// </summary>
    [Parameter] public MarkerAddTrigger AddMarkerTrigger { get; set; } = MarkerAddTrigger.Disabled;

    /// <summary>If true, double-clicking a marker removes it. Defaults to <c>false</c> (opt-in).</summary>
    [Parameter] public bool AllowMarkerRemoval { get; set; } = false;

    /// <summary>
    /// When true (default), clicking a marker opens the built-in details popup. Set to <c>false</c>
    /// when the host shows its own details for <see cref="OnMarkerClick"/>; the click is still raised.
    /// </summary>
    [Parameter] public bool ShowMarkerPopups { get; set; } = true;

    /// <summary>Shows each marker's title directly above its pin once the map reaches <see cref="MarkerTitleMinZoom"/>.</summary>
    [Parameter] public bool ShowMarkerTitlesOnZoom { get; set; }

    /// <summary>
    /// Shows the marker's compact <see cref="MapMarker.Label"/> before the title zoom threshold,
    /// then replaces it with the full title and details. This keeps useful summary information
    /// visible while the map is zoomed out without crowding the detailed view.
    /// </summary>
    [Parameter] public bool ShowMarkerLabelsBeforeTitleZoom { get; set; }

    /// <summary>Minimum zoom level at which marker title labels become visible.</summary>
    [Parameter] public double MarkerTitleMinZoom { get; set; } = 15;

    [Parameter] public bool ShowCurrentLocationButton { get; set; } = true;
    [Parameter] public bool LocateOnOpen { get; set; } = false;

    /// <summary>Title shown in the location-permission popup.</summary>
    [Parameter] public string LocationPromptTitle { get; set; } = "Use your location?";

    /// <summary>Message shown in the location-permission popup.</summary>
    [Parameter] public string LocationPromptMessage { get; set; } =
        "Allow this app to access your current location so the map can center on you.";

    [Parameter] public string LocationPromptConfirmText { get; set; } = "Allow";
    [Parameter] public string LocationPromptCancelText { get; set; } = "Cancel";

    /// <summary>Shown in place of the map when Google's map script could not be reached.</summary>
    [Parameter] public string LoadFailedMessage { get; set; } = "The map could not be loaded. Check your connection and try again.";

    [Parameter] public string LoadRetryText { get; set; } = "Try again";

    [Parameter] public string LoadRetryingText { get; set; } = "Loading...";

    [Parameter] public EventCallback OnMapReady { get; set; }
    [Parameter] public EventCallback<MapCoordinate> OnMapClick { get; set; }
    /// <summary>Double-click (or double-tap) on the map background, not on a marker. Both clicks also raise <see cref="OnMapClick"/>.</summary>
    [Parameter] public EventCallback<MapCoordinate> OnMapDoubleClick { get; set; }
    /// <summary>Touch press-and-hold (about half a second, without moving) on the map background. Touch devices use this instead of <see cref="OnMapDoubleClick"/>.</summary>
    [Parameter] public EventCallback<MapCoordinate> OnMapLongPress { get; set; }
    /// <summary>
    /// Raised each time the map settles (moved, zoomed, or first drawn, before <see cref="OnMapReady"/>) with what it shows, so
    /// a host with many markers can draw only those on screen (<see cref="SetMarkersAsync"/>).
    /// </summary>
    [Parameter] public EventCallback<MapViewport> OnViewChanged { get; set; }
    [Parameter] public EventCallback<MapMarker> OnMarkerAdded { get; set; }
    [Parameter] public EventCallback<MapMarker> OnMarkerClick { get; set; }
    [Parameter] public EventCallback<MapMarker> OnMarkerRemoved { get; set; }
    [Parameter] public EventCallback<MapCoordinate> OnCenterPinChanged { get; set; }
    [Parameter] public EventCallback<string> OnMapError { get; set; }

    /// <summary>Raised after "pin my location" (button or <see cref="PinMyLocationAsync"/>) successfully recenters the map.</summary>
    [Parameter] public EventCallback<MapCoordinate> OnMyLocationFound { get; set; }

    public bool IsReady { get; private set; }
    public IReadOnlyDictionary<string, MapMarker> CurrentMarkers => _markersById;

    private string ResolvedKey =>
        !string.IsNullOrWhiteSpace(ApiKey)
            ? ApiKey!
            : GlobalOptions?.Value.ApiKey is { Length: > 0 } k
                ? k
                : throw new InvalidOperationException(
                    "Google Maps API key is not configured. Provide it via the ApiKey parameter or AddGoogleMaps(...) in DI.");

    private string? ResolvedGoogleMapId =>
        !string.IsNullOrWhiteSpace(GoogleMapId)
            ? GoogleMapId
            : GlobalOptions?.Value.MapId;

    // ── Lifecycle ────────────────────────────────────────────────────────

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        _selfRef = DotNetObjectReference.Create(this);
        await InitializeMapAsync();
    }

    /// <summary>
    /// Loads Google's script and creates the map. When the script cannot be reached (a weak or blocked connection), the map shows
    /// a "Try again" panel in its place instead of failing the page that holds it.
    /// </summary>
    private async Task InitializeMapAsync()
    {
        // Render the map immediately so the user is never staring at a blank
        // surface. If geolocation is needed, we handle it asynchronously and
        // recenter the camera when (and if) coordinates arrive.
        var startView = InitialView ?? InitialMapView.World;

        try
        {
            _module ??= await JS.InvokeAsync<IJSObjectReference>("import", ModulePath);

            var options = BuildMapOptions(startView);
            _controller = await _module.InvokeAsync<IJSObjectReference>("createMap", _selfRef, options);
        }
        catch (JSException)
        {
            _loadFailed = true;
            _isInitializing = false;
            StateHasChanged();
            return;
        }
        _appliedStyle = Style;
        _styleParameter = Style;
        _appliedTrafficFlow = ShowTrafficFlow;
        _appliedTrafficIncidents = ShowTrafficIncidents;
        _appliedControls = (ZoomControl, CompassControl, PitchControl, StyleControl, FullscreenControl, ScaleControl);
        _appliedInteractions = (DragPanInteraction, DragRotateInteraction, ScrollZoomInteraction, DblClickZoomInteraction, BoxZoomInteraction, KeyboardInteraction, TouchInteraction);
        _appliedAddMarkerTrigger = AddMarkerTrigger;
        _isInitializing = false;
        StateHasChanged();

        if (LocationLock is not null)
            _ = SyncLocationLockAsync();

        // Start the consent + locate flow only when the caller did not give
        // us an explicit initial view.
        if (InitialView is null && Locator is not null)
            _ = TryAutoLocateAsync();
    }

    private async Task RetryLoadAsync()
    {
        if (_retryingLoad) return;

        _retryingLoad = true;
        _loadFailed = false;
        _isInitializing = true;
        StateHasChanged();

        try
        {
            await InitializeMapAsync();
        }
        finally
        {
            _retryingLoad = false;
            StateHasChanged();
        }
    }

    /// <summary>
    /// Background flow: probe permission, show our consent popup if needed,
    /// then fetch the location and recenter the already-rendered map.
    /// Never blocks the initial render.
    /// </summary>
    private async Task TryAutoLocateAsync()
    {
        if (Locator is null) return;

        var permission = await Locator.GetPermissionStateAsync();
        if (permission is LocationPermissionState.Unsupported or LocationPermissionState.Denied)
            return;

        if (permission != LocationPermissionState.Granted)
        {
            var allow = await RequestLocationConsentAsync();
            if (!allow) return;
        }

        _isLocating = true;
        StateHasChanged();
        try
        {
            await RecenterOnCurrentLocationAsync();
        }
        finally
        {
            _isLocating = false;
            StateHasChanged();
        }
    }

    private Task<bool> RequestLocationConsentAsync()
    {
        _permissionPromptTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _showPermissionPrompt = true;
        StateHasChanged();
        return _permissionPromptTcs.Task;
    }

    private void ConfirmLocationConsent()
    {
        _showPermissionPrompt = false;
        _permissionPromptTcs?.TrySetResult(true);
    }

    private void CancelLocationConsent()
    {
        _showPermissionPrompt = false;
        _permissionPromptTcs?.TrySetResult(false);
    }

    // Bridges PopupComp's two-way IsOpen binding to our cancel path so that
    // dismissing the popup via overlay click / back-button counts as "cancel".
    private void OnPermissionPopupOpenChanged(bool isOpen)
    {
        if (isOpen) return;
        if (_permissionPromptTcs is { Task.IsCompleted: false })
            _permissionPromptTcs.TrySetResult(false);
        _showPermissionPrompt = false;
    }

    protected override async Task OnParametersSetAsync()
    {
        if (_controller is null) return;

        // The host's value is applied when the host changes it. Comparing with the style the map shows instead would undo
        // what the user picked (the switch, or the in-map StyleControl) the next time the host re-rendered.
        if (_styleParameter != Style)
        {
            _styleParameter = Style;
            _appliedStyle = Style;
            await _controller.InvokeVoidAsync("setStyle", StyleToString(Style));
        }

        if (_appliedTrafficFlow != ShowTrafficFlow || _appliedTrafficIncidents != ShowTrafficIncidents)
        {
            _appliedTrafficFlow = ShowTrafficFlow;
            _appliedTrafficIncidents = ShowTrafficIncidents;
            await _controller.InvokeVoidAsync("setTraffic", ShowTrafficFlow, ShowTrafficIncidents);
        }

        var currentControls = (ZoomControl, CompassControl, PitchControl, StyleControl, FullscreenControl, ScaleControl);
        if (_appliedControls != currentControls)
        {
            _appliedControls = currentControls;
            await _controller.InvokeVoidAsync("setControls", new
            {
                zoom = ControlToJs(ZoomControl),
                compass = ControlToJs(CompassControl),
                pitch = ControlToJs(PitchControl),
                style = ControlToJs(StyleControl),
                fullscreen = ControlToJs(FullscreenControl),
                scale = ControlToJs(ScaleControl)
            });
        }

        var currentInteractions = (DragPanInteraction, DragRotateInteraction, ScrollZoomInteraction, DblClickZoomInteraction, BoxZoomInteraction, KeyboardInteraction, TouchInteraction);
        if (_appliedInteractions != currentInteractions)
        {
            _appliedInteractions = currentInteractions;
            await _controller.InvokeVoidAsync("setInteractions", new
            {
                dragPan = DragPanInteraction,
                dragRotate = DragRotateInteraction,
                scrollZoom = ScrollZoomInteraction,
                dblClickZoom = DblClickZoomInteraction,
                boxZoom = BoxZoomInteraction,
                keyboard = KeyboardInteraction,
                touch = TouchInteraction
            });
        }

        // Lets callers switch selection UX at runtime (e.g. a demo toggling between
        // click-to-place and an always-visible center pin) without recreating the map.
        if (_appliedAddMarkerTrigger != AddMarkerTrigger)
        {
            _appliedAddMarkerTrigger = AddMarkerTrigger;
            await _controller.InvokeVoidAsync("setAddMarkerTrigger", TriggerToString(AddMarkerTrigger));
        }

        await SyncLocationLockAsync();
        await SyncTimelinesAsync();
        await SyncRoutesAsync();
    }

    private object BuildMapOptions(InitialMapView view) => new
    {
        elementId = MapId,
        apiKey = ResolvedKey,
        mapId = ResolvedGoogleMapId,
        latitude = view.Latitude,
        longitude = view.Longitude,
        zoom = view.Zoom,
        style = StyleToString(Style),
        language = Language,
        view = View,
        pitch = Pitch,
        bearing = Bearing,
        minZoom = MinZoom,
        maxZoom = MaxZoom,
        restriction = EffectiveBounds is MapBounds bounds
            ? new { south = bounds.South, west = bounds.West, north = bounds.North, east = bounds.East }
            : null,
        showTrafficFlow = ShowTrafficFlow,
        showTrafficIncidents = ShowTrafficIncidents,
        allowMarkerRemoval = AllowMarkerRemoval,
        showMarkerPopups = ShowMarkerPopups,
        showMarkerTitlesOnZoom = ShowMarkerTitlesOnZoom,
        showMarkerLabelsBeforeTitleZoom = ShowMarkerLabelsBeforeTitleZoom,
        markerTitleMinZoom = MarkerTitleMinZoom,
        addMarkerTrigger = TriggerToString(AddMarkerTrigger),
        notifyViewChanged = OnViewChanged.HasDelegate,
        interactive = Interactive,
        keepCenterOnZoom = KeepCenterOnZoom ?? AddMarkerTrigger == MarkerAddTrigger.CenterPin,
        zoomHintText = ZoomHintText,
        oneFingerPan = OneFingerPan ?? AddMarkerTrigger == MarkerAddTrigger.CenterPin,
        interactions = new
        {
            dragPan = DragPanInteraction,
            dragRotate = DragRotateInteraction,
            scrollZoom = ScrollZoomInteraction,
            dblClickZoom = DblClickZoomInteraction,
            boxZoom = BoxZoomInteraction,
            keyboard = KeyboardInteraction,
            touch = TouchInteraction
        },
        controls = new
        {
            zoom = ControlToJs(ZoomControl),
            compass = ControlToJs(CompassControl),
            pitch = ControlToJs(PitchControl),
            style = ControlToJs(StyleControl),
            fullscreen = ControlToJs(FullscreenControl),
            scale = ControlToJs(ScaleControl)
        }
    };

    private static object ControlToJs(MapControlOption c) => new
    {
        enabled = c.Enabled,
        position = PositionToString(c.Position)
    };

    private static string TriggerToString(MarkerAddTrigger t) => t switch
    {
        MarkerAddTrigger.SingleClick => "single",
        MarkerAddTrigger.DoubleClick => "double",
        MarkerAddTrigger.CenterPin => "center",
        _ => "disabled"
    };

    private static string StyleToString(MapStyle s) => s switch
    {
        MapStyle.Road => "road",
        MapStyle.GrayscaleLight => "grayscale_light",
        MapStyle.GrayscaleDark => "grayscale_dark",
        MapStyle.Night => "night",
        MapStyle.RoadShadedRelief => "road_shaded_relief",
        MapStyle.Satellite => "satellite",
        MapStyle.SatelliteRoadLabels => "satellite_road_labels",
        MapStyle.HighContrastDark => "high_contrast_dark",
        MapStyle.HighContrastLight => "high_contrast_light",
        _ => "road"
    };

    private static string PositionToString(MapControlPosition p) => p switch
    {
        MapControlPosition.TopLeft => "top-left",
        MapControlPosition.TopRight => "top-right",
        MapControlPosition.BottomLeft => "bottom-left",
        MapControlPosition.BottomRight => "bottom-right",
        _ => "top-right"
    };

    // ?? Public API ??????????????????????????????????????????????????????????

    public async Task AddMarkerAsync(MapMarker marker)
    {
        var c = EnsureController();
        _markersById[marker.Id] = marker;
        await c.InvokeVoidAsync("addMarker", marker);
    }

    public async Task AddMarkersAsync(IEnumerable<MapMarker> markers)
    {
        var c = EnsureController();
        foreach (var m in markers)
        {
            _markersById[m.Id] = m;
            await c.InvokeVoidAsync("addMarker", m);
        }
    }

    /// <summary>
    /// Makes <paramref name="markers"/> the map's markers. Only the difference is drawn, in one call: a marker already on the
    /// map and unchanged is not touched, so it does not flicker.
    /// </summary>
    public async Task SetMarkersAsync(IEnumerable<MapMarker> markers)
    {
        IJSObjectReference controller = EnsureController();
        Dictionary<string, MapMarker> wanted = [];
        foreach (MapMarker marker in markers)
            wanted[marker.Id] = marker;

        string[] removed = [.. _markersById.Keys.Where(id => !wanted.ContainsKey(id))];
        MapMarker[] changed = [.. wanted.Values.Where(marker => !_markersById.TryGetValue(marker.Id, out MapMarker? drawn) || drawn != marker)];
        if (removed.Length == 0 && changed.Length == 0)
            return;

        foreach (string id in removed)
            _markersById.Remove(id);
        foreach (MapMarker marker in changed)
            _markersById[marker.Id] = marker;

        await controller.InvokeVoidAsync("setMarkers", removed, changed);
    }

    public async Task RemoveMarkerAsync(string id)
    {
        if (_controller is null) return;
        if (_markersById.Remove(id))
            await _controller.InvokeVoidAsync("removeMarker", id);
    }

    public async Task ClearMarkersAsync()
    {
        if (_controller is null) return;
        _markersById.Clear();
        await _controller.InvokeVoidAsync("clearMarkers");
    }

    public async Task AddRegionsAsync(IEnumerable<MapRegion> regions)
    {
        var c = EnsureController();
        foreach (var region in regions)
        {
            await c.InvokeVoidAsync("addRegion", region);

            if (!string.IsNullOrWhiteSpace(region.Label)
                && !_regionLegendEntries.Any(e => e.Label == region.Label))
            {
                _regionLegendEntries.Add(new RegionLegendItem(
                    region.Label!, region.FillColor, region.StrokeColor));
            }
        }

        if (_regionLegendEntries.Count > 0)
            StateHasChanged();
    }

    /// <summary>
    /// Draws several boundary polygons as one region: their union, outlined without fill. Use it when many neighbouring
    /// areas would otherwise read as a patchwork of colours. Returns the region id.
    /// </summary>
    public async Task<string> AddMergedRegionAsync(
        IEnumerable<double[][][]> polygons,
        string strokeColor = "#0078d4",
        double strokeWidth = 2,
        string? label = null,
        string? id = null)
    {
        var c = EnsureController();
        string regionId = id ?? Guid.NewGuid().ToString("N");

        await c.InvokeVoidAsync("addMergedRegion", new
        {
            id = regionId,
            polygons = polygons.ToArray(),
            strokeColor,
            strokeWidth,
            label
        });

        if (!string.IsNullOrWhiteSpace(label) && !_regionLegendEntries.Any(e => e.Label == label))
        {
            _regionLegendEntries.Add(new RegionLegendItem(label, "transparent", strokeColor));
            StateHasChanged();
        }

        return regionId;
    }

    public async Task ClearRegionsAsync()
    {
        if (_controller is null) return;
        await _controller.InvokeVoidAsync("clearRegions");
        _regionLegendEntries.Clear();
        StateHasChanged();
    }

    /// <summary>
    /// Geocode a query string (city name, address, etc.) using the Google Maps Search API.
    /// Returns the center point, viewport, and geometry Id, or <c>null</c> when nothing is found.
    /// </summary>
    /// <param name="query">Free-text place name/address to resolve.</param>
    /// <param name="entityType">
    /// Optional Google Maps geography entity type filter (e.g. <c>"Country"</c>,
    /// <c>"CountrySubdivision"</c>). Restricts matches to that administrative level only —
    /// use this when resolving a known country/state so a same-named city or POI elsewhere
    /// in the world can't outrank the actual boundary.
    /// </param>
    /// <param name="countrySet">Optional ISO 3166-1 alpha-2 country code(s) to further narrow results.</param>
    public async Task<GeocodeResult?> GeocodeAsync(string query, string? entityType = null, string? countrySet = null)
    {
        var c = EnsureController();
        return await c.InvokeAsync<GeocodeResult?>("geocode", query, entityType, countrySet);
    }

    /// <summary>
    /// Reverse geocode a lat/lon pair using the Google Maps Reverse Search API.
    /// Returns address components (country code, state code, county, city, postal code), or <c>null</c>.
    /// </summary>
    public async Task<ReverseGeocodeResult?> ReverseGeocodeAsync(double latitude, double longitude)
    {
        var c = EnsureController();
        return await c.InvokeAsync<ReverseGeocodeResult?>("reverseGeocode", latitude, longitude);
    }

    /// <summary>
    /// Searches Google Maps' geography index for municipalities in one country.
    /// Results are paged so callers can import every municipality returned for
    /// a country, state, province, or district query without truncating at the
    /// first result page.
    /// </summary>
    public async Task<MunicipalitySearchPage> SearchMunicipalitiesAsync(
        string query,
        string countryCode,
        int limit = 100,
        int offset = 0,
        bool useTypeahead = false)
    {
        IJSObjectReference controller = EnsureController();
        return await controller.InvokeAsync<MunicipalitySearchPage>(
            "searchMunicipalities",
            query,
            countryCode,
            limit,
            offset,
            useTypeahead);
    }

    /// <summary>
    /// Asks the browser for the current geolocation without showing a custom consent prompt.
    /// Returns the coordinates or <c>null</c> when geolocation is unavailable or denied.
    /// </summary>
    public async Task<MapCoordinate?> GetBrowserLocationAsync()
    {
        var c = EnsureController();
        return await c.InvokeAsync<MapCoordinate?>("getBrowserLocation");
    }

    /// <summary>
    /// Fetch the actual administrative boundary polygon for a geometry Id.
    /// Returns GeoJSON coordinate rings, or <c>null</c> when not available.
    /// </summary>
    public async Task<double[][][]?> GetPolygonAsync(string geometryId)
    {
        var c = EnsureController();
        return await c.InvokeAsync<double[][][]?>("getPolygon", geometryId);
    }

    /// <summary>
    /// Resolves a place name (city, district, state, country) to its boundary polygon: geocodes it,
    /// tries the legacy geometry-id lookup, then falls back to the current Google Maps boundary API at
    /// the administrative level of the match. Prefer this over <see cref="GeocodeAsync"/> +
    /// <see cref="GetPolygonAsync"/>, which no longer return shapes for many places.
    /// </summary>
    /// <param name="query">Place to outline, e.g. <c>"Jounieh, Keserwan, Lebanon"</c>.</param>
    /// <param name="entityType">Optional geography level to match (e.g. <c>"Municipality"</c>, <c>"CountrySubdivision"</c>).</param>
    /// <param name="countrySet">Optional ISO 3166-1 alpha-2 country code(s).</param>
    public async Task<double[][][]?> ResolveBoundaryAsync(string query, string? entityType = null, string? countrySet = null)
    {
        var c = EnsureController();
        return await c.InvokeAsync<double[][][]?>("resolveBoundary", query, entityType, countrySet);
    }

    /// <summary>
    /// Resolves a place name to its boundary at the first of <paramref name="entityTypes"/> whose
    /// match is really that place (e.g. <c>["Municipality", "Neighbourhood"]</c> for a town that may be
    /// a district of a city). When none matches, the place's point is outlined at the first level —
    /// never the larger area a loose search returns instead.
    /// </summary>
    public async Task<double[][][]?> ResolveBoundaryAsync(string query, IReadOnlyList<string> entityTypes, string? countrySet = null)
    {
        var c = EnsureController();
        return await c.InvokeAsync<double[][][]?>("resolveBoundary", query, entityTypes, countrySet);
    }

    /// <summary>Moves the map. In center-pin mode this counts as the host's move (<see cref="MapCenterChange.ByUser"/> is false).</summary>
    public async Task SetCenterAsync(double latitude, double longitude, int? zoom = null)
    {
        var c = EnsureController();
        await c.InvokeVoidAsync("setCenter", latitude, longitude, zoom, false);
    }

    /// <summary>
    /// Shows a point in the part of the map that a panel over its bottom leaves free. <paramref name="covered"/> is the share of
    /// the map's height the panel takes (0.5 for half). Without a <paramref name="zoom"/>, a point already visible there leaves
    /// the map where it is.
    /// </summary>
    public async Task ShowAboveAsync(double latitude, double longitude, double covered, int? zoom = null) =>
        await EnsureController().InvokeVoidAsync("showAbove", latitude, longitude, Math.Clamp(covered, 0, 0.9), zoom);

    /// <summary>
    /// The address at a point, part by part, including the neighbourhood (<see cref="LocationAddress.Area"/>) and the
    /// street. Each part comes from the most precise result that has it. <c>null</c> when nothing is found.
    /// </summary>
    public async Task<LocationAddress?> ReverseGeocodeAddressAsync(double latitude, double longitude)
    {
        var c = EnsureController();
        return await c.InvokeAsync<LocationAddress?>("reverseAddress", latitude, longitude);
    }

    public async Task ZoomInAsync() => await EnsureController().InvokeVoidAsync("zoomBy", 1);

    public async Task ZoomOutAsync() => await EnsureController().InvokeVoidAsync("zoomBy", -1);

    /// <summary>Shows the map over the whole window (or back in its place). The page behind stops scrolling meanwhile.</summary>
    public async Task SetFullscreenAsync(bool fullscreen)
    {
        if (IsFullscreen == fullscreen)
            return;

        IsFullscreen = fullscreen;
        StateHasChanged();

        if (_controller is not null)
            await _controller.InvokeVoidAsync("setFullscreen", fullscreen);

        await OnFullscreenChanged.InvokeAsync(fullscreen);
    }

    private Task ToggleFullscreenAsync() => SetFullscreenAsync(!IsFullscreen);

    [JSInvokable]
    public Task NotifyFullscreenExitRequestedAsync() => InvokeAsync(() => SetFullscreenAsync(false));

    public async Task SetStyleAsync(MapStyle style)
    {
        var c = EnsureController();
        _appliedStyle = style;
        await c.InvokeVoidAsync("setStyle", StyleToString(style));

        if (ShowStyleToggle)
            StateHasChanged();
    }

    public async Task SetTrafficAsync(bool showFlow, bool showIncidents)
    {
        var c = EnsureController();
        await c.InvokeVoidAsync("setTraffic", showFlow, showIncidents);
    }

    public async Task SetCameraOrientationAsync(double? pitch = null, double? bearing = null)
    {
        var c = EnsureController();
        await c.InvokeVoidAsync("setCameraOrientation", pitch, bearing);
    }

    public async Task SetBoundsAsync(double south, double west, double north, double east, int paddingPx = 40)
    {
        var c = EnsureController();
        await c.InvokeVoidAsync("setBounds", south, west, north, east, paddingPx);
    }

    public async Task SetBoundsAsync(double south, double west, double north, double east, MapPadding padding)
    {
        ArgumentNullException.ThrowIfNull(padding);
        IJSObjectReference controller = EnsureController();
        await controller.InvokeVoidAsync("setBounds", south, west, north, east, padding);
    }

    public async Task ShowCurrentLocationAsync(double latitude, double longitude)
    {
        var c = EnsureController();
        await c.InvokeVoidAsync("showCurrentLocation", latitude, longitude);
    }

    /// <summary>
    /// Requests the device's current location (prompting for permission via the OS/browser
    /// dialog if needed, through the registered <see cref="ILocationService"/>) and recenters
    /// the map on it — the same flow triggered by the built-in "locate me" button. Honors
    /// <see cref="LocationLock"/>: when the resolved location falls outside the locked area,
    /// the map is not recentered and <see cref="OnLocationLockRejected"/> fires instead.
    /// Returns <c>true</c> when the map was recentered.
    /// </summary>
    public async Task<bool> PinMyLocationAsync()
    {
        if (Locator is null || _isLocating) return false;

        _isLocating = true;
        StateHasChanged();
        try
        {
            return await RecenterOnCurrentLocationAsync();
        }
        finally
        {
            _isLocating = false;
            StateHasChanged();
        }
    }

    private Task LocateMeAsync() => PinMyLocationAsync();

    /// <summary>
    /// Fetches the current device location and recenters the map, provided the coordinate is
    /// allowed by <see cref="LocationLock"/> (when active). Returns <c>true</c> on success.
    /// Caller is responsible for the <see cref="_isLocating"/> flag and <see cref="StateHasChanged"/>.
    /// </summary>
    private async Task<bool> RecenterOnCurrentLocationAsync()
    {
        if (Locator is null) return false;

        var loc = await Locator.GetCurrentLocationAsync();
        if (loc is not { } p) return false;

        if (!await IsPointAllowedByLocationLockAsync(p.Lat, p.Lng))
        {
            await RaiseLocationLockRejectedAsync(p.Lat, p.Lng);
            return false;
        }

        await ShowCurrentLocationAsync(p.Lat, p.Lng);
        await OnMyLocationFound.InvokeAsync(new MapCoordinate(p.Lat, p.Lng));
        return true;
    }

    // ?? JS callbacks ????????????????????????????????????????????????????????

    [JSInvokable]
    public async Task NotifyMapReadyAsync()
    {
        IsReady = true;
        await OnMapReady.InvokeAsync();

        if (Markers is { Count: > 0 })
            await AddMarkersAsync(Markers);

        if (Regions is { Count: > 0 })
            await AddRegionsAsync(Regions);

        if (Zones is { Count: > 0 })
            _ = SyncZonesAsync();

        if (Timelines is { Count: > 0 })
            await SyncTimelinesAsync();

        await SyncRoutesAsync();

        if (LocateOnOpen)
            await LocateMeAsync();
    }

    [JSInvokable]
    public Task NotifyMapClickAsync(double latitude, double longitude)
        => OnMapClick.InvokeAsync(new MapCoordinate(latitude, longitude));

    [JSInvokable]
    public Task NotifyMapDoubleClickAsync(double latitude, double longitude)
        => OnMapDoubleClick.InvokeAsync(new MapCoordinate(latitude, longitude));

    [JSInvokable]
    public Task NotifyMapLongPressAsync(double latitude, double longitude)
        => OnMapLongPress.InvokeAsync(new MapCoordinate(latitude, longitude));

    [JSInvokable]
    public Task NotifyViewChangedAsync(double south, double west, double north, double east, double zoom)
        => OnViewChanged.InvokeAsync(new MapViewport(south, west, north, east, zoom));

    [JSInvokable]
    public async Task NotifyMapAddMarkerAsync(double latitude, double longitude)
    {
        if (AddMarkerTrigger == MarkerAddTrigger.Disabled) return;
        var marker = new MapMarker(latitude, longitude);
        await AddMarkerAsync(marker);
        await OnMarkerAdded.InvokeAsync(marker);
    }

    [JSInvokable]
    public async Task NotifyMarkerClickAsync(string id)
    {
        if (_markersById.TryGetValue(id, out var marker))
            await OnMarkerClick.InvokeAsync(marker);
    }

    [JSInvokable]
    public async Task NotifyMarkerRemovedAsync(string id)
    {
        if (_markersById.Remove(id, out var marker))
            await OnMarkerRemoved.InvokeAsync(marker);
    }

    [JSInvokable]
    public Task NotifyMapErrorAsync(string message)
        => OnMapError.InvokeAsync(message);

    [JSInvokable]
    public async Task NotifyCenterPinChangedAsync(double latitude, double longitude, bool byUser)
    {
        MapCoordinate center = new(latitude, longitude);
        await OnCenterPinChanged.InvokeAsync(center);
        await OnCenterPinMoved.InvokeAsync(new MapCenterChange(center, byUser));
    }

    /// <summary>
    /// Invoked by JS when the SDK's style changes for any reason (including the
    /// user picking a value from the in-map StyleControl). Keeps the local
    /// cache in sync so a subsequent C#-driven style change is honored.
    /// </summary>
    [JSInvokable]
    public Task NotifyStyleChangedAsync(string style)
    {
        _appliedStyle = StyleFromString(style);

        return ShowStyleToggle ? InvokeAsync(StateHasChanged) : Task.CompletedTask;
    }

    /// <summary>The style on screen: what the user last picked, or the host's value until the map exists.</summary>
    private MapStyle CurrentStyle => _controller is null ? Style : _appliedStyle;

    private bool IsSatellite => CurrentStyle is MapStyle.Satellite or MapStyle.SatelliteRoadLabels;

    private async Task SwitchStyleAsync(MapStyle style)
    {
        // Already on that side of the switch (either satellite style counts as satellite): nothing to change.
        if (_controller is null || CurrentStyle == style || (IsSatellite && style is MapStyle.SatelliteRoadLabels))
            return;

        _appliedStyle = style;
        await _controller.InvokeVoidAsync("setStyle", StyleToString(style));
    }

    // One button: satellite from the road map, the road map from satellite
    private Task ToggleStyleAsync() => SwitchStyleAsync(IsSatellite ? MapStyle.Road : MapStyle.SatelliteRoadLabels);

    private static MapStyle StyleFromString(string s) => s switch
    {
        "road" => MapStyle.Road,
        "grayscale_light" => MapStyle.GrayscaleLight,
        "grayscale_dark" => MapStyle.GrayscaleDark,
        "night" => MapStyle.Night,
        "road_shaded_relief" => MapStyle.RoadShadedRelief,
        "satellite" => MapStyle.Satellite,
        "satellite_road_labels" => MapStyle.SatelliteRoadLabels,
        "high_contrast_dark" => MapStyle.HighContrastDark,
        "high_contrast_light" => MapStyle.HighContrastLight,
        _ => MapStyle.Road
    };

    private IJSObjectReference EnsureController()
        => _controller ?? throw new InvalidOperationException("Maps has not been initialized yet.");

    public async ValueTask DisposeAsync()
    {
        CancelSearchDebounce();
        CancelLocationLockWork();

        try
        {
            if (_controller is not null)
            {
                // dispose also gives the page its scrolling back if the map was in fullscreen
                await _controller.InvokeVoidAsync("dispose");
                await _controller.DisposeAsync();
            }
            if (_module is not null)
                await _module.DisposeAsync();
        }
        catch (JSDisconnectedException) { /* navigation */ }
        catch (Exception) { /* best-effort */ }
        finally
        {
            _selfRef?.Dispose();
        }
    }
}
