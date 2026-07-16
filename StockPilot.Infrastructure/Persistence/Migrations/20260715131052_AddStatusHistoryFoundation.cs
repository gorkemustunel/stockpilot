using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockPilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStatusHistoryFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderStatusHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    OldStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUserName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderStatusHistories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrderStatusHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    OldStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUserName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderStatusHistories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReturnStatusHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    OldStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUserName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnStatusHistories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_ChangedDateUtc",
                table: "OrderStatusHistories",
                column: "ChangedDateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_CorrelationId",
                table: "OrderStatusHistories",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_EntityId",
                table: "OrderStatusHistories",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_EntityId_ChangedDateUtc",
                table: "OrderStatusHistories",
                columns: new[] { "EntityId", "ChangedDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderStatusHistories_ChangedDateUtc",
                table: "PurchaseOrderStatusHistories",
                column: "ChangedDateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderStatusHistories_CorrelationId",
                table: "PurchaseOrderStatusHistories",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderStatusHistories_EntityId",
                table: "PurchaseOrderStatusHistories",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderStatusHistories_EntityId_ChangedDateUtc",
                table: "PurchaseOrderStatusHistories",
                columns: new[] { "EntityId", "ChangedDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnStatusHistories_ChangedDateUtc",
                table: "ReturnStatusHistories",
                column: "ChangedDateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnStatusHistories_CorrelationId",
                table: "ReturnStatusHistories",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnStatusHistories_EntityId",
                table: "ReturnStatusHistories",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnStatusHistories_EntityId_ChangedDateUtc",
                table: "ReturnStatusHistories",
                columns: new[] { "EntityId", "ChangedDateUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderStatusHistories");

            migrationBuilder.DropTable(
                name: "PurchaseOrderStatusHistories");

            migrationBuilder.DropTable(
                name: "ReturnStatusHistories");
        }
    }
}
