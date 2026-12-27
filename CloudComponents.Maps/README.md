# CloudComponents.Maps
[![Website](https://img.shields.io/badge/Website-angrymonkeycloud.com-0B5FFF?style=flat-square&logo=googlechrome&logoColor=white)](https://angrymonkeycloud.com/cloudcomponents)
[![GitHub repository](https://img.shields.io/badge/GitHub-CloudComponents-181717?style=flat-square&logo=github)](https://github.com/angrymonkeycloud/CloudComponents)
[![NuGet](https://img.shields.io/nuget/v/AngryMonkey.CloudComponents.Maps?style=flat-square&logo=nuget)](https://www.nuget.org/packages/AngryMonkey.CloudComponents.Maps)
[![NuGet downloads](https://img.shields.io/nuget/dt/AngryMonkey.CloudComponents.Maps?style=flat-square&logo=nuget)](https://www.nuget.org/packages/AngryMonkey.CloudComponents.Maps)
[![.NET](https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Blazor](https://img.shields.io/badge/UI-Blazor-5C2D91?style=flat-square&logo=blazor&logoColor=white)](https://dotnet.microsoft.com/apps/aspnet/web-apps/blazor)
[![Azure Maps](https://img.shields.io/badge/Maps-Azure%20Maps-0078D4?style=flat-square&logo=microsoftazure)](https://azure.microsoft.com/products/azure-maps)
[![License](https://img.shields.io/badge/License-MIT-2F855A?style=flat-square)](../LICENSE)

Blazor Azure Maps and Google Maps components for .NET 11 with typed C# APIs for map initialization, controls, markers, regions, address-driven zones, geocoding, place search, pin-my-location, geographic location lock, location consent flow, routes, timelines, and runtime camera/style updates.

> Components: `AzureMap`, `GoogleMap` and `LocationPicker` (Google Maps) in `CloudComponents.Maps.Components`.
>
> **Choosing a place?** Use [`LocationPicker`](#location-picker-locationpicker): a center pin, search, full screen, the address found at the pin down to the neighbourhood ("Achrafieh, Beirut"), and the choice between *Use this location and address* and *Location only*.

---

## Table of contents

- [Features](#features)
- [Requirements](#requirements)
- [Installation](#installation)
- [Setup](#setup)
  - [1) Register Azure Maps key](#1-register-azure-maps-key)
  - [2) Import namespaces](#2-import-namespaces)
- [Quick start](#quick-start)
- [Location picker (`LocationPicker`)](#location-picker-locationpicker)
- [Component API (`AzureMap`)](#component-api-azuremap)
- [Models and options](#models-and-options)
- [Public runtime methods](#public-runtime-methods)
- [Events](#events)
- [Usage patterns](#usage-patterns)
  - [Marker interaction](#marker-interaction)
  - [Route overlays and camera padding](#route-overlays-and-camera-padding)
  - [Center-pin location picker](#center-pin-location-picker)
  - [Regions and legend overlays](#regions-and-legend-overlays)
  - [Map zones (address-driven boundaries)](#map-zones-address-driven-boundaries)
  - [Geocode + polygon boundary flow (advanced)](#geocode--polygon-boundary-flow-advanced)
  - [Built-in place search](#built-in-place-search)
  - [Pin my location](#pin-my-location)
  - [Set and save a location](#set-and-save-a-location)
  - [Location lock (restrict to countries/subdivisions)](#location-lock-restrict-to-countriessubdivisions)
- [Controls and interactions](#controls-and-interactions)
- [Styling](#styling)
- [Troubleshooting](#troubleshooting)

---

## Features

- Azure Maps rendered through a Blazor component (`AzureMap`)
- JS isolation module (`mapInterop.js`) loaded on demand
- Rich camera setup:
  - center/zoom (`InitialMapView`)
  - pitch, bearing
  - min/max zoom
- Control configuration with per-control enable/position options
- Interaction toggles (pan/rotate/scroll/touch/keyboard/etc.)
- Marker system:
  - add/remove/clear programmatically
  - click callbacks
  - user-added marker triggers (`SingleClick`, `DoubleClick`, `CenterPin`, `Disabled`) with opt-in defaults (`Disabled` + `AllowMarkerRemoval=false`)
- Route overlays (`MapRoute`) for supplied route geometry, with independent clearing and camera fitting
- Region overlays (polygon GeoJSON rings) with optional legend labels
- Address-driven zone overlays (`MapZone`) with per-zone label/color and automatic geocode → polygon resolution
- Tracking/history timelines (`MapTimeline`): timestamped points rendered as a route with direction arrows, marked start/end, always-visible named places, and raw GPS fixes that cluster when zoomed out and break apart on zoom-in — everything clickable for a details popup
- Geocoding and polygon retrieval (Azure Maps Search API)
- Built-in place search box with debounced fuzzy search, keyboard navigation, and result selection
- Pin-my-location: one call/button requests device geolocation (with permission consent) and recenters the map — same API on web (browser geolocation) and .NET MAUI (native `Geolocation`), each with its own `ILocationService` implementation
- Location lock: restrict marker/center-pin/search selection to one or more countries and/or subdivisions, with a rendered boundary overlay and rejection feedback
- Traffic overlays (flow/incidents)
- Built-in location consent prompt + optional locate-on-open flow
- Runtime API for style, center, bounds, and orientation updates

---

## Requirements

- .NET 11 Blazor app
- Valid Azure Maps subscription key
- Browser with JavaScript enabled

---

## Installation

Add a project reference to `CloudComponents.Maps` or package equivalent used by your solution.

Dependencies include:
- `Microsoft.AspNetCore.Components.Web`
- `AngryMonkey.Cloud.Geography`

---

## Setup

### 1) Register Azure Maps key

Use DI once at startup:

```csharp
using CloudComponents.Maps.Extensions;

builder.Services.AddAzureMaps("<your-azure-maps-subscription-key>");
```

Or with options:

```csharp
builder.Services.AddAzureMaps(options =>
{
	options.SubscriptionKey = "<your-azure-maps-subscription-key>";
});
```

You can still override per component using the `SubscriptionKey` parameter.

### Google Maps alternative

Register a website-restricted Maps JavaScript API key and vector Map ID:

```csharp
builder.Services.AddGoogleMaps(options =>
{
    options.ApiKey = configuration["GoogleMaps:ApiKey"] ?? string.Empty;
    options.MapId = configuration["GoogleMaps:MapId"] ?? string.Empty;
});
```

Then use the same typed map models and operations with `GoogleMap`:

```razor
<GoogleMap InitialView="new InitialMapView(33.89, 35.50, 12)"
           ShowSearchBox="true"
           ScrollZoomInteraction="true"
           OnMarkerClick="HandleMarkerClick" />
```

`ApiKey` and `GoogleMapId` can also be supplied directly on the component. Enable Maps JavaScript API, Geocoding API, Places API, and Routes API in the Google Cloud project. Route calculation should use a separate server/IP-restricted key and must not send that key to the browser.

Google Geocoding returns administrative viewports rather than Azure Search Polygon geometry. `GoogleMap` therefore uses the returned viewport for zone and location-lock fallback outlines. For exact Google administrative shapes, configure data-driven boundary layers in the cloud map style attached to the Map ID.

#### Many markers (`GoogleMap`)

Draw only what is on screen instead of every marker:

```razor
<GoogleMap @ref="_map" OnViewChanged="DrawVisibleAsync" />

@code {
    private Task DrawVisibleAsync(MapViewport view) =>
        _map!.SetMarkersAsync(_places.Where(place => view.Contains(place.Latitude, place.Longitude, 0.3)).Select(ToMarker));
}
```

- `OnViewChanged` gives a `MapViewport` (`South`, `West`, `North`, `East`, `Zoom`) each time the map settles.
- `SetMarkersAsync(markers)` makes these the map's markers and draws only the difference, so unchanged ones do not flicker.
- `ShowAboveAsync(latitude, longitude, covered, zoom?)` shows a point above a panel covering that share of the map (0.5 for the lower half).

### 2) Import namespaces

In component/page:

```razor
@using CloudComponents.Maps.Components
@using CloudComponents.Maps.Models
@using CloudComponents.Maps.Options
```

---

## Quick start

```razor
@using CloudComponents.Maps.Components
@using CloudComponents.Maps.Models
@using CloudComponents.Maps.Options

<AzureMap Height="500px"
		  Width="100%"
		  InitialView="_start"
		  Style="MapStyle.Road"
		  AddMarkerTrigger="MarkerAddTrigger.DoubleClick"
		  ShowCurrentLocationButton="true"
		  OnMapReady="HandleReady"
		  OnMarkerAdded="HandleMarkerAdded"
		  OnMapError="HandleError"
		  @ref="_map" />

@code {
	private AzureMap? _map;
	private readonly InitialMapView _start = new(37.7749, -122.4194, 12);

	private Task HandleReady() => Task.CompletedTask;

	private Task HandleMarkerAdded(MapMarker marker)
	{
		// Persist marker or update state.
		return Task.CompletedTask;
	}

	private Task HandleError(string message)
	{
		Console.WriteLine(message);
		return Task.CompletedTask;
	}
}
```

---

## Location picker (`LocationPicker`)

The way to let people choose a place, on Google Maps. The pin stays in the middle and the map moves under it (drag,
search, "locate me"). Each time the person stops, the address there is looked up part by part and shown on the map:

- **the neighbourhood with the city** — "Achrafieh, Beirut", not only "Beirut" ([`LocationAddress.Area`](#locationaddress))
- the street ("12 Sassine Street") under it

The person then chooses:

- **Use this location and address** — the host fills its address fields from the map
- **Location only** — the pin moves, the host's address fields stay as they are

### Setup

```csharp
using AngryMonkey.CloudComponents.Maps.Extensions;

builder.Services.AddGoogleMaps(configuration["GoogleMaps:ApiKey"] ?? string.Empty, configuration["GoogleMaps:MapId"]);

// "Locate me": the browser's location on the web, the device's in .NET MAUI (CloudComponents.Maps.Maui)
builder.Services.AddScoped<ILocationService, WebLocationService>();      // web
builder.Services.AddSingleton<ILocationService, MauiLocationService>();  // MAUI
```

The key needs **Maps JavaScript API**, **Geocoding API** and **Places API (New)**, and must allow the sites (and the app's
web view, `https://0.0.0.1/*` on Android, `app://0.0.0.1/*` on iOS) it runs on.

### Use

```razor
<LocationPicker Location="@_pin"
                DefaultCenter="new MapCoordinate(33.8938, 35.5018)"
                SearchCountryCodes="@(["LB"])"
                OnLocationSelected="OnLocationSelected" />

@code {
    private MapCoordinate? _pin;

    private void OnLocationSelected(LocationSelection selection)
    {
        _pin = selection.Location;

        if (selection.IncludesAddress && selection.Address is LocationAddress address)
        {
            _address.City = address.City;   // "Beirut"
            _address.Area = address.Area;   // "Achrafieh"
            _address.Line1 ??= address.StreetLine;
        }
    }
}
```

### What it does by default

| Behaviour | Default | Change it with |
|---|---|---|
| Address card with *Use this location and address* / *Location only* | on | `ShowAddressCard`, `ShowAddressActions` (off: every settled move is chosen, address included), `ShowLocationOnlyAction` |
| Search box on the map (Places, biased to `SearchCountryCodes`) | on | `ShowSearch`, `SearchPlaceholder` |
| Full-screen button (Esc leaves full screen) | on | `ShowFullscreenButton` |
| Locate me, zoom in / out buttons | on | `ShowCurrentLocationButton`, `ShowZoomButtons` |
| Road / satellite switch | on | `ShowStyleToggle`, `Style` |
| Mouse wheel scrolls the page; **Ctrl, Shift or ⌘ + wheel zooms** (any wheel in full screen), with a hint | on | `ZoomHintText` on `GoogleMap`; `ScrollZoomInteraction="true"` lets the wheel zoom |
| Every zoom (wheel, double click, pinch, buttons) turns around the pin, so it stays on the place | on | `KeepCenterOnZoom` on `GoogleMap` |
| One finger pans on phones | on | `OneFingerPan` on `GoogleMap` |
| Phone-sized map (under 480px): locate me moves to the top right, zoom buttons give way to pinching, the card takes the width | on | — |
| Places in some countries only: the map still moves freely, a pin elsewhere says so (`OutsideAllowedText`) and cannot be used | off | `AllowedCountries`, or `GoogleMapsOptions.AllowedCountries` app-wide |
| A pin outside those countries is only pointed out: its location can still be used, the address there cannot | off | `AllowOutside` |
| Mouse wheel zooms without Ctrl or Shift (a popup or full-page map) | off | `ScrollWheelZoom` |
| Street under the place on the card (off where the address keeps no street) | on | `ShowStreet` |
| Map kept on bounds (no panning away) | off | `Bounds`, or `GoogleMapsOptions.Bounds` app-wide |

Every text has a parameter (`UseLocationAndAddressText`, `UseLocationOnlyText`, `MovePinHintText`, `FindingAddressText`,
`NoAddressText`, `LocateMeText`, `FullscreenText`, `ZoomHintText`, …) for translation, and `Language` sets the map's
language.

The host's own moves (`Location`, `SetLocationAsync`, the first view) are never reported as the person's choice; only a
drag, the arrow keys, a search result or "locate me" are. `ResetSelection()` brings the buttons back when the host turns a
choice down (a place its form does not allow); `Map` gives the `GoogleMap` underneath for anything else.

| Event | When |
|---|---|
| `OnPinMoved` | The person moved the pin |
| `OnAddressResolved` | The address at the pin was looked up (`null` when none) |
| `OnLocationSelected` | The person chose (`LocationSelection`: `Location`, `Address`, `IncludesAddress`) |
| `OnMapReady`, `OnMapError`, `OnLocationLockRejected` | As on `GoogleMap` |

### `LocationAddress`

| Property | Example |
|---|---|
| `Area` | Achrafieh (neighbourhood or part of the city; empty where there is none) |
| `City` | Beirut |
| `District` | Beirut (county, caza) |
| `SubdivisionName` / `SubdivisionCode` | Beirut Governorate / — |
| `CountryCode` / `CountryName` | LB / Lebanon |
| `Street`, `StreetNumber`, `StreetLine` | Sassine Street, 12, "12 Sassine Street" |
| `PostalCode`, `FormattedAddress` | |
| `Summary` | "Achrafieh, Beirut" |

Each part comes from the result that names it best (the city's own result spells it "Beirut" where a street result may
say "Bayrut"); plus codes are never shown. `GoogleMap.ReverseGeocodeAddressAsync` returns the same for any point, and
`ToReverseGeocodeResult()` turns it into the older `ReverseGeocodeResult` (area in `MunicipalitySubdivision`).


---

## Component API (`AzureMap`)

| Parameter | Type | Default | Description |
|---|---|---|---|
| `SubscriptionKey` | `string?` | `null` | Azure Maps key override (falls back to DI options). |
| `Height` | `string` | `500px` | Host container height. |
| `Width` | `string` | `100%` | Host container width. |
| `InitialView` | `InitialMapView?` | `null` | Initial camera view. If null, component may auto-locate then fallback to world view. |
| `Style` | `MapStyle` | `Satellite` | Base map style the map starts with. A host re-rendering with the same value never undoes a style the user picked. |
| `ShowStyleToggle` | `bool` | `true` | Shows a Road / Satellite switch on the map. Turn it off where the host draws its own. |
| `Language` | `string` | `en-US` | Map language code. |
| `View` | `string` | `Auto` | Azure Maps view mode. |
| `Pitch` | `double` | `0` | Camera pitch angle. |
| `Bearing` | `double` | `0` | Camera bearing angle. |
| `MinZoom` | `double?` | `null` | Minimum zoom level. |
| `MaxZoom` | `double?` | `null` | Maximum zoom level. |
| `ShowTrafficFlow` | `bool` | `false` | Enables traffic flow layer. |
| `ShowTrafficIncidents` | `bool` | `false` | Enables traffic incidents. |
| `ZoomControl` | `MapControlOption` | `Enabled=true, TopRight` | Zoom control config. |
| `CompassControl` | `MapControlOption` | `Enabled=false, TopRight` | Compass control config. |
| `PitchControl` | `MapControlOption` | `Enabled=false, TopRight` | Pitch control config. |
| `StyleControl` | `MapControlOption` | `Enabled=false, TopLeft` | Style selector config. |
| `FullscreenControl` | `MapControlOption` | `Enabled=false, TopRight` | Fullscreen control config. |
| `ScaleControl` | `MapControlOption` | `Enabled=false, BottomLeft` | Scale control config. |
| `Interactive` | `bool` | `true` | Master interaction toggle. |
| `DragPanInteraction` | `bool` | `true` | Enables pan drag interaction. |
| `DragRotateInteraction` | `bool` | `true` | Enables rotate interaction. |
| `ScrollZoomInteraction` | `bool` | `false` | Enables wheel/pinch zoom. Off by default so embedded maps do not hijack page scrolling. |
| `DblClickZoomInteraction` | `bool` | `true` | Enables double-click zoom interaction. |
| `BoxZoomInteraction` | `bool` | `true` | Enables box zoom interaction. |
| `KeyboardInteraction` | `bool` | `true` | Enables keyboard map interaction. |
| `TouchInteraction` | `bool` | `true` | Enables touch interactions. |
| `Markers` | `IReadOnlyList<MapMarker>?` | `null` | Initial markers to add after map ready. |
| `Routes` | `IReadOnlyList<MapRoute>?` | `null` | Route lines. Assign a new list to update, or `[]`/`null` to clear. |
| `Regions` | `IReadOnlyList<MapRegion>?` | `null` | Initial region overlays rendered directly from supplied polygon coordinates. |
| `Zones` | `IReadOnlyList<MapZone>?` | `null` | Initial address-driven zones. Each zone resolves one or more addresses to real administrative boundary polygons automatically. |
| `AddMarkerTrigger` | `MarkerAddTrigger` | `Disabled` | User marker-add interaction mode (opt-in). |
| `AllowMarkerRemoval` | `bool` | `false` | Allows marker removal by double-clicking marker (opt-in). |
| `ShowCurrentLocationButton` | `bool` | `true` | Shows locate-me floating button when location service is available. |
| `LocateOnOpen` | `bool` | `false` | Attempts locate flow automatically once map is ready. |
| `LocationPromptTitle` | `string` | `Use your location?` | Consent popup title. |
| `LocationPromptMessage` | `string` | `Allow this app...` | Consent popup body text. |
| `LocationPromptConfirmText` | `string` | `Allow` | Consent popup confirm text. |
| `LocationPromptCancelText` | `string` | `Cancel` | Consent popup cancel text. |
| `OnMapReady` | `EventCallback` | — | Raised when map and JS controller are ready. |
| `OnMapClick` | `EventCallback<MapCoordinate>` | — | Raised on map click. |
| `OnMarkerAdded` | `EventCallback<MapMarker>` | — | Raised after a marker is added by map interaction. |
| `OnMarkerClick` | `EventCallback<MapMarker>` | — | Raised on marker click. |
| `OnMarkerRemoved` | `EventCallback<MapMarker>` | — | Raised after marker removal. |
| `OnCenterPinChanged` | `EventCallback<MapCoordinate>` | — | Raised in center-pin mode when center coordinate changes. |
| `OnMapError` | `EventCallback<string>` | — | Raised on SDK/runtime errors. |
| `OnMyLocationFound` | `EventCallback<MapCoordinate>` | — | Raised after "pin my location" successfully recenters the map. |
| `ShowSearchBox` | `bool` | `false` | Shows the built-in place search box (top-left). Opt-in by default. |
| `SearchPlaceholder` | `string` | `Search for a place…` | Placeholder text for the search input. |
| `SearchDebounceMs` | `int` | `350` | Debounce delay before a typed query triggers a search request. |
| `SearchResultLimit` | `int` | `5` | Maximum number of suggestions shown in the results dropdown. |
| `SearchResultZoom` | `int` | `14` | Zoom level used when a selected result has no viewport (a single point). |
| `OnSearchResultSelected` | `EventCallback<MapSearchResult>` | — | Raised after the camera moves to a user-selected search result. |
| `LocationLock` | `LocationLockOptions?` | `null` | Restricts marker-add/center-pin/search-selection interactions to configured countries/subdivisions. |
| `OnLocationLockRejected` | `EventCallback<MapCoordinate>` | — | Raised when the user attempts to select a point outside the locked area. |

---

## Models and options

### `InitialMapView`

```csharp
public sealed record InitialMapView(double Latitude, double Longitude, double Zoom = 12)
```

Includes `InitialMapView.World` fallback (`0,0,2`).

### `MapCoordinate`

```csharp
public readonly record struct MapCoordinate(double Latitude, double Longitude)
```

### `MapPadding`

```csharp
public sealed record MapPadding(double Top, double Right, double Bottom, double Left)
```

Use with `SetBoundsAsync` to reserve space for toolbars, panels, or a mobile bottom sheet. Values are pixels, clamped to zero through 40% of the canvas height or width per edge. The existing numeric padding overload still defaults to 40 pixels on every side.

### `MapMarker`

```csharp
public sealed record MapMarker(double Latitude, double Longitude, string? Label = null, string Color = "#e81123")
```

Additional optional metadata is supported:
- `Id`
- `Title`, `City`, `District`, `Subdivision`, `Country`
- `ImageUrl`, `Area`, `Price`
- `DetailsUrl`, `DetailsLabel`

### `MapRoute`

```csharp
public sealed record MapRoute
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Color { get; init; } = "#2563eb";
    public IReadOnlyList<MapCoordinate> Points { get; init; } = [];
}
```

Supply ordered coordinates from your routing service. The component draws the line with a white casing and preserves it across style changes. Routes have no point badges and do not move the camera automatically. Use `Markers` separately for destinations, and `SetBoundsAsync` to frame a route. Routes with fewer than two points or invalid coordinates are skipped.

### `MapRegion`

```csharp
public sealed record MapRegion(double[][][] Coordinates, string FillColor = "rgba(0, 120, 212, 0.15)", string StrokeColor = "#0078d4", double StrokeWidth = 2)
```

- `Id`
- optional `Label` (rendered in legend/UI flow)

### `MapZone`

```csharp
public sealed record MapZone
{
    public required IReadOnlyList<string> Addresses { get; init; }
    public string Id { get; init; }
    public string? Label { get; init; }
    public string FillColor { get; init; }
    public string StrokeColor { get; init; }
    public double StrokeWidth { get; init; }
    public string? CountrySet { get; init; }  // optional ISO 3166-1 alpha-2, e.g. "LB" or "US,CA"
}
```

Use `MapZone` when you want CloudMaps to resolve address/place text to boundary polygons for you. A zone can contain one address or multiple addresses that should share the same visual style and label.

### `MapTimeline` / `MapTimelinePoint`

```csharp
public sealed record MapTimelinePoint(double Latitude, double Longitude, DateTime Timestamp)
{
    public string? Label { get; init; }        // place name; labeled points are always visible
    public string? Description { get; init; }  // extra detail shown in the point's popup
}

public sealed record MapTimeline
{
    public string Id { get; init; }
    public string? Name { get; init; }             // shown in point popups
    public string Color { get; init; }             // line + point color (default "#0078d4")
    public bool ShowLine { get; init; } = true;    // connect points with a route line
    public IReadOnlyList<MapTimelinePoint> Points { get; init; } = [];
}
```

Bind timelines via the `Timelines` parameter (diffed by reference — assign a new list to update) or imperatively via `SetTimelinesAsync`. Each timeline renders as its own layer group:

- **Route line + direction arrows** — arrow glyphs are repeated along the path so the direction of travel is readable without playing anything back. Set `ShowLine = false` to draw points only.
- **Start / end badges** — the first and last points get distinct green/red HTML markers captioned with their place name and time, so both ends of the journey are unmistakable at any zoom.
- **Named places** (points with a `Label`) — kept in an unclustered source so a meaningful stop is never swallowed by a cluster. Their labels are collision-managed by the SDK, so crowded areas stay readable.
- **Raw GPS fixes** (points without a `Label`) — clustered. Zoomed out they stack into numbered bubbles; zooming in, or clicking a cluster, breaks them apart until every individual fix is visible.

Clicking a place, a fix, or a start/end badge opens a popup showing the kind, date/time, stop duration, description, distance and average speed from the previous point, elapsed time into the timeline, and coordinates — and raises `OnTimelinePointClick` with a `MapTimelinePointClickEventArgs(Timeline, Point, PointIndex)`. When `FitToTimelines` is `true` (default), the camera smoothly frames the timeline whenever it changes.

### `ZoneCheckResult`

```csharp
public sealed record ZoneCheckResult
{
    public required bool CanZone { get; init; }      // address has a boundary polygon
    public required bool Found { get; init; }         // address was geocoded successfully
    public MapCoordinate? Coordinate { get; init; }  // resolved position (or null)
    public string? GeometryId { get; init; }         // Azure Maps geometry Id (or null)

    public static readonly ZoneCheckResult NotFound; // address could not be geocoded
}
```

### `GeocodeResult`

Contains center and viewport bounds plus optional geometry Id:
- `Latitude`, `Longitude`
- `North`, `South`, `East`, `West`
- `GeometryId`

### `MapSearchResult`

```csharp
public sealed record MapSearchResult(
	string Address, double Latitude, double Longitude,
	double North, double South, double East, double West, string? GeometryId)
```

- `Description` — secondary line (locality/country), when available.

### `LocationLockOptions` / `LocationLockArea`

```csharp
public sealed record LocationLockArea(string CountryCode, IReadOnlyList<string>? SubdivisionCodes = null);

public sealed record LocationLockOptions(IReadOnlyList<LocationLockArea> Areas)
{
	public LocationLockOptions(params string[] countryCodes) : this(...) { }

	public bool ShowBoundary { get; init; } = true;
	public string BoundaryFillColor { get; init; } = "rgba(16, 124, 16, 0.10)";
	public string BoundaryStrokeColor { get; init; } = "#107c10";
	public bool ZoomToBoundary { get; init; } = true;
	public string RestrictionMessage { get; init; } = "This location is outside the allowed area.";
}
```

`CountryCode` is ISO 3166-1 alpha-2 (e.g. `"US"`); `SubdivisionCodes` narrows to specific states/provinces (e.g. `"US-CA"`). When `SubdivisionCodes` is omitted, the entire country is allowed. Boundaries are resolved once (via `AngryMonkey.Cloud.Geography` + Azure Maps geocode/polygon lookup) and enforced client-side for fast, repeated checks.

### Enums / option records

- `MapStyle`
  - `Road`, `GrayscaleLight`, `GrayscaleDark`, `Night`, `RoadShadedRelief`, `Satellite`, `SatelliteRoadLabels`, `HighContrastDark`, `HighContrastLight`
- `MapControlPosition`
  - `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`
- `MapControlOption`
  - `record MapControlOption(bool Enabled = true, MapControlPosition Position = MapControlPosition.TopRight)`
- `MarkerAddTrigger`
  - `Disabled`, `SingleClick`, `DoubleClick`, `CenterPin`

---

## Public runtime methods

All methods are available on `@ref` once map is ready.

```csharp
public Task AddMarkerAsync(MapMarker marker)
public Task AddMarkersAsync(IEnumerable<MapMarker> markers)
public Task RemoveMarkerAsync(string id)
public Task ClearMarkersAsync()

public Task SetRoutesAsync(IEnumerable<MapRoute> routes)
public Task ClearRoutesAsync()

public Task AddRegionsAsync(IEnumerable<MapRegion> regions)
public Task ClearRegionsAsync()

public Task AddZonesAsync(IEnumerable<MapZone> zones)
public Task RemoveZoneAsync(string zoneId)
public Task ClearZonesAsync()
public Task<ZoneCheckResult> CanZoneAsync(string address, string? countrySet = null)

public Task SetTimelinesAsync(IEnumerable<MapTimeline> timelines, bool? fitToBounds = null)
public Task ClearTimelinesAsync()

public Task<GeocodeResult?> GeocodeAsync(string query)
public Task<double[][][]?> GetPolygonAsync(string geometryId)

public Task SetCenterAsync(double latitude, double longitude, int? zoom = null)
public Task SetStyleAsync(MapStyle style)
public Task SetTrafficAsync(bool showFlow, bool showIncidents)
public Task SetCameraOrientationAsync(double? pitch = null, double? bearing = null)
public Task SetBoundsAsync(double south, double west, double north, double east, int paddingPx = 40)
public Task SetBoundsAsync(double south, double west, double north, double east, MapPadding padding)
public Task ShowCurrentLocationAsync(double latitude, double longitude)

// Pin my location — requests device geolocation (prompting for permission if needed)
// and recenters the map. Honors LocationLock. Returns true when recentered.
public Task<bool> PinMyLocationAsync()

// Built-in search box helpers
public void ClearSearch()

// Location lock helper — validate a coordinate against the active LocationLock
public Task<bool> IsPointAllowedByLocationLockAsync(double latitude, double longitude)
```

Component state helpers:
- `IsReady`
- `CurrentMarkers`
- `SearchResults` — current search suggestions, in relevance order
- `IsLocationLockActive` — true once at least one boundary for the current `LocationLock` has resolved
- `IsResolvingLocationLock` — true while location-lock boundaries are being resolved

---

## Events

| Event | Payload | Typical use |
|---|---|---|
| `OnMapReady` | none | Trigger initial marker/region load or camera fit. |
| `OnMapClick` | `MapCoordinate` | Capture clicked position. |
| `OnMarkerAdded` | `MapMarker` | Persist marker created by user interaction. |
| `OnMarkerClick` | `MapMarker` | Show side panel/details for selected marker. |
| `OnMarkerRemoved` | `MapMarker` | Remove from app state/store. |
| `OnCenterPinChanged` | `MapCoordinate` | Address picker / reverse geocode workflow. |
| `OnMapError` | `string` | Logging, telemetry, and user feedback. |
| `OnMyLocationFound` | `MapCoordinate` | React to a successful "pin my location" (e.g. update a form field). |
| `OnSearchResultSelected` | `MapSearchResult` | React to the user picking a search suggestion. |
| `OnLocationLockRejected` | `MapCoordinate` | Show custom feedback when a selection falls outside the locked area. |
| `OnTimelinePointClick` | `MapTimelinePointClickEventArgs` | Show a details panel for the clicked timeline point. |

---

## Usage patterns

### Marker interaction

Marker interactions are opt-in. Set `AddMarkerTrigger` explicitly (default is `Disabled`) and enable `AllowMarkerRemoval` only when needed.

```razor
<AzureMap AddMarkerTrigger="MarkerAddTrigger.DoubleClick"
		  AllowMarkerRemoval="true"
		  OnMarkerAdded="HandleAdded"
		  OnMarkerRemoved="HandleRemoved" />
```

### Route overlays and camera padding

Bind a fresh `Routes` list whenever geometry changes. The example below draws supplied coordinates; replace `Points` with the geometry returned by your routing service. Route calculation and travel instructions belong to that service.

```razor
@using AngryMonkey.CloudComponents.Maps.Components
@using AngryMonkey.CloudComponents.Maps.Models

<AzureMap @ref="_map" Routes="_routes" OnMapReady="FitRouteAsync"
          InitialView="new InitialMapView(33.89, 35.50, 13)" />
<button type="button" @onclick="FitRouteAsync">Show full route</button>
<button type="button" @onclick="ClearRoute">Clear route</button>

@code {
    private AzureMap? _map;
    private IReadOnlyList<MapRoute> _routes =
    [
        new MapRoute
        {
            Id = "directions",
            Points = [new(33.89, 35.50), new(33.895, 35.505), new(33.90, 35.51)]
        }
    ];

    private async Task FitRouteAsync()
    {
        if (_map is null || _routes.Count == 0)
            return;

        IReadOnlyList<MapCoordinate> points = _routes[0].Points;
        await _map.SetBoundsAsync(
            points.Min(point => point.Latitude), points.Min(point => point.Longitude),
            points.Max(point => point.Latitude), points.Max(point => point.Longitude),
            new MapPadding(130, 50, 210, 50));
    }

    private void ClearRoute() => _routes = [];
}
```

For imperative updates after map readiness, use `await _map.SetRoutesAsync(routes)` and `await _map.ClearRoutesAsync()`. Clearing routes leaves markers, regions, and timelines in place. Choose either bound state or imperative updates as the owner of route state; bound updates are detected when the list reference changes.

### Center-pin location picker

```razor
<AzureMap AddMarkerTrigger="MarkerAddTrigger.CenterPin"
		  OnCenterPinChanged="HandleCenterPinChanged" />
```

Use `OnCenterPinChanged` + your reverse geocode call to create location picker UX — or use [`LocationPicker`](#location-picker-locationpicker), which does all of it on Google Maps. On `GoogleMap`, `OnCenterPinMoved` also says whether the person moved the map (`MapCenterChange.ByUser`) or the host did (`SetCenterAsync`, the first view).

### Regions and legend overlays

```csharp
var region = new MapRegion(coordinates)
{
	Label = "Region A"
};

await _map.AddRegionsAsync(new[] { region });
```

### Map zones (address-driven boundaries)

Use zones when you want boundary rendering out of the box with full control over labels and colors.

> **Location pin behaviour**: when a zone boundary is successfully drawn, the blue location dot is automatically hidden — the boundary already communicates the resolved area. The pin is restored when all zones are removed.

```csharp
// Single address — locked to Germany so "Berlin" never resolves to an unrelated place
var berlinZone = new MapZone
{
	Addresses = ["Berlin"],
	Label = "Berlin",
	FillColor = "#0078d426",
	StrokeColor = "#0078d4",
	StrokeWidth = 2,
	CountrySet = "DE"   // ISO 3166-1 alpha-2
};
await _map.AddZonesAsync([berlinZone]);

// Multiple addresses in one shared zone style
var majorCities = new MapZone
{
	Addresses = ["Lyon", "Marseille"],
	Label = "Southern France",
	FillColor = "#e8420026",
	StrokeColor = "#e84200",
	CountrySet = "FR"
};
await _map.AddZonesAsync([majorCities]);

// Remove one zone or clear all zone overlays
await _map.RemoveZoneAsync(berlinZone.Id);
await _map.ClearZonesAsync();
```

### Check if an address can be zoned

Use `CanZoneAsync` before drawing to validate input, show feedback, or decide whether to fall back to a marker.
Pass `countrySet` to lock the check to the same country you will use when actually zoning.

```csharp
// "Lebanon" could match Lebanon, Pennsylvania without a country lock.
var check = await _map.CanZoneAsync("Lebanon", countrySet: "LB");

if (check.CanZone)
{
	// Safe to call AddZonesAsync — a boundary polygon is available.
	await _map.AddZonesAsync([new MapZone { Addresses = ["Lebanon"], Label = "Lebanon", CountrySet = "LB" }]);
}
else if (check.Found)
{
	// Address geocoded but no polygon boundary exists (e.g. a street address or POI).
	// You could fall back to a marker at check.Coordinate.
	StatusMessage = "No boundary available for this location.";
}
else
{
	StatusMessage = "Address not recognised.";
}
```

### Geocode + polygon boundary flow (advanced)

Use this lower-level flow when you need manual control of geocoding/polygon retrieval.

```csharp
var geocode = await _map.GeocodeAsync("Berlin, Germany");
if (geocode?.GeometryId is { Length: > 0 } geometryId)
{
	var polygon = await _map.GetPolygonAsync(geometryId);
	if (polygon is not null)
	{
		await _map.AddRegionsAsync(new[]
		{
			new MapRegion(polygon) { Label = "Berlin" }
		});
	}
}
```

### Built-in place search

```razor
<AzureMap ShowSearchBox="true"
		  SearchPlaceholder="Search for a city, address, or landmark…"
		  SearchResultLimit="6"
		  OnSearchResultSelected="HandleSearchResultSelected" />

@code {
	private Task HandleSearchResultSelected(MapSearchResult result)
	{
		// Camera has already flown to the result; use it to update app state.
		return Task.CompletedTask;
	}
}
```

The search box debounces keystrokes (`SearchDebounceMs`), queries the Azure Maps fuzzy search API, and shows a keyboard-navigable dropdown (arrow keys + Enter/Escape). Selecting a result flies the camera to its viewport (or center + `SearchResultZoom` when no viewport is available). When `LocationLock` is active, a result outside the locked area raises `OnLocationLockRejected` instead of moving the camera. Call `_map.ClearSearch()` to reset the box programmatically.

### Pin my location

```razor
<AzureMap ShowCurrentLocationButton="true"
		  OnMyLocationFound="HandleMyLocationFound"
		  @ref="_map" />

<button @onclick="() => _map!.PinMyLocationAsync()">Use my location</button>

@code {
	private AzureMap? _map;

	private Task HandleMyLocationFound(MapCoordinate coordinate)
	{
		// Recenter finished — persist the coordinate, update a form, etc.
		return Task.CompletedTask;
	}
}
```

"Pin my location" is available two ways: the built-in floating locate button (`ShowCurrentLocationButton`) or calling `PinMyLocationAsync()` directly (e.g. from your own button). Both call through the registered `ILocationService`, which prompts for permission via the component's consent popup when needed, then recenters the map and raises `OnMyLocationFound`. Register the implementation that matches your host:

- **Blazor WebAssembly / Server (browser)** — `CloudComponents.Maps`'s `WebLocationService`, using `navigator.geolocation` through JS isolation.
- **.NET MAUI Blazor Hybrid** — `CloudComponents.Maps.Maui`'s `MauiLocationService`, using the native `Geolocation`/`Permissions` MAUI Essentials APIs.

```csharp
// Web / WebAssembly
builder.Services.AddScoped<ILocationService, WebLocationService>();

// .NET MAUI
builder.Services.AddSingleton<ILocationService, MauiLocationService>();
```

If no `ILocationService` is registered, the locate button is hidden and `PinMyLocationAsync()` returns `false`.

### Set and save a location

This pattern lets users click to pick a coordinate, persist it, and restore it later.

```razor
<AzureMap AddMarkerTrigger="MarkerAddTrigger.Disabled"
		  ShowSearchBox="false"
		  ShowCurrentLocationButton="true"
		  OnMapClick="HandleMapClick"
		  @ref="_map" />

<button @onclick="SaveSelectedAsync">Save selected location</button>
<button @onclick="RestoreSavedAsync">Restore saved location</button>

@code {
	private AzureMap? _map;
	private MapCoordinate? _selected;

	private Task HandleMapClick(MapCoordinate point)
	{
		_selected = point;
		return Task.CompletedTask;
	}

	private async Task SaveSelectedAsync()
	{
		if (!_selected.HasValue) return;
		// Persist to your store (LocalStorage, API, database, etc.)
	}

	private async Task RestoreSavedAsync()
	{
		// Load previously saved coordinate, then:
		// await _map!.SetCenterAsync(savedLat, savedLng, 15);
		// await _map.AddMarkerAsync(new MapMarker(savedLat, savedLng, "Saved"));
	}
}
```

### Location lock (restrict to countries/subdivisions)

```razor
<AzureMap LocationLock="@_lock"
		  AddMarkerTrigger="MarkerAddTrigger.SingleClick"
		  OnLocationLockRejected="HandleLockRejected" />

@code {
	// Whole countries:
	private readonly LocationLockOptions _lock = new("US", "CA");

	// Or specific subdivisions within a country:
	// private readonly LocationLockOptions _lock = new(
	//     new[] { new LocationLockArea("US", new[] { "US-CA", "US-NY" }) });

	private Task HandleLockRejected(MapCoordinate coordinate)
	{
		// A built-in toast already shows LocationLockOptions.RestrictionMessage;
		// use this event for additional telemetry/UX if needed.
		return Task.CompletedTask;
	}
}
```

When `LocationLock` is set, the component resolves each configured country/subdivision to a boundary polygon (via `AngryMonkey.Cloud.Geography` for country/subdivision lookup plus Azure Maps geocode/polygon APIs), then enforces it client-side for marker-add clicks, center-pin dragging, "pin my location", and search-result selection. The client-side validator uses a cached lock bounding-box fast-path before polygon checks, and large boundary rings are simplified to keep repeated checks responsive. Set `ShowBoundary = false` to hide the overlay, or tune `BoundaryFillColor`/`BoundaryStrokeColor`/`ZoomToBoundary`/`RestrictionMessage` as needed. Assign a new `LocationLockOptions` instance (or `null` to clear) to change the lock at runtime — the component re-resolves automatically.

---

## Controls and interactions

Enable controls by supplying `MapControlOption` values:

```razor
<AzureMap ZoomControl="@(new MapControlOption(true, MapControlPosition.TopRight))"
		  StyleControl="@(new MapControlOption(true, MapControlPosition.TopLeft))"
		  FullscreenControl="@(new MapControlOption(true))" />
```

Interaction toggles can be switched independently:

- `DragPanInteraction`
- `DragRotateInteraction`
- `ScrollZoomInteraction`
- `DblClickZoomInteraction`
- `BoxZoomInteraction`
- `KeyboardInteraction`
- `TouchInteraction`

---

## Styling

Primary styles are defined in:
- `Components/AzureMap.razor.less` (source)
- compiled scoped CSS (`AzureMap.razor.css`)

Key CSS hooks:
- `.map-host`
- `.map-canvas`
- `.map-pin`
- `.map-legend`, `.map-legend-item`, `.map-legend-swatch`, `.map-legend-label`
- `.map-permission-*`
- `.map-search`, `.map-search-box`, `.map-search-input`, `.map-search-results`, `.map-search-result`
- `.map-lock-toast`

`GoogleMap` adds `.map-fullscreen`, `.map-controls`, `.map-control` and `.map-control-group` (locate me and zoom, bottom right; top right on maps narrower than 480px, where the zoom buttons give way to pinching). The `AzureMap` locate button uses `.btn` within the map host.

Theme the Google map and the picker with CSS variables set on any ancestor:

| Variable | Used for | Default |
|---|---|---|
| `--cloudcomponents-map-pin-color` | The center pin | `#e81123` |
| `--cloudcomponents-map-accent` | Primary buttons, the active road / satellite button, focus rings | `#0078d4` |
| `--cloudcomponents-map-accent-ink` | Text on the accent | `#fff` |

---

## Troubleshooting

### “Azure Maps subscription key is not configured”

Provide one of:
- `SubscriptionKey` parameter on component
- `builder.Services.AddAzureMaps(...)` startup registration

### “Map renders but no controls appear”

Ensure each control has `Enabled = true` in its `MapControlOption`.

### “Markers do not add on click”

Check `AddMarkerTrigger` is not `Disabled`, and verify map is interactive.

### “Style switch appears to do nothing”

Use valid `MapStyle` enum values and verify base map tiles are permitted by your Azure Maps SKU.

### “Location button not visible”

`ShowCurrentLocationButton` must be true and an `ILocationService` implementation must be available.

### “Pin my location does nothing on mobile”

Ensure `CloudComponents.Maps.Maui`'s `MauiLocationService` is registered as `ILocationService` and the app has requested the `LocationWhenInUse` permission in its platform manifest (`AndroidManifest.xml` / `Info.plist`).

### “Search box shows no results”

Verify the Azure Maps subscription key is valid and has Search API access; check `OnMapError` for the underlying failure message.

### “Search feels slow/freezes when LocationLock is enabled”

Upgrade to the latest package version. Recent updates added a cached lock bounding-box fast-path and polygon ring simplification in the JS interop layer to avoid expensive per-keystroke point-in-polygon checks on very large boundaries.

### “Location lock rejects everything / boundary never appears”

Confirm the `CountryCode`/`SubdivisionCodes` in `LocationLockOptions` are valid ISO codes recognized by `AngryMonkey.Cloud.Geography`, and that `IsResolvingLocationLock` has completed (boundary resolution is asynchronous) before interacting with the map.

---

## License

See repository licensing terms.

---

## Angry Monkey Cloud

This project is part of the [Angry Monkey Cloud](https://angrymonkeycloud.com) open-source ecosystem. Follow the shared [AI development instructions](https://github.com/angrymonkeycloud/CloudDocs/blob/main/docs/ai/instructions.md) and browse the [project catalog](https://angrymonkeycloud.com) and [GitHub organization](https://github.com/angrymonkeycloud).
