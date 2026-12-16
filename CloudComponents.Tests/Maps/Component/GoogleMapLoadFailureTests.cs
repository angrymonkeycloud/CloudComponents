using AngryMonkey.CloudComponents.Maps.Components;
using AngryMonkey.CloudComponents.Maps.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;

namespace CloudComponents.Tests.Maps.Component;

/// <summary>
/// The Google map when Google's script cannot be reached (a phone on a weak connection): the map shows a panel with a way to try
/// again instead of throwing into the page that holds it.
/// </summary>
public sealed class GoogleMapLoadFailureTests : BunitContext
{
    private readonly FakeMapJs _js = new();

    public GoogleMapLoadFailureTests()
    {
        Services.RemoveAll<IJSRuntime>();
        Services.AddSingleton<IJSRuntime>(_js);
        Services.AddSingleton<ILocationService>(new FakeLocationService { Permission = LocationPermissionState.Unsupported });
    }

    private IRenderedComponent<GoogleMap> RenderMap()
    {
        IRenderedComponent<GoogleMap> cut = Render<GoogleMap>(parameters => parameters.Add(map => map.ApiKey, "test-key"));
        _js.Dispatch = work => cut.InvokeAsync(work);
        return cut;
    }

    [Fact]
    public void A_script_that_cannot_be_loaded_shows_a_try_again_panel_instead_of_failing_the_page()
    {
        _js.Module.Throws("createMap", new JSException("Google Maps JavaScript API could not be loaded."));

        IRenderedComponent<GoogleMap> cut = RenderMap();

        cut.WaitForAssertion(() => Assert.Contains("could not be loaded", cut.Find(".map-load-failed-message").TextContent));
        Assert.Equal("Try again", cut.Find(".map-load-failed-retry").TextContent);
        Assert.False(cut.Instance.IsReady);
    }

    [Fact]
    public void Try_again_loads_the_map_and_removes_the_panel()
    {
        _js.Module.Throws("createMap", new JSException("Google Maps JavaScript API could not be loaded."));
        IRenderedComponent<GoogleMap> cut = RenderMap();
        cut.WaitForElement(".map-load-failed-retry");

        _js.Module.Returns("createMap", _js.Controller);
        cut.Find(".map-load-failed-retry").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".map-load-failed")));
        Assert.Equal(2, _js.Module.CallsTo("createMap").Count);
        Assert.Single(_js.Imports);
    }

    [Fact]
    public void A_retry_that_fails_again_offers_the_button_again()
    {
        _js.Module.Throws("createMap", new JSException("Google Maps JavaScript API could not be loaded."));
        IRenderedComponent<GoogleMap> cut = RenderMap();
        cut.WaitForElement(".map-load-failed-retry");

        cut.Find(".map-load-failed-retry").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, _js.Module.CallsTo("createMap").Count);
            Assert.False(cut.Find(".map-load-failed-retry").HasAttribute("disabled"));
        });
    }

    [Fact]
    public void A_map_that_loads_shows_no_panel()
    {
        IRenderedComponent<GoogleMap> cut = RenderMap();

        cut.WaitForAssertion(() => Assert.True(_js.Module.WasCalled("createMap")));
        Assert.Empty(cut.FindAll(".map-load-failed"));
    }
}
