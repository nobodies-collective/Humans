using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Camps.Data.Configurations;

internal sealed class CampRoleDefinitionConfiguration : IEntityTypeConfiguration<CampRoleDefinition>
{
    public void Configure(EntityTypeBuilder<CampRoleDefinition> builder)
    {
        builder.ToTable("camp_role_definitions");

        builder.Property(d => d.Name).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(2000);
        builder.Property(d => d.Slug).HasMaxLength(60).IsRequired();

        // "30:1,100:2" = from 30 people 1 place, from 100 people 2.
        builder.Property(d => d.SizeSteps)
            .HasMaxLength(200)
            .HasConversion(
                v => string.Join(',', v!.Select(s => s.FromPeople.ToString(CultureInfo.InvariantCulture) + ":" + s.Places.ToString(CultureInfo.InvariantCulture))),
                v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(ParseStep).ToList(),
                new ValueComparer<List<CampRoleSizeStep>?>(
                    (a, b) => ReferenceEquals(a, b) || (a != null && b != null && a.SequenceEqual(b)),
                    v => v == null ? 0 : v.Aggregate(0, HashCode.Combine),
                    v => v == null ? null : v.ToList()));

        builder.HasIndex(d => d.Name)
            .IsUnique()
            .HasDatabaseName("IX_camp_role_definitions_name_unique");

        // Slug uniqueness is enforced in C# (DefinitionSlugExistsAsync). Empty
        // slug ("") is a valid state — admin-controlled, set via the role-edit
        // form when the role needs a Google Group. Multiple rows with empty
        // Slug coexist; that's why the DB-level unique index isn't applied.

        builder.HasIndex(d => d.SortOrder);

        // No DB default: one equal to the CLR default (None = 0) gives EF no sentinel and it warns at every startup.
        // Every insert goes through EF, which always supplies the value.
        builder.Property(d => d.SpecialRole)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Ignore(d => d.IsActive);
    }

    private static CampRoleSizeStep ParseStep(string step)
    {
        var parts = step.Split(':');
        return new(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
    }
}
