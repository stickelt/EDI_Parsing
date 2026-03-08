using Microsoft.EntityFrameworkCore;
using EDI837IngestionTask.Models;

namespace EDI837IngestionTask.Data;

public class Edi837Context : DbContext
{
    public Edi837Context(DbContextOptions<Edi837Context> options) : base(options)
    {
    }

    public DbSet<Provider> Providers { get; set; }
    public DbSet<Patient> Patients { get; set; }
    public DbSet<Claim> Claims { get; set; }
    public DbSet<ServiceLine> ServiceLines { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Claim>()
            .HasOne(c => c.Patient)
            .WithMany(p => p.Claims)
            .HasForeignKey(c => c.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Claim>()
            .HasOne(c => c.Provider)
            .WithMany(p => p.Claims)
            .HasForeignKey(c => c.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ServiceLine>()
            .HasOne(s => s.Claim)
            .WithMany(c => c.ServiceLines)
            .HasForeignKey(s => s.ClaimId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Claim>()
            .Property(c => c.TotalChargeAmount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<ServiceLine>()
            .Property(s => s.ChargeAmount)
            .HasPrecision(18, 2);
    }
}
