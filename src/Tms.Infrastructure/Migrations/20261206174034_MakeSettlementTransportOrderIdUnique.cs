using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tms.Infrastructure.Migrations
{
    /// <summary>
    /// InitialCreate created IX_Settlements_TransportOrderId as non-unique although the model (and snapshot) declare it
    /// unique; this migration aligns the schema with the model so the database enforces SINGLE_SETTLEMENT.
    /// </summary>
    public partial class MakeSettlementTransportOrderIdUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Settlements_TransportOrderId",
                table: "Settlements");

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_TransportOrderId",
                table: "Settlements",
                column: "TransportOrderId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Settlements_TransportOrderId",
                table: "Settlements");

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_TransportOrderId",
                table: "Settlements",
                column: "TransportOrderId");
        }
    }
}
