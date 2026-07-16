using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockPilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenPurchaseReceiptDeduplication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReceiptDedupKey",
                table: "StockMovements",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceiptDedupKey",
                table: "StockMovements",
                column: "ReceiptDedupKey",
                unique: true,
                filter: "[ReceiptDedupKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceiptDedupKey",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ReceiptDedupKey",
                table: "StockMovements");
        }
    }
}
