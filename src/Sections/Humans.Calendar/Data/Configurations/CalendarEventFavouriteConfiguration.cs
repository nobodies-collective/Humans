using Humans.Calendar.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Calendar.Data.Configurations;

internal sealed class CalendarEventFavouriteConfiguration : IEntityTypeConfiguration<CalendarEventFavourite>
{
    public void Configure(EntityTypeBuilder<CalendarEventFavourite> b)
    {
        b.ToTable("calendar_event_favourites");
        b.HasKey(f => new { f.UserId, f.EventId });

        b.HasOne(f => f.Event)
         .WithMany()
         .HasForeignKey(f => f.EventId)
         .OnDelete(DeleteBehavior.Cascade);

        // Matches the parent's soft-delete filter.
        b.HasQueryFilter(f => f.Event.DeletedAt == null);
    }
}
