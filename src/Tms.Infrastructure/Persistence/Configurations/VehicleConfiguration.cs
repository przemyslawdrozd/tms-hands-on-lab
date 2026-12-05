using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tms.Core.Models;

namespace Tms.Infrastructure.Persistence.Configurations;

public class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.RegistrationNumber).HasMaxLength(20).IsRequired();
        builder.HasIndex(v => v.RegistrationNumber).IsUnique();

        builder.Property(v => v.Manufacturer).HasMaxLength(100).IsRequired();
        builder.Property(v => v.Model).HasMaxLength(100).IsRequired();
        builder.Property(v => v.VehicleType).HasConversion<string>().HasMaxLength(20);
        builder.Property(v => v.MaxCapacityKg).HasPrecision(18, 2);
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(v => v.Status);

        // BR-003: optimistic concurrency token, incremented by the application on every change.
        builder.Property(v => v.Version).IsConcurrencyToken();
    }
}
