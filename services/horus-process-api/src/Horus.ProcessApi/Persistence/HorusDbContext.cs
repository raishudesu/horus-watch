using Horus.ProcessApi.Features.Investigations;
using Microsoft.EntityFrameworkCore;

namespace Horus.ProcessApi.Persistence;

/// <summary>PAPI owns this schema and all reads and writes. Naming is snake_case so Dapper reads stay plain SQL.</summary>
public sealed class HorusDbContext(DbContextOptions<HorusDbContext> options) : DbContext(options)
{
    public DbSet<Investigation> Investigations => Set<Investigation>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Investigation>(e =>
        {
            e.ToTable("investigations");
            e.HasKey(i => i.Id);
            e.Property(i => i.Channel).HasConversion<string>().HasMaxLength(16);
            e.Property(i => i.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(i => i.RiskLevel).HasConversion<string>().HasMaxLength(16);
            e.Property(i => i.Content).HasMaxLength(20_000);
            e.Property(i => i.Analysis).HasColumnType("jsonb");
            e.Property(i => i.FailureReason).HasMaxLength(500);
            e.HasIndex(i => i.CreatedAt);
        });

        modelBuilder.Entity<AppSetting>(e =>
        {
            e.ToTable("app_settings");
            e.HasKey(s => s.Key);
            e.Property(s => s.Key).HasMaxLength(100);
            e.Property(s => s.Value).HasMaxLength(500);
        });
    }
}
