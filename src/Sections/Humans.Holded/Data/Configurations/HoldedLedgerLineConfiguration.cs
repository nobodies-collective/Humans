using Humans.Holded.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Holded.Data.Configurations;

internal sealed class HoldedLedgerLineConfiguration : IEntityTypeConfiguration<HoldedLedgerLine>
{
    public void Configure(EntityTypeBuilder<HoldedLedgerLine> b)
    {
        b.ToTable("holded_ledger_lines");
        b.HasKey(x => x.Id);
        // Natural key for the idempotent upsert half of the window replace. Never the entry number: 0 on every new entry.
        b.HasIndex(x => new { x.EntryId, x.Line }).IsUnique();
        b.HasIndex(x => x.AccountNum);
        b.Property(x => x.Type).HasMaxLength(32);
        b.Property(x => x.EntryId).HasMaxLength(64);
        // Description is left unbounded (text): the cache must never fail an upsert on a long line label.
        b.Property(x => x.Debit).HasColumnType("decimal(12,2)");
        b.Property(x => x.Credit).HasColumnType("decimal(12,2)");
    }
}
