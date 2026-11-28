using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Domain;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class EquipmentViewModel : ObservableObject
{
    private readonly EquipmentApiClient _api;

    public ObservableCollection<Equipment> EquipmentItems { get; } = new();
    public ObservableCollection<Student> Students { get; } = new();

    [ObservableProperty]
    private Student? selectedStudent;

    [ObservableProperty]
    private DateTimeOffset expectedReturnDate = DateTimeOffset.Now.AddDays(7);

    [ObservableProperty]
    private string? statusMessage;

    public EquipmentViewModel(EquipmentApiClient api)
    {
        _api = api;
    }

    public async Task LoadAsync()
    {
        try
        {
            var items = await _api.EquipmentAsync();
            var students = await _api.StudentsAsync();

            EquipmentItems.Clear();
            foreach (var item in items)
                EquipmentItems.Add(item);

            Students.Clear();
            foreach (var student in students)
                Students.Add(student);

            if (items.Count == 0)
                StatusMessage = "No equipment registered yet.";
        }
        catch (ApiClientException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    // UC-03: exactly one selected item.
    [RelayCommand]
    private async Task BorrowAsync(IList? selectedItems)
    {
        if (SelectedStudent is null)
        {
            StatusMessage = "Please select a student.";
            return;
        }

        var items = selectedItems?.Cast<Equipment>().ToList() ?? new List<Equipment>();
        if (items.Count != 1)
        {
            StatusMessage = "Select exactly one item to borrow, or use 'Check Out Selected' for two or more.";
            return;
        }

        var request = new BorrowEquipmentRequest(
            SelectedStudent.Id, items[0].Id, ExpectedReturnDate.DateTime);

        await RunAsync(async () =>
        {
            var result = await _api.BorrowAsync(request);

            return result.Success
                ? $"Borrowed successfully. Borrowing #{result.Borrowing!.Id} created."
                : $"Could not borrow: {result.ErrorMessage}";
        });
    }

    // UC-06: two or more selected items, committed together or not at all.
    [RelayCommand]
    private async Task CheckOutSelectedAsync(IList? selectedItems)
    {
        if (SelectedStudent is null)
        {
            StatusMessage = "Please select a student.";
            return;
        }

        var ids = selectedItems?.Cast<Equipment>().Select(e => e.Id).ToList() ?? new List<int>();
        var request = new CheckOutMultipleRequest(SelectedStudent.Id, ids, ExpectedReturnDate.DateTime);

        await RunAsync(async () =>
        {
            var result = await _api.CheckoutAsync(request);

            return result.Success ? result.Message : $"Could not check out: {result.Message}";
        });
    }

    private async Task RunAsync(Func<Task<string>> operation)
    {
        try
        {
            StatusMessage = await operation();
        }
        catch (ApiClientException ex)
        {
            StatusMessage = ex.Message;
        }

        await LoadAsync();
    }
}