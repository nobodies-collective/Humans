using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Humans.Base.Hosting;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Gdpr;

/// <summary>
/// Fills every table that can point at a person, one row per person column, straight from each section's EF model, so a
/// table added tomorrow is planted without anyone remembering this file.
/// </summary>
/// <remarks>
/// Writes through the contexts, not the sections' own verbs, because a section without a verb, or without a GDPR
/// contributor, is what it exists to catch. Start a second host afterwards: the first one's caches never saw the rows.
/// </remarks>
internal sealed partial class PersonRowPlanter(Guid subjectId)
{
    private static readonly Instant Past = Instant.FromUtc(2024, 3, 1, 12, 0);

    /// <summary>Columns where an arbitrary value would not survive being read back.</summary>
    private static readonly Dictionary<string, object> FixedValues = new(StringComparer.Ordinal)
    {
        ["users.PreferredLanguage"] = "en",
    };

    private readonly List<string> _labels = [];
    private int _filler;

    /// <summary>A person column holds a user id by name; one named <c>…ByUserId</c> only records who acted.</summary>
    private static bool IsPersonColumn(IProperty property) =>
        (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(Guid)
        && property.Name.EndsWith("UserId", StringComparison.Ordinal);

    private static bool RecordsActorOnly(IProperty property) =>
        property.Name.EndsWith("ByUserId", StringComparison.Ordinal);

    public async Task PlantAsync(IServiceProvider services)
    {
        foreach (var registration in services.GetServices<SectionDbContextRegistration>())
        {
            using var scope = services.CreateScope();
            var db = (DbContext)scope.ServiceProvider.GetRequiredService(registration.ContextType);
            foreach (var type in db.Model.GetEntityTypes().Where(t => !t.IsOwned() && t.GetTableName() is not null))
                Plant(db, type);
            await db.SaveChangesAsync();
        }
    }

    private void Plant(DbContext db, IEntityType type)
    {
        if (type.ClrType == typeof(User))
        {
            var subject = NewRow(db, type, Label("users"), person: null, id: subjectId);
            subject.Property(nameof(User.State)).CurrentValue = UserState.DeletePending;
            subject.Property(nameof(User.DeletionRequestedAt)).CurrentValue = Past;
            subject.Property(nameof(User.DeletionScheduledFor)).CurrentValue = Past;
        }

        foreach (var person in type.GetProperties().Where(IsPersonColumn))
        {
            // Text beside a "who acted" column is somebody else's record, so it carries no marker.
            var label = $"{type.GetTableName()}.{person.Name}";
            NewRow(db, type, RecordsActorOnly(person) ? null : Label(label), person);
        }

        foreach (var key in type.GetForeignKeys().Where(k => k.Properties.Count == 1 && k.PrincipalEntityType != type
                     && k.PrincipalEntityType.ClrType != typeof(User)))
        {
            foreach (var owner in key.PrincipalEntityType.GetProperties().Where(p => IsPersonColumn(p) && !RecordsActorOnly(p)))
            {
                var parent = NewRow(db, key.PrincipalEntityType, text: null, owner);
                var label = $"{type.GetTableName()} of {key.PrincipalEntityType.GetTableName()}.{owner.Name}";
                NewRow(db, type, Label(label), person: null, parents: new() { [key.Properties[0]] = PrimaryKey(parent) });
            }
        }
    }

    private string Label(string label)
    {
        _labels.Add(label);
        return string.Create(CultureInfo.InvariantCulture, $"zq{_labels.Count - 1}q");
    }

    private Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry NewRow(
        DbContext db, IEntityType type, string? text, IProperty? person, Guid? id = null,
        Dictionary<IProperty, object>? parents = null)
    {
        var entry = db.Entry(Activator.CreateInstance(type.ClrType, nonPublic: true)!);
        foreach (var property in type.GetProperties())
        {
            if (property == person)
                entry.Property(property).CurrentValue = subjectId;
            else if (id is not null && property.IsPrimaryKey())
                entry.Property(property).CurrentValue = id;
            else if (parents?.GetValueOrDefault(property) is { } parent)
                entry.Property(property).CurrentValue = parent;
            else if (property.GetContainingForeignKeys().FirstOrDefault() is { } key && key.PrincipalEntityType != type)
                entry.Property(property).CurrentValue = property.IsNullable
                    ? null
                    : PrimaryKey(NewRow(db, key.PrincipalEntityType, text: null, person: null));
            else if (property.ValueGenerated == ValueGenerated.Never || property.ClrType == typeof(Guid))
                entry.Property(property).CurrentValue = Value(type, property, text);
        }

        entry.State = EntityState.Added;
        return entry;
    }

    private static object PrimaryKey(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry) =>
        entry.Property(entry.Metadata.FindPrimaryKey()!.Properties[0]).CurrentValue!;

    private object? Value(IEntityType type, IProperty property, string? text)
    {
        if (FixedValues.GetValueOrDefault($"{type.GetTableName()}.{property.Name}") is { } fixedValue)
            return fixedValue;

        var words = text ?? string.Create(CultureInfo.InvariantCulture, $"n{_filler++}");
        var clr = property.ClrType;
        if (clr == typeof(string))
        {
            if (property.GetColumnType() is "jsonb")
                return JsonSerializer.Serialize(words);
            return property.GetMaxLength() is { } max && max < words.Length ? new string('x', max) : words;
        }

        if (clr == typeof(string[]))
            return new[] { words };
        if (clr.IsAssignableFrom(typeof(List<string>)) && clr != typeof(object))
            return new List<string> { words };
        if (clr.IsAssignableFrom(typeof(Dictionary<string, string>)) && clr != typeof(object))
            return new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = words };
        if (property.IsNullable)
            return null;
        if (clr == typeof(Guid))
            return Guid.NewGuid();
        if (clr == typeof(Instant))
            return Past;
        if (clr == typeof(LocalDate))
            return Past.InUtc().Date;
        if (clr.IsEnum)
            return Enum.GetValues(clr).GetValue(0);
        if (clr == typeof(int) || clr == typeof(long) || clr == typeof(short) || clr == typeof(decimal))
            return Convert.ChangeType(1, clr, CultureInfo.InvariantCulture);
        return clr.IsArray ? Array.CreateInstance(clr.GetElementType()!, 0) : Activator.CreateInstance(clr);
    }

    /// <summary>Everything in the database that still names the subject, by id or by planted text.</summary>
    public async Task<PersonTraces> FindTracesAsync(System.Data.Common.DbConnection connection)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        var texts = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var table in await ReadAsync(connection,
                     "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'"))
        {
            foreach (var row in await ReadAsync(connection, $"SELECT to_jsonb(t)::text FROM \"{table}\" t"))
            {
                using var json = JsonDocument.Parse(row);
                foreach (var column in json.RootElement.EnumerateObject())
                {
                    var value = column.Value.GetRawText();
                    if (value.Contains(subjectId.ToString(), StringComparison.OrdinalIgnoreCase))
                        ids.Add($"{table}.{column.Name}");
                    foreach (Match marker in MarkerPattern().Matches(value))
                    {
                        var label = _labels[int.Parse(marker.Groups["n"].Value, CultureInfo.InvariantCulture)];
                        if (!texts.TryGetValue(label, out var columns))
                            texts[label] = columns = new SortedSet<string>(StringComparer.Ordinal);
                        columns.Add(column.Name);
                    }
                }
            }
        }

        return new PersonTraces(ids, [.. texts.Select(t => $"{t.Key}: {string.Join(", ", t.Value)}")]);
    }

    private static async Task<List<string>> ReadAsync(System.Data.Common.DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        var values = new List<string>();
        while (await reader.ReadAsync())
            values.Add(reader.GetString(0));
        return values;
    }

    [GeneratedRegex("zq(?<n>[0-9]+)q", RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex MarkerPattern();
}

/// <summary>What a database still holds about one person.</summary>
/// <param name="Ids">Columns still holding the person's id, as <c>table.column</c>.</param>
/// <param name="Texts">Planted text still there: which row it was planted in, then the columns that kept it.</param>
internal sealed record PersonTraces(IReadOnlyCollection<string> Ids, IReadOnlyCollection<string> Texts);
