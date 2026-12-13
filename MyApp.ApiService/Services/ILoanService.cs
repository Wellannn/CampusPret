using CampusPret.Contracts;

namespace CampusPret.ApiService.Services;

public interface ILoanService
{
    Task<IReadOnlyList<LoanResponse>> GetForUserAsync(string subject, CancellationToken ct);
    Task<IReadOnlyList<LoanResponse>> GetAllAsync(CancellationToken ct);
    Task<CreateLoanResult> CreateAsync(
        CreateLoanRequest request,
        string subject,
        string displayName,
        string email,
        CancellationToken ct
    );
    Task<UpdateLoanResult> UpdateStatusAsync(int id, LoanStatus status, CancellationToken ct);
}

public sealed record CreateLoanResult(LoanResponse? Loan, bool EquipmentNotFound, bool Conflict);

public sealed record UpdateLoanResult(LoanResponse? Loan, bool NotFound, bool Conflict);
