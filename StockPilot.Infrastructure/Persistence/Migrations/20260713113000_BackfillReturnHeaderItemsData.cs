using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockPilot.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260713113000_BackfillReturnHeaderItemsData")]
public partial class BackfillReturnHeaderItemsData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'dbo.LegacyReturns', N'U') IS NULL
                RETURN;

            DECLARE @CanonicalReturnReasonId INT;

            SELECT @CanonicalReturnReasonId = MIN(Id)
            FROM ReturnReasons
            WHERE LTRIM(RTRIM(Name)) COLLATE Latin1_General_100_CI_AI = N'Genel Iade';

            IF @CanonicalReturnReasonId IS NULL
            BEGIN
                INSERT INTO ReturnReasons (Name, Description, IsActive, CreatedDate, UpdatedDate, IsDeleted)
                VALUES (N'Genel Iade', N'Return header/item backfill canonical reason', 1, GETUTCDATE(), NULL, 0);

                SET @CanonicalReturnReasonId = SCOPE_IDENTITY();
            END

            ;WITH NormalizedReasons AS
            (
                SELECT
                    rr.Id,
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
            DELETE rr
            FROM ReturnReasons rr
            INNER JOIN NormalizedReasons nr
                ON rr.Id = nr.Id
            WHERE nr.RowNo > 1;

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
                    COALESCE(leader.ReturnReasonId, @CanonicalReturnReasonId) AS ReturnReasonId,
                    CASE
                        WHEN COALESCE(leader.Status, 0) = 0 THEN 1
                        ELSE leader.Status
                    END AS Status,
                    firstDescription.Description,
                    glr.CreatedDate,
                    glr.UpdatedDate,
                    glr.IsDeleted
                FROM GroupedLegacyReturns glr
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
            FROM HeaderSeed hs
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM ReturnHeaders rh
                WHERE rh.ReturnNo = hs.ReturnNo
            );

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
            FROM ItemSeed s
            WHERE NOT EXISTS
            (
                SELECT 1
                FROM ReturnItems ri
                WHERE ri.ReturnHeaderId = s.ReturnHeaderId
                  AND ri.OrderItemId = s.OrderItemId
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
