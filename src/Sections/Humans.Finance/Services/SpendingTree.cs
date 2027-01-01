using System.Globalization;
using Humans.Budget.Contracts;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Holded.Contracts;
using Humans.Store.Contracts;
using NodaTime;

namespace Humans.Finance.Services;

/// <summary>The reads behind /Finance/Spending. A null list is a source that could not be read;
/// <paramref name="BudgetYears"/> are the active year and every year the category map reaches, active first.</summary>
internal sealed record SpendingSources(
    IReadOnlyList<HoldedLedgerLineInfo>? Ledger,
    IReadOnlyList<HoldedChartAccountInfo> Chart,
    IReadOnlyList<BudgetYearDetail> BudgetYears,
    IReadOnlyList<HoldedCategoryMap> Map,
    IReadOnlyList<HoldedManagedAccount> Managed,
    IReadOnlyList<AttributedDoc>? Docs,
    IReadOnlyList<AccountingOrderLineDto>? StoreLines,
    IReadOnlyList<PleoSpendRow>? CardReady);

/// <summary>
/// Pure. One row per expense account that moved in the year, is mapped to the year's budget, or carries a purchase,
/// Store take or card spend of the year, nested by the " / " path in its Holded name.
/// </summary>
internal static class SpendingTree
{
    private const string PathSeparator = " / ";
    private const string Other = "Other";
    // BudgetRepository's department group name: all that places a team whose category cannot be read.
    private const string Departments = "Departments";

    private sealed class Leaf(string id, string[] path, int? account)
    {
        public string Id { get; } = id;
        public string[] Path { get; } = path;
        public int? Account { get; } = account;
        public decimal? Budget;
        public decimal Actual;
        public decimal Store;
        public decimal Committed;
        public decimal Ledger;
        public int CardEntries;
        public List<SpendingLine> Lines { get; } = [];
        public List<Guid> Categories { get; } = [];
        public HashSet<Guid> Orders { get; } = [];
        public SortedSet<string> Products { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static SpendingVm Build(SpendingSources s, int year, int currentYear, DateTimeZone zone)
    {
        var chart = s.Chart.ToDictionary(a => a.Number, a => a.Name);
        var leaves = new Dictionary<string, Leaf>(StringComparer.Ordinal);

        Leaf Named(string id, int? account, params string[] path)
        {
            if (!leaves.TryGetValue(id, out var leaf)) leaves[id] = leaf = new Leaf(id, path, account);
            return leaf;
        }

        Leaf Account(int number) => Named(
            string.Create(CultureInfo.InvariantCulture, $"account-{number}"), number,
            PathOf(chart.GetValueOrDefault(number), number));

        var activity = StatementLedger.Activity(s.Ledger ?? [], zone)
            .Where(l => IsExpense(l.AccountNum))
            .Select(l => (Line: l, Date: l.Date.InZone(zone).Date))
            .ToList();
        foreach (var (line, date) in activity.Where(a => a.Date.Year == year).OrderBy(a => a.Date).ThenBy(a => a.Line.EntryNumber))
        {
            var leaf = Account(line.AccountNum);
            var amount = line.Credit - line.Debit;
            leaf.Ledger += amount;
            leaf.Lines.Add(new SpendingLine(date, line.EntryNumber, Readable(line.Description, date), amount));
        }

        var accountByCategory = s.Map.GroupBy(m => m.BudgetCategoryId)
            .ToDictionary(g => g.Key, g => g.First().HoldedAccountNumber);
        var budget = s.BudgetYears.FirstOrDefault(b =>
            string.Equals(b.Year, year.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        var otherYears = OtherYears(s, budget, accountByCategory);

        Leaf CategoryLeaf(BudgetGroupDetail group, BudgetCategoryDetail category) =>
            accountByCategory.TryGetValue(category.Id, out var number)
                ? Account(number)
                : Named($"category-{category.Id:N}", null, group.Name, category.Name);

        void Allocate(Leaf leaf, BudgetCategoryDetail category)
        {
            if (leaf.Categories.Contains(category.Id)) return;
            leaf.Categories.Add(category.Id);
            leaf.Budget = (leaf.Budget ?? 0m) + category.AllocatedAmount;
        }

        foreach (var group in budget?.Groups ?? [])
        {
            foreach (var category in group.Categories)
            {
                // Income categories get expense accounts too, and are not spending.
                if (category.AllocatedAmount < 0m
                    || category.AllocatedAmount == 0m
                    && accountByCategory.TryGetValue(category.Id, out var number) && IsExpense(number))
                    Allocate(CategoryLeaf(group, category), category);
            }
        }

        var managed = s.Managed.ToDictionary(m => m.HoldedAccountId, m => m.HoldedAccountNumber, StringComparer.Ordinal);
        foreach (var (doc, match) in s.Docs ?? [])
        {
            if (!doc.IsApproved || doc.Date.Year != year) continue;
            int number = 0;
            if (match.CategoryId is { } category)
            {
                if (!accountByCategory.TryGetValue(category, out number)) continue;
            }
            else if (!match.IsManaged || !managed.TryGetValue(doc.BookedAccountId!, out number))
            {
                continue;
            }
            Account(number).Actual -= doc.Total;
        }

        foreach (var ready in s.CardReady ?? [])
        {
            if (ready.Date.Year != year || ready.Account is not { } number) continue;
            var leaf = Account(number);
            leaf.Committed += ready.Amount;
            leaf.CardEntries++;
        }

        var departments = (budget?.Groups ?? [])
            .Where(g => g.IsDepartmentGroup)
            .SelectMany(g => g.Categories.Where(c => c.TeamId is not null).Select(c => (Group: g, Category: c)))
            .GroupBy(x => x.Category.TeamId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        Leaf Buyer(Guid team, string name)
        {
            if (departments.TryGetValue(team, out var own))
            {
                var leaf = CategoryLeaf(own.Group, own.Category);
                Allocate(leaf, own.Category);
                return leaf;
            }
            bool Theirs(string[] path) => path.Length == 2
                && string.Equals(path[0], Departments, StringComparison.OrdinalIgnoreCase)
                && string.Equals(path[1], name, StringComparison.OrdinalIgnoreCase);

            var rows = leaves.Values.Where(l => Theirs(l.Path)).ToList();
            if (rows.Count == 1) return rows[0];
            // No row yet: the account may simply not have moved.
            var accounts = s.Chart
                .Where(a => !a.Archived && IsExpense(a.Number) && Theirs(PathOf(a.Name, a.Number)))
                .ToList();
            return rows.Count == 0 && accounts.Count == 1
                ? Account(accounts[0].Number)
                : Named($"team-{team:N}", null, Departments, name);
        }

        foreach (var line in (s.StoreLines ?? []).Where(l => l.TeamId is not null))
        {
            var seller = line.HoldedTransferAccountNum is { } transfer
                ? Account(transfer)
                : Named($"product-{line.ProductId:N}", null, Other, line.ProductName);
            foreach (var (leaf, amount) in new[]
                     { (Buyer(line.TeamId!.Value, line.CounterpartyLabel), -line.LineNet), (seller, line.LineNet) })
            {
                leaf.Store += amount;
                leaf.Orders.Add(line.OrderId);
                leaf.Products.Add(line.ProductName);
            }
        }

        var read = (Ledger: s.Ledger is not null, Actual: s.Docs is not null, Store: s.StoreLines is not null,
            Committed: s.CardReady is not null);

        var tree = BuildRows(leaves.Values, read, otherYears);
        var total = Sum(tree) with
        {
            Actual = read.Actual ? tree.Sum(r => r.Figures.Actual) : null,
            Store = read.Store ? tree.Sum(r => r.Figures.Store) : null,
            Committed = read.Committed ? tree.Sum(r => r.Figures.Committed) : null,
            Ledger = read.Ledger ? tree.Sum(r => r.Figures.Ledger) : null,
        };

        // A budget year can be in force before anything is posted in it.
        var budgeted = s.BudgetYears.Where(b => b.Status != BudgetYearStatus.Draft)
            .Select(b => int.TryParse(b.Year, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (int?)null)
            .OfType<int>();

        return new SpendingVm(
            year,
            [.. activity.Select(a => a.Date.Year).Concat(budgeted).Append(year).Append(currentYear).Distinct().OrderDescending()],
            budget?.Id,
            tree,
            total,
            tree.Sum(r => r.OverBudget),
            read.Ledger,
            read.Actual,
            read.Store,
            read.Committed,
            s.Docs?.Count(d => d.IsUnmatched));
    }

    private static IReadOnlyList<SpendingRow> BuildRows(
        IEnumerable<Leaf> leaves,
        (bool Ledger, bool Actual, bool Store, bool Committed) read,
        IReadOnlyDictionary<int, string> otherYears)
    {
        return Nest(leaves, 0, "group");

        SpendingRow Row(Leaf l)
        {
            var left = l.Budget is { } allocated && read is { Actual: true, Store: true, Committed: true }
                ? l.Actual + l.Store + l.Committed - allocated
                : (decimal?)null;
            var figures = new SpendingFigures(
                l.Budget,
                read.Actual ? l.Actual : null,
                read.Store ? l.Store : null,
                read.Committed ? l.Committed : null,
                left,
                read.Ledger ? l.Ledger : null);
            var otherYear = l.Budget is null && l.Account is { } number ? otherYears.GetValueOrDefault(number) : null;
            return new SpendingRow(l.Id, l.Path[^1], l.Account, figures, [], l.Lines, l.Categories, l.Orders.Count,
                [.. l.Products], l.CardEntries, 1, left < 0m ? 1 : 0, otherYear);
        }

        List<SpendingRow> Nest(IEnumerable<Leaf> under, int depth, string prefix)
        {
            var rows = new List<SpendingRow>();
            foreach (var group in under.GroupBy(l => l.Path.Length > depth + 1 ? l.Path[depth] : null, StringComparer.OrdinalIgnoreCase))
            {
                if (group.Key is null)
                {
                    rows.AddRange(group.Select(Row));
                    continue;
                }
                var id = prefix + "-" + Slug(group.Key);
                var children = Nest(group, depth + 1, id);
                rows.Add(new SpendingRow(id, group.Key, null, Sum(children), children, [], [], 0, [], 0,
                    children.Sum(c => c.Leaves), children.Sum(c => c.OverBudget), null));
            }
            return [.. rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Account)];
        }
    }

    /// <summary>For each account only another year's budget maps to: that year, the latest if several.</summary>
    private static Dictionary<int, string> OtherYears(
        SpendingSources s, BudgetYearDetail? selected, Dictionary<Guid, int> accountByCategory)
    {
        IEnumerable<int> Accounts(BudgetYearDetail b) => b.Groups.SelectMany(g => g.Categories)
            .Where(c => accountByCategory.ContainsKey(c.Id))
            .Select(c => accountByCategory[c.Id]);

        var own = selected is null ? [] : Accounts(selected).ToHashSet();
        return s.BudgetYears.Where(b => b != selected)
            .SelectMany(b => Accounts(b).Select(number => (Number: number, b.Year)))
            .Where(a => !own.Contains(a.Number))
            .GroupBy(a => a.Number)
            .ToDictionary(g => g.Key, g => g.Max(a => a.Year)!);
    }

    /// <summary>A column nothing in it has a value for stays empty rather than becoming zero.</summary>
    private static SpendingFigures Sum(IReadOnlyList<SpendingRow> rows)
    {
        decimal? Of(Func<SpendingFigures, decimal?> measure)
        {
            var values = rows.Select(r => measure(r.Figures)).OfType<decimal>().ToList();
            return values.Count == 0 ? null : values.Sum();
        }

        return new SpendingFigures(Of(f => f.Budget), Of(f => f.Actual), Of(f => f.Store), Of(f => f.Committed),
            Of(f => f.Left), Of(f => f.Ledger));
    }

    /// <summary>Store keys its transfer lines with ids, and Holded ends a purchase's text with the date already shown;
    /// neither is for a reader.</summary>
    private static string? Readable(string? description, LocalDate date)
    {
        if (description is null) return null;
        if (description.StartsWith("Store transfer ", StringComparison.Ordinal)
            && description.IndexOf(": ", StringComparison.Ordinal) is var colon and >= 0)
            return "Store transfer" + description[colon..];
        var repeated = string.Create(CultureInfo.InvariantCulture, $", {date:dd/MM/yyyy}");
        return description.EndsWith(repeated, StringComparison.Ordinal) ? description[..^repeated.Length] : description;
    }

    private static bool IsExpense(int account) => account is >= 60000000 and < 70000000;

    private static string[] PathOf(string? name, int number)
    {
        // Lines can outlive their account in the chart.
        if (name is null) return [Other, "No longer in Holded"];
        var parts = name.Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => [Other, number.ToString(CultureInfo.InvariantCulture)],
            1 => [Other, parts[0]],
            _ => parts,
        };
    }

    /// <summary>For a row id in a URL and in HTML. Punctuation is spelled out, so sibling names that differ only in it
    /// get different ids.</summary>
    private static string Slug(string name) =>
        string.Concat(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c)
            ? c.ToString()
            : string.Create(CultureInfo.InvariantCulture, $"_{(int)c:x}_")));
}
