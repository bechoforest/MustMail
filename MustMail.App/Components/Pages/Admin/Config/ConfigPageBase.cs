using Microsoft.AspNetCore.Components.Routing;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.Options;
using Microsoft.Graph.Models;
using Microsoft.JSInterop;
using MudBlazor.Utilities;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MustMail.App.Components.Pages.Admin.Config;

public partial class ConfigPageBase : ComponentBase
{
    protected MudForm? SettingsForm;
    protected Configuration Configuration = null!;
    protected bool HasUnsavedChanges;

    // Changes on most pages only apply after a restart, pages that are applied live override this
    protected virtual bool ChangesRequireRestart => true;

    private IDisposable? registration;

    [Inject] public IJSRuntime JS { get; set; } = null!;
    [Inject] public ISnackbar Snackbar { get; set; } = null!;
    [Inject] public IConfiguration RawConfiguration { get; set; } = null!;
    [Inject] public NavigationManager Navigation {  get; set; } = null!;
    [Inject] public IDialogService DialogService { get; set; } = null!;

    private async ValueTask OnLocationChanging(LocationChangingContext context)
    {
        // If the user has changed anything since the last save ask if they want to leave without saving
        if (HasUnsavedChanges)
        {
            bool confirmed = await DialogService.ShowMessageBoxAsync(
                "Unsaved Changes",
                "You have unsaved changes that will be lost. Are you sure you want to leave this page?",
                yesText: "Leave",
                cancelText: "Stay") ?? false;
            
            // User wants to save
            if (!confirmed)
            {
                context.PreventNavigation();
            }
            // User leaving with unsaved changes as such reset config back to current config
            else
            {
                Configuration = RawConfiguration.Get<Configuration>()!;
            }
        }
    }

    protected override void OnInitialized()
    {
        Configuration = RawConfiguration.Get<Configuration>()!;
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            registration =
                Navigation.RegisterLocationChangingHandler(OnLocationChanging);
        }
    }

    protected async Task ValidateAndSave()
    {
        if (SettingsForm is null) return;

        await SettingsForm.ValidateAsync();

        if (!SettingsForm.IsValid)
        {
            _ = Snackbar.Add("Fix validation errors before saving.", Severity.Error);
            return;
        }

        await File.WriteAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Data", "appsettings.json"),
            JsonSerializer.Serialize(Configuration, JsonDefaults.Options));

        _ = Snackbar.Add("Settings saved successfully.", Severity.Success);

        if (HasUnsavedChanges && ChangesRequireRestart)
        {
            _ = Snackbar.Add(new MarkupString("A restart is required for setting changes to take effect.<br> This message will persist until the application is restarted."), Severity.Warning, config =>
            {
                config.RequireInteraction = true;
                config.ShowCloseIcon = false;
                config.Icon = @Icons.Material.Filled.RestartAlt;
            });
        }

        HasUnsavedChanges = false;
    }

    protected void OnFieldChanged(FormFieldChangedEventArgs args) => HasUnsavedChanges = true;

    protected async Task CopyToClipboard(string value)
    {
        await JS.InvokeVoidAsync("navigator.clipboard.writeText", value);
        _ = Snackbar.Add("Environment variable copied to clipboard.", Severity.Success);
    }

    public void Dispose() => registration?.Dispose();

    protected string? ValidateAllowedEmail(string value)
    {
        return AllowedEmailRegex().IsMatch(value.Trim())
            ? null
            : "Enter a valid email address or wildcard domain (e.g. user@example.com or *@example.com).";
    }

    [GeneratedRegex(@"^(\*|[A-Za-z0-9._%+-]+)@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$")]
    protected static partial Regex AllowedEmailRegex();
}
