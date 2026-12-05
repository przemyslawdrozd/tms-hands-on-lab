using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tms.Core.Models;

namespace Tms.Infrastructure.Persistence.Configurations;

public class TransportOrderConfiguration : IEntityTypeConfiguration<TransportOrder>
{
    public void Configure(EntityTypeBuilder<TransportOrder> builder)
    {
        builder.ToTable("TransportOrders");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.OrderNumber).HasMaxLength(20).IsRequired();
        builder.HasIndex(o => o.OrderNumber).IsUnique();

        builder.Property(o => o.CustomerName).HasMaxLength(200).IsRequired();
        builder.Property(o => o.Origin).HasMaxLength(200).IsRequired();
        builder.Property(o => o.Destination).HasMaxLength(200).IsRequired();
        builder.Property(o => o.CargoDescription).HasMaxLength(500).IsRequired();
        builder.Property(o => o.CargoWeightKg).HasPrecision(18, 2);
        builder.Property(o => o.DistanceKm).HasPrecision(18, 2);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.CancellationReason).HasMaxLength(500);
        builder.HasIndex(o => o.Status);

        builder.HasOne(o => o.AssignedVehicle)
            .WithMany()
            .HasForeignKey(o => o.AssignedVehicleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
