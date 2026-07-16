using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockPilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RefactorReturnsToHeaderItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Returns_Orders_OrderId",
                table: "Returns");

            migrationBuilder.DropForeignKey(
                name: "FK_Returns_Products_ProductId",
                table: "Returns");

            migrationBuilder.DropForeignKey(
                name: "FK_Returns_ReturnReasons_ReturnReasonId",
                table: "Returns");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Returns",
                table: "Returns");

            migrationBuilder.RenameTable(
                name: "Returns",
                newName: "LegacyReturns");

            migrationBuilder.RenameIndex(
                name: "IX_Returns_ReturnReasonId",
                table: "LegacyReturns",
                newName: "IX_LegacyReturns_ReturnReasonId");

            migrationBuilder.RenameIndex(
                name: "IX_Returns_ProductId",
                table: "LegacyReturns",
                newName: "IX_LegacyReturns_ProductId");

            migrationBuilder.RenameIndex(
                name: "IX_Returns_OrderId",
                table: "LegacyReturns",
                newName: "IX_LegacyReturns_OrderId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LegacyReturns",
                table: "LegacyReturns",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "ReturnHeaders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReturnNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    ReturnReasonId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnHeaders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReturnHeaders_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnHeaders_ReturnReasons_ReturnReasonId",
                        column: x => x.ReturnReasonId,
                        principalTable: "ReturnReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReturnHeaderId = table.Column<int>(type: "int", nullable: false),
                    OrderItemId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    ProductCondition = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnItems", x => x.Id);
                    table.CheckConstraint("CK_ReturnItems_Quantity_Positive", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_ReturnItems_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnItems_ReturnHeaders_ReturnHeaderId",
                        column: x => x.ReturnHeaderId,
                        principalTable: "ReturnHeaders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
                DECLARE @CanonicalReturnReasonId INT;

                SELECT @CanonicalReturnReasonId = MIN(Id)
                FROM ReturnReasons
                WHERE LTRIM(RTRIM(Name)) COLLATE Latin1_General_100_CI_AI = N'Genel Iade';

                IF @CanonicalReturnReasonId IS NULL
                BEGIN
                    INSERT INTO ReturnReasons (Name, Description, IsActive, CreatedDate, UpdatedDate, IsDeleted)
                    VALUES (N'Genel Iade', N'RefactorReturnsToHeaderItems canonical return reason', 1, GETUTCDATE(), NULL, 0);

                    SET @CanonicalReturnReasonId = SCOPE_IDENTITY();
                END

                UPDATE LegacyReturns
                SET ReturnReasonId = @CanonicalReturnReasonId
                WHERE ReturnReasonId IN
                (
                    SELECT Id
                    FROM ReturnReasons
                    WHERE LTRIM(RTRIM(Name)) COLLATE Latin1_General_100_CI_AI = N'Genel Iade'
                      AND Id <> @CanonicalReturnReasonId
                );

                DELETE FROM ReturnReasons
                WHERE LTRIM(RTRIM(Name)) COLLATE Latin1_General_100_CI_AI = N'Genel Iade'
                  AND Id <> @CanonicalReturnReasonId;
                """);

            migrationBuilder.Sql(
                """
                ;WITH GroupedLegacyReturns AS
                (
                    SELECT
                        lr.OrderId,
                        lr.ReturnDate,
                        MIN(lr.Id) AS MinLegacyReturnId,
                        MIN(lr.CreatedDate) AS CreatedDate,
                        MAX(lr.UpdatedDate) AS UpdatedDate,
                        MAX(CASE WHEN lr.IsDeleted = 1 THEN 1 ELSE 0 END) AS IsDeleted
                    FROM LegacyReturns lr
                    GROUP BY lr.OrderId, lr.ReturnDate
                ),
                HeaderSeed AS
                (
                    SELECT
                        glr.OrderId,
                        glr.ReturnDate,
                        CONCAT(
                            'RT-',
                            DATEPART(YEAR, glr.ReturnDate),
                            '-',
                            RIGHT('000000' + CAST(glr.MinLegacyReturnId AS varchar(6)), 6)
                        ) AS ReturnNo,
                        COALESCE(leader.ReturnReasonId, canonical.Id) AS ReturnReasonId,
                        CASE
                            WHEN COALESCE(leader.Status, 0) = 0 THEN 1
                            ELSE leader.Status
                        END AS Status,
                        firstDescription.Description,
                        glr.CreatedDate,
                        glr.UpdatedDate,
                        glr.IsDeleted
                    FROM GroupedLegacyReturns glr
                    CROSS APPLY
                    (
                        SELECT TOP (1) rr.Id
                        FROM ReturnReasons rr
                        WHERE LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI = N'Genel Iade'
                        ORDER BY rr.Id
                    ) canonical
                    OUTER APPLY
                    (
                        SELECT TOP (1)
                            lr.ReturnReasonId,
                            CAST(lr.Status AS int) AS Status
                        FROM LegacyReturns lr
                        WHERE lr.OrderId = glr.OrderId
                          AND lr.ReturnDate = glr.ReturnDate
                        ORDER BY lr.Id
                    ) leader
                    OUTER APPLY
                    (
                        SELECT TOP (1) lr.Description
                        FROM LegacyReturns lr
                        WHERE lr.OrderId = glr.OrderId
                          AND lr.ReturnDate = glr.ReturnDate
                          AND lr.Description IS NOT NULL
                          AND LTRIM(RTRIM(lr.Description)) <> ''
                        ORDER BY lr.Id
                    ) firstDescription
                )
                INSERT INTO ReturnHeaders (ReturnNo, OrderId, ReturnReasonId, Status, Description, CreatedDate, UpdatedDate, IsDeleted)
                SELECT
                    hs.ReturnNo,
                    hs.OrderId,
                    hs.ReturnReasonId,
                    hs.Status,
                    hs.Description,
                    hs.CreatedDate,
                    hs.UpdatedDate,
                    hs.IsDeleted
                FROM HeaderSeed hs;
                """);

            migrationBuilder.Sql(
                """
                ;WITH LegacyRows AS
                (
                    SELECT
                        lr.Id,
                        lr.OrderId,
                        lr.ProductId,
                        lr.Quantity,
                        lr.ProductCondition,
                        lr.CreatedDate,
                        lr.UpdatedDate,
                        lr.IsDeleted,
                        lr.ReturnDate,
                        CONCAT(
                            'RT-',
                            DATEPART(YEAR, lr.ReturnDate),
                            '-',
                            RIGHT('000000' + CAST(MIN(lr.Id) OVER (PARTITION BY lr.OrderId, lr.ReturnDate) AS varchar(6)), 6)
                        ) AS ReturnNo,
                        ROW_NUMBER() OVER (PARTITION BY lr.OrderId, lr.ProductId, lr.ReturnDate ORDER BY lr.Id) AS LegacyProductRowNo
                    FROM LegacyReturns lr
                ),
                OrderItemMatches AS
                (
                    SELECT
                        lr.Id AS LegacyReturnId,
                        COALESCE(exactMatch.Id, fallbackMatch.Id) AS OrderItemId
                    FROM LegacyRows lr
                    OUTER APPLY
                    (
                        SELECT oi.Id
                        FROM OrderItems oi
                        WHERE oi.OrderId = lr.OrderId
                          AND oi.ProductId = lr.ProductId
                        ORDER BY oi.Id
                        OFFSET (lr.LegacyProductRowNo - 1) ROWS FETCH NEXT 1 ROWS ONLY
                    ) exactMatch
                    OUTER APPLY
                    (
                        SELECT TOP (1) oi.Id
                        FROM OrderItems oi
                        WHERE oi.OrderId = lr.OrderId
                          AND oi.ProductId = lr.ProductId
                        ORDER BY oi.Id
                    ) fallbackMatch
                ),
                ItemSeed AS
                (
                    SELECT
                        rh.Id AS ReturnHeaderId,
                        oim.OrderItemId,
                        lr.ProductId,
                        SUM(lr.Quantity) AS Quantity,
                        MIN(CAST(lr.ProductCondition AS int)) AS ProductCondition,
                        MIN(lr.CreatedDate) AS CreatedDate,
                        MAX(lr.UpdatedDate) AS UpdatedDate,
                        MAX(CASE WHEN lr.IsDeleted = 1 THEN 1 ELSE 0 END) AS IsDeleted
                    FROM LegacyRows lr
                    INNER JOIN ReturnHeaders rh
                        ON rh.ReturnNo = lr.ReturnNo
                    INNER JOIN OrderItemMatches oim
                        ON oim.LegacyReturnId = lr.Id
                    WHERE oim.OrderItemId IS NOT NULL
                    GROUP BY
                        rh.Id,
                        oim.OrderItemId,
                        lr.ProductId
                )
                INSERT INTO ReturnItems (ReturnHeaderId, OrderItemId, ProductId, Quantity, ProductCondition, CreatedDate, UpdatedDate, IsDeleted)
                SELECT
                    s.ReturnHeaderId,
                    s.OrderItemId,
                    s.ProductId,
                    s.Quantity,
                    s.ProductCondition,
                    s.CreatedDate,
                    s.UpdatedDate,
                    s.IsDeleted
                FROM ItemSeed s;
                """);

            migrationBuilder.Sql(
                """
                ;WITH NormalizedReasons AS
                (
                    SELECT
                        rr.Id,
                        rr.Name,
                        LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI AS NormalizedName,
                        ROW_NUMBER() OVER
                        (
                            PARTITION BY LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI
                            ORDER BY rr.Id
                        ) AS RowNo,
                        MIN(rr.Id) OVER
                        (
                            PARTITION BY LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI
                        ) AS CanonicalId
                    FROM ReturnReasons rr
                )
                UPDATE lr
                SET lr.ReturnReasonId = nr.CanonicalId
                FROM LegacyReturns lr
                INNER JOIN NormalizedReasons nr
                    ON lr.ReturnReasonId = nr.Id
                WHERE nr.RowNo > 1;

                ;WITH NormalizedReasons AS
                (
                    SELECT
                        rr.Id,
                        LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI AS NormalizedName,
                        ROW_NUMBER() OVER
                        (
                            PARTITION BY LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI
                            ORDER BY rr.Id
                        ) AS RowNo,
                        MIN(rr.Id) OVER
                        (
                            PARTITION BY LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI
                        ) AS CanonicalId
                    FROM ReturnReasons rr
                )
                UPDATE rh
                SET rh.ReturnReasonId = nr.CanonicalId
                FROM ReturnHeaders rh
                INNER JOIN NormalizedReasons nr
                    ON rh.ReturnReasonId = nr.Id
                WHERE nr.RowNo > 1;

                ;WITH DuplicateReasons AS
                (
                    SELECT
                        rr.Id,
                        ROW_NUMBER() OVER
                        (
                            PARTITION BY LTRIM(RTRIM(rr.Name)) COLLATE Latin1_General_100_CI_AI
                            ORDER BY rr.Id
                        ) AS RowNo
                    FROM ReturnReasons rr
                )
                DELETE rr
                FROM ReturnReasons rr
                INNER JOIN DuplicateReasons dr
                    ON rr.Id = dr.Id
                WHERE dr.RowNo > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnReasons_Name",
                table: "ReturnReasons",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnHeaders_OrderId",
                table: "ReturnHeaders",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnHeaders_ReturnNo",
                table: "ReturnHeaders",
                column: "ReturnNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnHeaders_ReturnReasonId",
                table: "ReturnHeaders",
                column: "ReturnReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnHeaders_Status",
                table: "ReturnHeaders",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnItems_OrderItemId",
                table: "ReturnItems",
                column: "OrderItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnItems_ProductId",
                table: "ReturnItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnItems_ReturnHeaderId",
                table: "ReturnItems",
                column: "ReturnHeaderId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnItems_ReturnHeaderId_OrderItemId",
                table: "ReturnItems",
                columns: new[] { "ReturnHeaderId", "OrderItemId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_LegacyReturns_Orders_OrderId",
                table: "LegacyReturns",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LegacyReturns_Products_ProductId",
                table: "LegacyReturns",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LegacyReturns_ReturnReasons_ReturnReasonId",
                table: "LegacyReturns",
                column: "ReturnReasonId",
                principalTable: "ReturnReasons",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LegacyReturns_Orders_OrderId",
                table: "LegacyReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_LegacyReturns_Products_ProductId",
                table: "LegacyReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_LegacyReturns_ReturnReasons_ReturnReasonId",
                table: "LegacyReturns");

            migrationBuilder.DropTable(
                name: "ReturnItems");

            migrationBuilder.DropTable(
                name: "ReturnHeaders");

            migrationBuilder.DropIndex(
                name: "IX_ReturnReasons_Name",
                table: "ReturnReasons");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LegacyReturns",
                table: "LegacyReturns");

            migrationBuilder.RenameTable(
                name: "LegacyReturns",
                newName: "Returns");

            migrationBuilder.RenameIndex(
                name: "IX_LegacyReturns_ReturnReasonId",
                table: "Returns",
                newName: "IX_Returns_ReturnReasonId");

            migrationBuilder.RenameIndex(
                name: "IX_LegacyReturns_ProductId",
                table: "Returns",
                newName: "IX_Returns_ProductId");

            migrationBuilder.RenameIndex(
                name: "IX_LegacyReturns_OrderId",
                table: "Returns",
                newName: "IX_Returns_OrderId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Returns",
                table: "Returns",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Returns_Orders_OrderId",
                table: "Returns",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Returns_Products_ProductId",
                table: "Returns",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Returns_ReturnReasons_ReturnReasonId",
                table: "Returns",
                column: "ReturnReasonId",
                principalTable: "ReturnReasons",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
