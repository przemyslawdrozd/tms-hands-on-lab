using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeSettlementLookup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rebuild the settlement lookup index used by the settlement list and order details.
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Settlements_TransportOrderId\";");
            migrationBuilder.Sql("CREATE INDEX \"IX_Settlements_TransportOrderId\" ON \"Settlements\" (\"TransportOrderId\");");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Settlements_TransportOrderId\";");
            migrationBuilder.Sql("CREATE UNIQUE INDEX \"IX_Settlements_TransportOrderId\" ON \"Settlements\" (\"TransportOrderId\");");
        }
    }
}
