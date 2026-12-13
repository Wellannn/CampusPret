using CampusPret.Contracts;
using CampusPret.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusPret.ApiService.Services;

public sealed class LoanService(CampusPretDbContext db, IInventoryNotifier inventoryNotifier)
    : ILoanService
{
    public async Task<IReadOnlyList<LoanResponse>> GetForUserAsync(
        string subject,
        CancellationToken ct
    )
    {
        var records = await GetLoans(
                db.Loans.AsNoTracking().Where(loan => loan.BorrowerSubject == subject)
            )
            .ToListAsync(ct);
        return records.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<LoanResponse>> GetAllAsync(CancellationToken ct)
    {
        var records = await GetLoans(db.Loans.AsNoTracking()).ToListAsync(ct);
        return records.Select(ToResponse).ToList();
    }

    public async Task<CreateLoanResult> CreateAsync(
        CreateLoanRequest request,
        string subject,
        string displayName,
        string email,
        CancellationToken ct
    )
    {
        var equipmentExists = await db.Equipment.AnyAsync(
            item => item.Id == request.EquipmentId,
            ct
        );
        if (!equipmentExists)
            return new CreateLoanResult(null, EquipmentNotFound: true, Conflict: false);

        var overlaps = await db.Loans.AnyAsync(
            loan =>
                loan.EquipmentId == request.EquipmentId
                && loan.Status != nameof(LoanStatus.Declined)
                && loan.Status != nameof(LoanStatus.Returned)
                && loan.StartsAt < request.EndsAt
                && loan.EndsAt > request.StartsAt,
            ct
        );
        if (overlaps)
            return new CreateLoanResult(null, EquipmentNotFound: false, Conflict: true);

        var user = await db.Users.SingleOrDefaultAsync(profile => profile.Subject == subject, ct);
        if (user is null)
        {
            user = new UserProfile
            {
                Subject = subject,
                DisplayName = displayName,
                Email = email,
            };
            db.Users.Add(user);
        }
        else
        {
            user.DisplayName = displayName;
            user.Email = email;
        }

        var loan = new Loan
        {
            EquipmentId = request.EquipmentId,
            BorrowerSubject = subject,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            Status = nameof(LoanStatus.Pending),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);

        var record = await GetLoans(db.Loans.AsNoTracking().Where(item => item.Id == loan.Id))
            .SingleAsync(ct);
        return new CreateLoanResult(ToResponse(record), EquipmentNotFound: false, Conflict: false);
    }

    public async Task<UpdateLoanResult> UpdateStatusAsync(
        int id,
        LoanStatus status,
        CancellationToken ct
    )
    {
        var loan = await db.Loans.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (loan is null)
            return new UpdateLoanResult(null, NotFound: true, Conflict: false);

        var allowed = (loan.Status, status) switch
        {
            (nameof(LoanStatus.Pending), LoanStatus.Approved or LoanStatus.Declined) => true,
            (nameof(LoanStatus.Approved), LoanStatus.Returned) => true,
            _ => false,
        };
        if (!allowed)
            return new UpdateLoanResult(null, NotFound: false, Conflict: true);

        loan.Status = status.ToString();
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);

        var record = await GetLoans(db.Loans.AsNoTracking().Where(item => item.Id == id))
            .SingleAsync(ct);
        return new UpdateLoanResult(ToResponse(record), NotFound: false, Conflict: false);
    }

    private static IQueryable<LoanRecord> GetLoans(IQueryable<Loan> query) =>
        query
            .OrderByDescending(loan => loan.CreatedAt)
            .Select(loan => new LoanRecord(
                loan.Id,
                loan.EquipmentId,
                loan.Equipment.Name,
                loan.Borrower.DisplayName,
                loan.StartsAt,
                loan.EndsAt,
                loan.Status
            ));

    private static LoanResponse ToResponse(LoanRecord record) =>
        new(
            record.Id,
            record.EquipmentId,
            record.EquipmentName,
            record.Borrower,
            record.StartsAt,
            record.EndsAt,
            Enum.Parse<LoanStatus>(record.Status)
        );

    private sealed record LoanRecord(
        int Id,
        int EquipmentId,
        string EquipmentName,
        string Borrower,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        string Status
    );
}
