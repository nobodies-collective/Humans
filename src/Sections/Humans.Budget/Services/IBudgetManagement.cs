using Humans.Budget.Data;
using Humans.Budget.Contracts;
using NodaTime;

namespace Humans.Budget.Services;

/// <summary>An interface so tests can substitute it.</summary>
internal interface IBudgetManagement : IBudgetService
{
    Task<IReadOnlyList<BudgetYearSummarySnapshot>> GetAllYearsAsync(bool includeArchived = false, CancellationToken ct = default);
    Task<BudgetSaveResult<BudgetYearDetail>> CreateYearAsync(Guid eventSettingsId);
    Task<BudgetSaveResult> UpdateYearStatusAsync(Guid yearId, BudgetYearStatus status);
    Task<BudgetSaveResult> UpdateYearAsync(Guid yearId, Guid eventSettingsId);
    Task<BudgetSaveResult> ArchiveYearAsync(Guid yearId);

    Task<int> SyncDepartmentsAsync(Guid budgetYearId);
    Task<EnsureTicketingGroupResult> EnsureTicketingGroupAsync(Guid budgetYearId);

    Task<TicketingProjectionSaveResult> UpdateTicketingProjectionAsync(Guid budgetGroupId, LocalDate? startDate, LocalDate? eventDate,
        int initialSalesCount, decimal dailySalesRate, decimal averageTicketPrice, int vatRate,
        decimal stripeFeePercent, decimal stripeFeeFixed, decimal platformFeePercent,
        CancellationToken ct = default);

    /// <summary>
    /// Upserts the completed weeks' revenue and fee rows, refreshes the learned projection parameters from them, and
    /// re-materializes projected weeks. Returns line items created or updated. Finance Admin, or the nightly job,
    /// audited as automation.
    /// </summary>
    Task<int> SyncTicketingActualsAsync(
        Guid budgetYearId,
        IReadOnlyList<TicketingWeeklyActualsInput> weeklyActuals,
        CancellationToken ct = default);

    /// <summary>Remaining ticket count from the same weekly policy as materialized projections.</summary>
    Task<int> GetProjectedRemainingTicketsAsync(
        Guid budgetGroupId, CancellationToken ct = default);

    /// <summary>Through completed weeks, from the revenue line items' notes.</summary>
    int GetActualTicketsSold(BudgetGroupDetail ticketingGroup);

    Task<BudgetSaveResult<BudgetGroupDetail>> CreateGroupAsync(Guid budgetYearId, string name, bool isRestricted);
    Task<BudgetSaveResult> UpdateGroupAsync(Guid groupId, string name, int sortOrder, bool isRestricted);
    Task<BudgetSaveResult> DeleteGroupAsync(Guid groupId);

    Task<BudgetSaveResult<BudgetCategoryDetail>> CreateCategoryAsync(Guid budgetGroupId, string name, decimal allocatedAmount, ExpenditureType expenditureType);
    Task<BudgetSaveResult> UpdateCategoryAsync(Guid categoryId, string name, decimal allocatedAmount, ExpenditureType expenditureType);
    Task<BudgetSaveResult> DeleteCategoryAsync(Guid categoryId);

    Task<IReadOnlyDictionary<Guid, (bool CanView, bool CanEdit)>> GetCategoryAccessAsync(
        BudgetYearDetail year, CancellationToken ct = default);

    /// <summary>The caller may open the category's page.</summary>
    Task<bool> CanViewCategoryAsync(BudgetCategorySnapshot category, CancellationToken ct = default);

    /// <summary>The caller may edit the category's line items.</summary>
    Task<bool> CanEditCategoryAsync(BudgetCategorySnapshot category, CancellationToken ct = default);

    Task<Guid?> GetLineItemCategoryIdAsync(Guid id, CancellationToken ct = default);
    Task<BudgetSaveResult> CreateLineItemAsync(Guid budgetCategoryId, string description, decimal amount, Guid? responsibleTeamId, string? notes, LocalDate? expectedDate, int vatRate);
    Task<BudgetSaveResult> UpdateLineItemAsync(Guid lineItemId, string description, decimal amount, Guid? responsibleTeamId, string? notes, LocalDate? expectedDate, int vatRate);
    Task<BudgetSaveResult> DeleteLineItemAsync(Guid lineItemId);

    BudgetSummaryResult ComputeBudgetSummaryWithAvailable(IReadOnlyList<BudgetGroupDetail> groups);
}
