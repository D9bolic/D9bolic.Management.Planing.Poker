using D9bolic.PlanningPoker.API.Client;
using D9bolic.PlanningPoker.UI.Blazor.Client.Components.Dialogs;
using D9bolic.UI.Blazor.Controls.Dialogs;
using MudBlazor;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

public interface ITShirtSizeService
{
    Task<IEnumerable<TShirtSize>> GetTShirtSizes();

    /// <summary>
    /// Opens <see cref="TShirtSizeDialog"/> to collect input, then POSTs the new size via the API.
    /// Returns the created <see cref="TShirtSize"/> with its assigned Id, or <c>null</c> if cancelled.
    /// </summary>
    Task<TShirtSize?> CreateTShirtSize();

    /// <summary>
    /// Opens <see cref="TShirtSizeDialog"/> pre-populated with <paramref name="size"/>, then PUTs the
    /// updated size via the API.
    /// </summary>
    Task UpdateTShirtSize(TShirtSize size);

    /// <summary>
    /// Opens a <see cref="ConfirmationDialog"/> and, on confirmation, DELETEs the size via the API.
    /// Returns <c>true</c> if the size was deleted, <c>false</c> if the user cancelled.
    /// </summary>
    Task<bool> TryDeleteTShirtSize(TShirtSize size);
}

public class TShirtSizeService : ITShirtSizeService
{
    private readonly ID9bolicPlanningPokerAPIClient _apiClient;
    private readonly IDialogService _dialogService;
    private readonly ISnackbar _snackbar;

    public TShirtSizeService(
        ID9bolicPlanningPokerAPIClient apiClient,
        IDialogService dialogService,
        ISnackbar snackbar)
    {
        _apiClient = apiClient;
        _dialogService = dialogService;
        _snackbar = snackbar;
    }

    public async Task<IEnumerable<TShirtSize>> GetTShirtSizes()
    {
        return await _apiClient.TShirtSizeResource.GetTShirtSizes(CancellationToken.None);
    }

    public async Task<TShirtSize?> CreateTShirtSize()
    {
        var model = new TShirtSize();

        var parameters = new DialogParameters
        {
            { "Title", "Add new T-Shirt size" },
            { "Icon", Icons.Material.Filled.Add },
            { "Model", model }
        };

        var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium };
        var dialog = await _dialogService.ShowAsync<TShirtSizeDialog>("Add new T-Shirt size", parameters, options);
        var dialogResult = await dialog.Result;
        if (dialogResult.Canceled)
            return null;

        var result = dialogResult.Data as TShirtSize;
        var id = await _apiClient.TShirtSizeResource.CreateTShirtSize(
            new TShirtSizeResource.CreateTShirtSizeParams { Body = result },
            CancellationToken.None);
        result!.Id = id;

        _snackbar.Add($"T-Shirt size {result.Name} created", Severity.Success);
        return result;
    }

    public async Task UpdateTShirtSize(TShirtSize size)
    {
        var parameters = new DialogParameters
        {
            { "Title", $"Edit {size.Name}" },
            { "Icon", Icons.Material.Filled.Edit },
            { "Model", size }
        };

        var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium };
        var dialog = await _dialogService.ShowAsync<TShirtSizeDialog>($"Edit {size.Name}", parameters, options);
        var dialogResult = await dialog.Result;
        if (dialogResult.Canceled)
            return;

        var result = dialogResult.Data as TShirtSize;
        await _apiClient.TShirtSizeResource.UpdateTShirtSize(
            new TShirtSizeResource.UpdateTShirtSizeParams { Body = result },
            CancellationToken.None);

        _snackbar.Add($"T-Shirt size {result!.Name} updated", Severity.Success);
    }

    public async Task<bool> TryDeleteTShirtSize(TShirtSize size)
    {
        var parameters = new DialogParameters
        {
            { "Title", $"Remove {size.Name}" },
            { "Icon", Icons.Material.Filled.Delete },
            { "Message", $"Do you really want to delete T-Shirt size {size.DisplayName ?? size.Name}?" }
        };

        var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium };
        var dialog = await _dialogService.ShowAsync<ConfirmationDialog>($"Remove {size.Name}", parameters, options);
        var result = await dialog.Result;
        if (result.Canceled)
            return false;

        await _apiClient.TShirtSizeResource.DeleteTShirtSize(size.Id, CancellationToken.None);
        _snackbar.Add($"T-Shirt size {size.Name} deleted", Severity.Success);
        return true;
    }
}
