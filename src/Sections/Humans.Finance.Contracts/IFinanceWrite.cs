using Humans.Base.Attributes;
using Humans.Base.Interfaces;

namespace Humans.Finance.Contracts;

/// <summary>Finance's cross-section writes: member payment details, expense-account resolution for workgroups and
/// the member's Holded contact for expense payouts.</summary>
public interface IFinanceWrite : IApplicationService
{
    /// <summary>Normalizes, or clears on a blank <paramref name="iban"/>. The caller validates the format and writes
    /// the audit entry, since only it knows on whose behalf. Returns false when no such user exists.</summary>
    Task<bool> SetIbanAsync(Guid userId, string? iban, CancellationToken ct = default);

    /// <summary>For a caller with no budget category: an explicit <paramref name="existingAccountNum"/> is verified
    /// against the live chart; else an account whose normalized name equals <paramref name="name"/>; else a new one at
    /// the next free number of the <c>62900100</c> block. Non-budget accounts go into Finance's managed registry so the
    /// doc sync attributes their docs. Throws <see cref="InvalidOperationException"/> when the explicit number is not
    /// in Holded.</summary>
    [ExternalWrite]
    Task<ExpenseAccountRef> CreateOrLinkExpenseAccountAsync(
        string name, int? existingAccountNum, CancellationToken ct = default);

    /// <summary>Only affects the pickers; the account is never touched in Holded. No-op for an account Finance does not
    /// manage.</summary>
    Task SetExpenseAccountActiveAsync(int accountNum, bool isActive, CancellationToken ct = default);

    /// <summary>The id of the Holded contact on the member's account. A member with none yet is linked to the contact in
    /// Holded with their name and IBAN, else to a new one. <paramref name="jobName"/> is the audit actor.</summary>
    [ExternalWrite]
    Task<string> EnsureCreditorContactAsync(
        Guid userId, string legalName, string? burnerName, string? iban, string jobName, CancellationToken ct = default);

    /// <summary>The member's account number. Holded numbers a new contact with its first document, so a push calls this
    /// after it: the first number is saved and never changed. Null while there is none.</summary>
    Task<int?> SaveCreditorAccountNumAsync(Guid userId, string jobName, CancellationToken ct = default);
}
