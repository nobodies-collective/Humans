using Humans.Tickets.Domain.Forecast;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Tickets.Data.Configurations;

internal sealed class TicketForecastConfiguration : IEntityTypeConfiguration<TicketForecast>
{
    public void Configure(EntityTypeBuilder<TicketForecast> builder)
    {
        builder.ToTable("ticket_forecasts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.EventSettingsId).IsUnique();
    }
}

internal sealed class TicketForecastSnapshotConfiguration : IEntityTypeConfiguration<TicketForecastSnapshot>
{
    public void Configure(EntityTypeBuilder<TicketForecastSnapshot> builder)
    {
        builder.ToTable("ticket_forecast_snapshots");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.EventSettingsId, x.Date }).IsUnique();
        builder.Property(x => x.ModelKey).HasMaxLength(32);
    }
}
