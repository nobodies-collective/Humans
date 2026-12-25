using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Budget.Contracts;
using Humans.Budget.Data;
using Humans.Budget.Domain;
using NodaTime;

namespace Humans.Budget.Services.Demo;

/// <summary>
/// The demo story's writes: the ones Budget's pages make, for the admin who started the demo, because its job has
/// nobody signed in. They take the actor and check no permission: only the demo story uses this, and Production never
/// registers it.
/// </summary>
internal sealed class BudgetSeeding(IBudgetRepository repository, IAuditLogService auditLog, IClock clock) : IApplicationService
{
    public Task<IReadOnlyList<BudgetYear>> GetYearsAsync(CancellationToken ct) =>
        repository.GetAllYearsAsync(includeArchived: true, ct);

    public async Task<BudgetYear> GetYearAsync(Guid yearId, CancellationToken ct) =>
        await repository.GetYearByIdAsync(yearId, ct)
        ?? throw new InvalidOperationException($"Demo budget year {yearId} is missing.");

    /// <summary>A Draft year with a Departments category for each team, and the Ticketing group.</summary>
    public async Task AddYearAsync(
        Guid yearId, BudgetYearEvent yearEvent, IReadOnlyList<BudgetableTeamRef> teams, Guid actorUserId, CancellationToken ct)
    {
        if (await repository.GetYearByIdAsync(yearId, ct) is not null) return;
        await SaveAsync(actorUserId, async (changes, now) =>
        {
            await repository.CreateYearWithScaffoldAsync(new BudgetYearDraft(yearId, yearEvent, teams, now), changes, ct);
            return true;
        });
    }

    public async Task<BudgetGroup> EnsureGroupAsync(
        BudgetYear year, string name, bool isRestricted, Guid actorUserId, CancellationToken ct) =>
        year.Groups.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.Ordinal))
        ?? await SaveAsync(actorUserId, (changes, now) =>
            repository.CreateGroupAsync(year.Id, name, isRestricted, changes, now, ct));

    /// <summary>Allocates the amount to the group's category of that name, made when missing, and adds the lines it lacks.</summary>
    public async Task PlanCategoryAsync(
        BudgetGroup group, string name, decimal allocated, ExpenditureType type, IReadOnlyList<BudgetLineItemDraft> lines,
        Guid actorUserId, CancellationToken ct)
    {
        var category = group.Categories.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.Ordinal))
            ?? await SaveAsync(actorUserId, (changes, now) =>
                repository.CreateCategoryAsync(group.Id, name, allocated, type, teamId: null, changes, now, ct));
        if (category.AllocatedAmount != allocated || category.ExpenditureType != type)
            await SaveAsync(actorUserId, (changes, now) =>
                repository.UpdateCategoryAsync(category.Id, name, allocated, type, changes, now, ct));

        foreach (var line in lines.Where(l => category.LineItems.All(have => !string.Equals(have.Description, l.Description, StringComparison.Ordinal))))
            await SaveAsync(actorUserId, async (changes, now) =>
            {
                await repository.CreateLineItemAsync(
                    line with { BudgetCategoryId = category.Id, ResponsibleTeamId = category.TeamId }, changes, now, ct);
                return true;
            });
    }

    /// <summary>Saves the figures and writes the weeks of expected sales, as the projection form does.</summary>
    public Task ProjectSalesAsync(TicketingProjectionUpdate projection, Guid actorUserId, CancellationToken ct) =>
        SaveAsync(actorUserId, (changes, now) =>
            repository.UpdateTicketingProjectionAsync(projection, changes, now, ct, now.InUtc().Date));

    public Task SetStatusAsync(Guid yearId, BudgetYearStatus status, Guid actorUserId, CancellationToken ct) =>
        SaveAsync(actorUserId, (changes, now) => repository.UpdateYearStatusAsync(yearId, status, changes, now, ct));

    public Task ArchiveAsync(Guid yearId, string name, Guid actorUserId, CancellationToken ct) =>
        SaveAsync(actorUserId, (changes, now) => repository.ArchiveYearAsync(yearId, name, changes, now, ct));

    private async Task<T> SaveAsync<T>(Guid actorUserId, Func<List<BudgetAuditEntry>, Instant, Task<T>> save)
    {
        var changes = new List<BudgetAuditEntry>();
        var result = await save(changes, clock.GetCurrentInstant());
        if (result is BudgetYearMutationResult { Refusal: { } refusal })
            throw new InvalidOperationException($"Demo budget year refused: {refusal}");
        foreach (var change in changes)
            await auditLog.LogAsync(BudgetAuditActions.BudgetChanged, change.EntityType, change.EntityId,
                $"Demo: {change.Description}", actorUserId, change.BudgetYearId, nameof(BudgetYear));
        return result;
    }
}
