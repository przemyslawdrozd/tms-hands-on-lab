using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tms.Core.Models;

namespace Tms.Infrastructure.Persistence.Configurations;

public class SettlementConfiguration : IEntityTypeConfiguration<Settlement>
{
    public void Configure(EntityTypeBuilder<Settlement> builder)
    {
        builder.ToTable("Settlements");
        builder.HasKey(s => s.Id);

        // BR-007: one settlement per transport order (DB-level guarantee).
        builder.HasIndex(s => s.TransportOrderId).IsUnique();

        builder.Property(s => s.DistanceKm).HasPrecision(18, 2);
        builder.Property(s => s.RatePerKm).HasPrecision(18, 4);
        builder.Property(s => s.BaseCost).HasPrecision(18, 2);
        builder.Property(s => s.AdditionalChargesTotal).HasPrecision(18, 2);
        builder.Property(s => s.TotalCost).HasPrecision(18, 2);
        builder.Property(s => s.Currency).HasMaxLength(3).IsRequired();

        builder.HasOne(s => s.TransportOrder)
            .WithOne(o => o.Settlement)
            .HasForeignKey<Settlement>(s => s.TransportOrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AdditionalChargeConfiguration : IEntityTypeConfiguration<AdditionalCharge>
{
    public void Configure(EntityTypeBuilder<AdditionalCharge> builder)
    {
        builder.ToTable("AdditionalCharges");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Description).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Amount).HasPrecision(18, 2);

        builder.HasOne(c => c.Settlement)
            .WithMany(s => s.AdditionalCharges)
            .HasForeignKey(c => c.SettlementId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class FreightRateConfiguration : IEntityTypeConfiguration<FreightRate>
{
    public void Configure(EntityTypeBuilder<FreightRate> builder)
    {
        builder.ToTable("FreightRates");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.VehicleType).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => r.VehicleType).IsUnique();
        builder.Property(r => r.RatePerKm).HasPrecision(18, 4);
        builder.Property(r => r.Currency).HasMaxLength(3).IsRequired();
    }
}
