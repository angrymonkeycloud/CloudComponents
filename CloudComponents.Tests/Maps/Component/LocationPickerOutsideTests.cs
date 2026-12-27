using AngryMonkey.CloudComponents.Maps.Components;
using AngryMonkey.CloudComponents.Maps.Models;
using AngryMonkey.CloudComponents.Maps.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;

namespace CloudComponents.Tests.Maps.Component;

/// <summary>A pin outside the allowed countries is refused, or only pointed out when the host lets the person decide.</summary>
public sealed class LocationPickerOutsideTests : BunitContext
{
    private readonly FakeMapJs _js = new();
    private LocationSelection? _selected;

    public LocationPickerOutsideTests()
    {
        Services.RemoveAll<IJSRuntime>();
        Services.AddSingleton<IJSRuntime>(_js);
        Services.AddSingleton<ILocationService>(new FakeLocationService { Permission = LocationPermissionState.Unsupported });
        Services.AddOptions();
    }

    private async Task<IRenderedComponent<LocationPicker>> PlaceInSyriaAsync(bool allowOutside)
    {
        ReverseGeocodeResult syria = new("SY", null, null, "Talkalakh", null, null, FreeformAddress: "Talkalakh, Syria");
        _js.Controller.Returns("reverseGeocode", syria);
        _js.Module.Returns("reverseGeocode", syria);
        IRenderedComponent<LocationPicker> cut = Render<LocationPicker>(parameters => parameters
            .Add(picker => picker.ApiKey, "test-key")
            .Add(picker => picker.ShowAddressActions, true)
            .Add(picker => picker.ShowLocationOnlyAction, true)
            .Add(picker => picker.AllowedCountries, ["LB"])
            .Add(picker => picker.AllowOutside, allowOutside)
            .Add(picker => picker.OnLocationSelected, selection => _selected = selection));
        _js.Dispatch = work => cut.InvokeAsync(work);
        GoogleMap map = cut.FindComponent<GoogleMap>().Instance;
        await cut.InvokeAsync(map.NotifyMapReadyAsync);
        await cut.InvokeAsync(() => map.NotifyCenterPinChangedAsync(34.63, 36.25, true));
        cut.WaitForAssertion(() => Assert.True(cut.Instance.IsOutsideAllowedArea), TimeSpan.FromSeconds(5));
        return cut;
    }

    [Fact]
    public async Task A_pin_outside_cannot_be_used_by_default()
    {
        IRenderedComponent<LocationPicker> cut = await PlaceInSyriaAsync(allowOutside: false);

        Assert.Equal(2, cut.FindAll(".locationpicker-card-actions button[disabled]").Count);
    }

    [Fact]
    public async Task A_host_can_let_the_person_keep_the_location_without_the_address_found_there()
    {
        IRenderedComponent<LocationPicker> cut = await PlaceInSyriaAsync(allowOutside: true);
        Assert.Contains("_note", cut.Find(".locationpicker-card-outside").ClassName);

        cut.FindAll(".locationpicker-card-actions button").Single(button => !button.HasAttribute("disabled")).Click();

        cut.WaitForAssertion(() => Assert.Equal(new MapCoordinate(34.63, 36.25), _selected?.Location));
        Assert.Null(_selected!.Address);
    }
}
