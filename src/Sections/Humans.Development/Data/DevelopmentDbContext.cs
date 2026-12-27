using Microsoft.EntityFrameworkCore;

namespace Humans.Development.Data;

/// <summary>Owns no table. It stays, outside Production only, until its last migration has dropped <c>demo_ledger</c>
/// everywhere.</summary>
internal sealed class DevelopmentDbContext(DbContextOptions<DevelopmentDbContext> options) : DbContext(options);
