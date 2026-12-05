using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tms.Core.Models;

namespace Tms.Infrastructure.Persistence.Configurations;

public class VehicleReservationConfiguration : IEntityTypeConfiguration<VehicleReservation>
{
    public const string InsertOverlapTrigger = "TR_VehicleReservations_PreventOverlap_Insert";
    public const string UpdateOverlapTrigger = "TR_VehicleReservations_PreventOverlap_Update";

    public void Configure(EntityTypeBuilder<VehicleReservation> builder)
    {
        // BR-003: DB-level guarantee against overlapping Active reservations (triggers created in InitialCreate).
        builder.ToTable("VehicleReservations", t =>
        {
            t.HasTrigger(InsertOverlapTrigger);
            t.HasTrigger(UpdateOverlapTrigger);
        });
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => new { r.VehicleId, r.Status });
        builder.HasIndex(r => r.TransportOrderId);

        builder.HasOne(r => r.Vehicle)
            .WithMany(v => v.Reservations)
            .HasForeignKey(r => r.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.TransportOrder)
            .WithMany(o => o.Reservations)
            .HasForeignKey(r => r.TransportOrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
