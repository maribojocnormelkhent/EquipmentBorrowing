using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Application.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class BorrowingsViewModel : ObservableObject
{
    private readonly EquipmentApiClient _api;

    public ObservableCollection<BorrowingDetail> ActiveBorrowings { get; } = new();

    [ObservableProperty]
    private BorrowingDetail? selectedBorrowing;

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    private string? emptyMessage;

    [ObservableProperty]
    private bool isLoading;

    public BorrowingsViewModel(EquipmentApiClient api)
    {
        _api = api;
    }

    public async Task LoadAsync()
    {
        IsLoading = true;
        EmptyMessage = null;
        try
        {
            var items = await _api.GetActiveAsync();

            ActiveBorrowings.Clear();
            foreach (var item in items)
                ActiveBorrowings.Add(item);

            EmptyMessage = items.Count == 0 ? "No active borrowings." : null;
        }
        catch (ApiClientException ex)
        {
            StatusMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        StatusMessage = null;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ReturnAsync()
    {
        if (SelectedBorrowing is null)
        {
            StatusMessage = "Please select a borrowing to return.";
            return;
        }

        var request = new ReturnEquipmentRequest(SelectedBorrowing.Id);

        try
        {
            var result = await _api.ReturnAsync(request);

            StatusMessage = result.Success
                ? $"Borrowing #{result.Borrowing!.Id} returned successfully."
                : $"Could not return: {result.ErrorMessage}";
        }
        catch (ApiClientException ex)
        {
            StatusMessage = ex.Message;
        }

        await LoadAsync();
    }
}