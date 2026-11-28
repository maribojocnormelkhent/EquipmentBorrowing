using System;
using System.ComponentModel.DataAnnotations;

namespace EquipmentBorrowing.Contracts;

public record StudentDto(int Id, string StudentNumber, string FullName, string? Contact, bool IsEligible);
public record EquipmentDto(int Id, string EquipmentCode, string Name, string? Description, bool IsAvailable);
public record BorrowingDto(int Id, int StudentId, int EquipmentId, DateOnly BorrowedDate,
    DateOnly ExpectedReturnDate, DateOnly? ReturnedDate, string Status,
    string? StudentNumber = null, string? StudentName = null,
    string? EquipmentCode = null, string? EquipmentName = null);
public record StudentInput([property: Required] string StudentNumber, [property: Required] string FullName, string? Contact);
public record EquipmentInput([property: Required] string EquipmentCode, [property: Required] string Name, string? Description);
public record EligibilityInput([property: System.Text.Json.Serialization.JsonRequired] bool IsEligible);
public record CheckoutInput(int StudentId, int EquipmentId, DateOnly ExpectedReturnDate);
public record BatchInput(int StudentId, int[] EquipmentIds, DateOnly ExpectedReturnDate);
public record BatchDto(BorrowingDto[] Borrowings);
public record ReturnInput;
public record ApiError(string Code, string Message);
