using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Api.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ExamSession> ExamSessions => Set<ExamSession>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ResidencyOpening> ResidencyOpenings => Set<ResidencyOpening>();
    public DbSet<SpotAllocation> SpotAllocations => Set<SpotAllocation>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ExamSession>(entity =>
        {
            entity.HasIndex(e => e.Year).IsUnique();
            entity.Property(e => e.Domain).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<ExamResult>(entity =>
        {
            // Supports keyset pagination ordered by Position within a session.
            entity.HasIndex(e => new { e.ExamSessionId, e.Position });
            entity.HasIndex(e => new { e.ExamSessionId, e.CompetitionNumber });

            entity.Property(e => e.CountyCode).HasMaxLength(16).IsRequired();
            entity.Property(e => e.CandidateName).HasMaxLength(200).IsRequired();

            entity.HasOne(e => e.ExamSession)
                .WithMany(s => s.ExamResults)
                .HasForeignKey(e => e.ExamSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ResidencyOpening>(entity =>
        {
            entity.Property(e => e.SpecialtyName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.TrainingCenter).HasMaxLength(200).IsRequired();
            entity.Property(e => e.OpeningType).HasMaxLength(16).IsRequired();

            entity.HasOne(e => e.ExamSession)
                .WithMany(s => s.ResidencyOpenings)
                .HasForeignKey(e => e.ExamSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SpotAllocation>(entity =>
        {
            // Enforces at most one allocated residency spot per candidate result.
            entity.HasIndex(e => e.ExamResultId).IsUnique();

            entity.HasOne(e => e.ExamResult)
                .WithOne(r => r.SpotAllocation)
                .HasForeignKey<SpotAllocation>(e => e.ExamResultId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ResidencyOpening)
                .WithMany(o => o.SpotAllocations)
                .HasForeignKey(e => e.ResidencyOpeningId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.HasIndex(e => e.KeyHash).IsUnique();
            entity.Property(e => e.OwnerName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.KeyHash).HasMaxLength(128).IsRequired();
        });
    }
}
