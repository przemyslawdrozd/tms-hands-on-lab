using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tms.Core.Models;

namespace Tms.Infrastructure.Persistence.Configurations;

public class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(s => s.Status);
        builder.HasIndex(s => s.TransportOrderId).IsUnique();

        builder.HasOne(s => s.TransportOrder)
            .WithOne(o => o.Shipment)
            .HasForeignKey<Shipment>(s => s.TransportOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Vehicle)
            .WithMany()
            .HasForeignKey(s => s.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TrackingEventConfiguration : IEntityTypeConfiguration<TrackingEvent>
{
    public void Configure(EntityTypeBuilder<TrackingEvent> builder)
    {
        builder.ToTable("TrackingEvents");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.EventType).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Location).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(1000).IsRequired();
        builder.HasIndex(e => new { e.ShipmentId, e.Timestamp });

        builder.HasOne(e => e.Shipment)
            .WithMany(s => s.TrackingEvents)
            .HasForeignKey(e => e.ShipmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DelayAlertConfiguration : IEntityTypeConfiguration<DelayAlert>
{
    public void Configure(EntityTypeBuilder<DelayAlert> builder)
    {
        builder.ToTable("DelayAlerts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Description).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(a => a.TransportOrderId)
            .IsUnique()
            .HasFilter("\"Status\" = 'Open'");

        builder.HasOne(a => a.TransportOrder)
            .WithMany(o => o.DelayAlerts)
            .HasForeignKey(a => a.TransportOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Shipment)
            .WithMany(s => s.DelayAlerts)
            .HasForeignKey(a => a.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.SourceEvent)
            .WithOne(e => e.DelayAlert)
            .HasForeignKey<DelayAlert>(a => a.SourceEventId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
