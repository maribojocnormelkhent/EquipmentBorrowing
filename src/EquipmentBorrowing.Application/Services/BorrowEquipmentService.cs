using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Domain;
using EquipmentBorrowing.Application.Exceptions;

namespace EquipmentBorrowing.Application.Services;

public class BorrowEquipmentService
{
    private const int MaxActiveBorrowingsPerStudent = 3;

    private readonly IStudentRepository _studentRepository;
    private readonly IEquipmentRepository _equipmentRepository;
    private readonly IBorrowingRepository _borrowingRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    public BorrowEquipmentService(
        IStudentRepository studentRepository,
        IEquipmentRepository equipmentRepository,
        IBorrowingRepository borrowingRepository,
        IUnitOfWork unitOfWork, TimeProvider? clock = null)
    {
        _studentRepository = studentRepository;
        _equipmentRepository = equipmentRepository;
        _borrowingRepository = borrowingRepository;
        _unitOfWork = unitOfWork;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<BorrowEquipmentResult> ExecuteAsync(
    BorrowEquipmentRequest request,
    CancellationToken cancellationToken = default)
    {
        try
        {
            return await _unitOfWork.ExecuteInTransactionAsync(
                token => ExecuteCoreAsync(request, token), cancellationToken);
        }
        catch (DuplicateValueException)
        {
            return BorrowEquipmentResult.Fail(
                "This item was just borrowed by another operation. Nothing was saved. Reload and try again.");
        }
    }

    private async Task<BorrowEquipmentResult> ExecuteCoreAsync(
        BorrowEquipmentRequest request,
        CancellationToken cancellationToken)
    {
        var student = await _studentRepository.GetByIdAsync(request.StudentId, cancellationToken);
        if (student is null)
            return BorrowEquipmentResult.Fail($"Student {request.StudentId} does not exist.");

        if (!student.IsAllowedToBorrow)
            return BorrowEquipmentResult.Fail($"Student '{student.Name}' is not currently allowed to borrow equipment.");

        var equipment = await _equipmentRepository.GetByIdAsync(request.EquipmentId, cancellationToken);
        if (equipment is null)
            return BorrowEquipmentResult.Fail($"Equipment {request.EquipmentId} does not exist.");

        if (!equipment.IsAvailable)
            return BorrowEquipmentResult.Fail($"Equipment '{equipment.Name}' is not currently available.");

        // Dates are local calendar dates (BR-11): checkout is today.
        var checkoutDate = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        var expectedReturnDate = DateOnly.FromDateTime(request.ExpectedReturnDate);
        if (expectedReturnDate <= checkoutDate)
            return BorrowEquipmentResult.Fail("The expected return date must be later than the checkout date (today).");

        var activeCount = await _borrowingRepository.GetActiveBorrowingCountForStudentAsync(
            request.StudentId, cancellationToken);

        if (activeCount >= MaxActiveBorrowingsPerStudent)
            return BorrowEquipmentResult.Fail(
                $"Student '{student.Name}' has reached the maximum of {MaxActiveBorrowingsPerStudent} active borrowings.");

        var borrowing = new Borrowing(
            id: 0,
            studentId: request.StudentId,
            equipmentId: request.EquipmentId,
            dateBorrowed: checkoutDate,
            expectedReturnDate: expectedReturnDate);

        equipment.MarkBorrowed();

        await _equipmentRepository.UpdateAsync(equipment, cancellationToken);
        await _borrowingRepository.AddAsync(borrowing, cancellationToken);

        return BorrowEquipmentResult.Ok(borrowing);
    }
}
