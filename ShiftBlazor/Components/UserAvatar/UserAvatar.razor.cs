using ShiftSoftware.ShiftIdentity.Core.DTOs;
using ShiftSoftware.ShiftIdentity.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using ShiftSoftware.ShiftIdentity.Blazor;

namespace ShiftSoftware.ShiftBlazor.Components;

public partial class UserAvatar : IDisposable
{
    [Inject] IDialogService Dialog { get; set; } = default!;
    [Inject] IdentitySession tokenStore { get; set; } = default!;
    [Inject] AuthenticationStateProvider AuthenticationStateProvider { get; set; } = default!;
    [Inject] NavigationManager NavigationManager { get; set; } = default!;

    [CascadingParameter]
    private AppLayoutContext? App { get; set; }

    [Parameter]
    public MouseEvent ActivationEvent { get; set; } = MouseEvent.LeftClick;

    [Parameter]
    public RenderFragment? MenuItemsTemplate { get; set; }

    [Parameter]
    public bool ShowClosedOpenIcon { get; set; }

    [Parameter]
    public string? IconClosed { get; set; } = Icons.Material.Filled.KeyboardArrowDown;

    [Parameter]
    public string? IconOpen { get; set; } = Icons.Material.Filled.KeyboardArrowUp;

    public bool IsOpen = false;
    
    TokenUserDataDTO? userdata;

    protected override async Task OnInitializedAsync()
    {
        AuthenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
        await LoadUserAsync();
    }

    private async Task LoadUserAsync() => userdata = (await tokenStore.GetTokenAsync())?.UserData;

    // The first read has no user when the session could not be renewed at that moment.
    private void OnAuthenticationStateChanged(Task<AuthenticationState> state) => _ = InvokeAsync(async () =>
    {
        await LoadUserAsync();
        StateHasChanged();
    });

    void IDisposable.Dispose() => AuthenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;

    internal async Task Logout()
    {
        if (App?.SignOutAsync is { } signOut)
        {
            await signOut();
            return;
        }

        await tokenStore.LogOutAsync();
        NavigationManager.NavigateTo("/", true);
    }

    internal async Task OpenSettings() => await Dialog.ShowAsync<Settings>();

    internal void IsOpenHandler(bool open) => IsOpen = open;

    internal void GoToIdentity()
    {
        NavigationManager.NavigateTo($"{IdentityOptions.FrontEndBaseUrl}/{Constants.IdentityRoutePreifix}/UserDataForm");
    }
}
