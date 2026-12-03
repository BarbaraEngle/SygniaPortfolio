using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Portfolio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedTradeDateCorrection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "TradeVersions",
                columns: new[] { "TradeVersionId", "AccountId", "AsOf", "ExternalRef", "InstrumentId", "PayloadHash", "Price", "Quantity", "ReceivedAtUtc", "Side", "TradeDate" },
                values: new object[,]
                {
                    { 7L, "ACC-002", new DateTime(2025, 3, 2, 12, 0, 0, 0, DateTimeKind.Utc), "TRX-2006", 1, new byte[] { 194, 240, 50, 232, 238, 187, 109, 2, 199, 6, 140, 70, 130, 89, 123, 82, 13, 196, 65, 52, 115, 116, 95, 200, 232, 20, 95, 124, 3, 120, 174, 140 }, 185.00m, 40m, new DateTime(2025, 3, 2, 12, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 2) },
                    { 8L, "ACC-002", new DateTime(2025, 3, 4, 15, 0, 0, 0, DateTimeKind.Utc), "TRX-2006", 1, new byte[] { 207, 158, 100, 67, 238, 179, 64, 50, 241, 255, 61, 5, 57, 39, 239, 134, 191, 85, 156, 1, 175, 62, 247, 172, 139, 40, 78, 22, 66, 133, 36, 117 }, 185.00m, 40m, new DateTime(2025, 3, 4, 15, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 6) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 7L);

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 8L);
        }
    }
}
