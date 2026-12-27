using System.Text.Json;
using AngryMonkey.CloudComponents.Maps.Components;
using AngryMonkey.CloudComponents.Maps.Models;
using AngryMonkey.CloudComponents.Maps.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;

namespace CloudComponents.Tests.Maps.Component;

/// <summary>A host with many markers draws only the difference, in one call, and only what is on screen.</summary>
public sealed class GoogleMapMarkersTests : BunitContext
{
    private readonly FakeMapJs _js = new();

    public GoogleMapMarkersTests()
    {
        Services.RemoveAll<IJSRuntime>();
        Services.AddSingleton<IJSRuntime>(_js);
        Services.AddSingleton<ILocationService>(new FakeLocationService { Permission = LocationPermissionState.Unsupported });
    }

    private IRenderedComponent<GoogleMap> RenderMap(Action<ComponentParameterCollectionBuilder<GoogleMap>>? more = null)
    {
        IRenderedComponent<GoogleMap> cut = Render<GoogleMap>(parameters =>
        {
            parameters.Add(map => map.ApiKey, "test-key");
            more?.Invoke(parameters);
        });
        _js.Dispatch = work => cut.InvokeAsync(work);
        cut.WaitForAssertion(() => Assert.True(_js.Module.WasCalled("createMap")));
        return cut;
    }

    private static MapMarker Marker(string id, double latitude = 33.9) => new(latitude, 35.5, id) { Id = id };

    [Fact]
    public async Task Setting_the_markers_sends_only_what_was_removed_added_or_changed()
    {
        IRenderedComponent<GoogleMap> cut = RenderMap();
        await cut.InvokeAsync(() => cut.Instance.SetMarkersAsync([Marker("a"), Marker("b"), Marker("c")]));

        await cut.InvokeAsync(() => cut.Instance.SetMarkersAsync([Marker("a"), Marker("b", 34.1), Marker("d")]));

        JsCall change = _js.Controller.CallsTo("setMarkers")[^1];
        Assert.Equal(2, _js.Controller.CallsTo("setMarkers").Count);
        Assert.Equal(["c"], change.Json(0).EnumerateArray().Select(id => id.GetString()));
        Assert.Equal(["b", "d"], change.Json(1).EnumerateArray().Select(marker => marker.GetProperty("id").GetString()));
        Assert.Equal(["a", "b", "d"], cut.Instance.CurrentMarkers.Keys.Order());
    }

    [Fact]
    public async Task Setting_the_same_markers_again_draws_nothing()
    {
        IRenderedComponent<GoogleMap> cut = RenderMap();
        await cut.InvokeAsync(() => cut.Instance.SetMarkersAsync([Marker("a")]));

        await cut.InvokeAsync(() => cut.Instance.SetMarkersAsync([Marker("a")]));

        Assert.Single(_js.Controller.CallsTo("setMarkers"));
    }

    [Fact]
    public async Task The_view_is_reported_only_to_a_host_that_asks_for_it()
    {
        MapViewport? seen = null;
        IRenderedComponent<GoogleMap> cut = RenderMap(parameters => parameters.Add(map => map.OnViewChanged, view => seen = view));

        Assert.Contains("\"notifyViewChanged\":true", _js.Module.CallsTo("createMap")[0].ArgsJson);
        await cut.InvokeAsync(() => cut.Instance.NotifyViewChangedAsync(33, 35, 34, 36, 9.5));
        Assert.Equal(new MapViewport(33, 35, 34, 36, 9.5), seen);
    }

    [Fact]
    public void A_host_that_does_not_ask_gets_no_view_calls()
    {
        RenderMap();

        Assert.Contains("\"notifyViewChanged\":false", _js.Module.CallsTo("createMap")[0].ArgsJson);
    }

    [Theory]
    [InlineData(33.5, 35.5, 0, true)]
    [InlineData(34.2, 35.5, 0, false)]
    [InlineData(34.2, 35.5, 0.25, true)]
    [InlineData(33.5, 34.8, 0.25, true)]
    [InlineData(33.5, 34.7, 0.25, false)]
    public void A_view_contains_what_is_on_screen_and_a_margin_around_it(double latitude, double longitude, double margin, bool inside) =>
        Assert.Equal(inside, new MapViewport(33, 35, 34, 36, 9).Contains(latitude, longitude, margin));

    [Theory]
    [InlineData(179.5, true)]
    [InlineData(-179.5, true)]
    [InlineData(0, false)]
    public void A_view_across_the_date_line_contains_both_sides(double longitude, bool inside) =>
        Assert.Equal(inside, new MapViewport(-1, 179, 1, -179, 9).Contains(0, longitude));
}
