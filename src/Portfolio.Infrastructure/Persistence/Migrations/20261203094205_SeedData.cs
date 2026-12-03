using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Portfolio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Accounts",
                columns: new[] { "AccountId", "BaseCurrency", "Name" },
                values: new object[,]
                {
                    { "ACC-001", "USD", "Demo Investor" },
                    { "ACC-002", "USD", "Seeded Investor" }
                });

            migrationBuilder.InsertData(
                table: "Instruments",
                columns: new[] { "InstrumentId", "Currency", "Isin", "Symbol" },
                values: new object[,]
                {
                    { 1, "USD", "US0378331005", "AAPL" },
                    { 2, "USD", "US5949181045", "MSFT" }
                });

            migrationBuilder.InsertData(
                table: "Prices",
                columns: new[] { "InstrumentId", "PriceDate", "Price" },
                values: new object[,]
                {
                    { 1, new DateOnly(2025, 3, 1), 186.00m },
                    { 1, new DateOnly(2025, 3, 3), 190.00m },
                    { 1, new DateOnly(2025, 3, 5), 188.00m },
                    { 2, new DateOnly(2025, 3, 1), 400.00m },
                    { 2, new DateOnly(2025, 3, 4), 410.00m }
                });

            migrationBuilder.InsertData(
                table: "TradeVersions",
                columns: new[] { "TradeVersionId", "AccountId", "AsOf", "ExternalRef", "InstrumentId", "PayloadHash", "Price", "Quantity", "ReceivedAtUtc", "Side", "TradeDate" },
                values: new object[,]
                {
                    { 1L, "ACC-002", new DateTime(2025, 3, 1, 9, 0, 0, 0, DateTimeKind.Utc), "TRX-2001", 1, new byte[] { 235, 78, 69, 110, 46, 239, 204, 226, 27, 109, 128, 231, 48, 112, 47, 127, 250, 74, 4, 143, 195, 112, 44, 91, 210, 236, 240, 233, 145, 251, 226, 35 }, 180.00m, 100m, new DateTime(2025, 3, 1, 9, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 1) },
                    { 2L, "ACC-002", new DateTime(2025, 3, 3, 9, 0, 0, 0, DateTimeKind.Utc), "TRX-2002", 1, new byte[] { 153, 23, 125, 133, 198, 70, 166, 144, 24, 167, 8, 143, 25, 37, 122, 167, 70, 255, 84, 36, 233, 46, 186, 254, 190, 113, 189, 148, 125, 50, 42, 20 }, 190.00m, 50m, new DateTime(2025, 3, 3, 9, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 3) },
                    { 3L, "ACC-002", new DateTime(2025, 3, 4, 12, 0, 0, 0, DateTimeKind.Utc), "TRX-2002", 1, new byte[] { 75, 198, 239, 196, 85, 60, 243, 162, 164, 197, 69, 60, 43, 219, 85, 159, 246, 153, 248, 74, 173, 117, 159, 110, 208, 12, 187, 42, 199, 121, 115, 188 }, 190.00m, 60m, new DateTime(2025, 3, 4, 12, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 3) },
                    { 4L, "ACC-002", new DateTime(2025, 3, 2, 10, 0, 0, 0, DateTimeKind.Utc), "TRX-2003", 2, new byte[] { 105, 21, 215, 66, 158, 142, 251, 238, 65, 217, 193, 239, 48, 190, 89, 31, 229, 240, 169, 202, 229, 237, 32, 121, 198, 86, 69, 161, 241, 19, 255, 200 }, 395.00m, 20m, new DateTime(2025, 3, 2, 10, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 2) },
                    { 5L, "ACC-002", new DateTime(2025, 3, 4, 10, 0, 0, 0, DateTimeKind.Utc), "TRX-2004", 1, new byte[] { 22, 178, 193, 232, 204, 158, 24, 144, 190, 217, 248, 87, 94, 91, 161, 233, 2, 186, 194, 53, 208, 27, 154, 37, 85, 100, 146, 99, 173, 210, 3, 135 }, 192.00m, 30m, new DateTime(2025, 3, 4, 10, 1, 0, 0, DateTimeKind.Utc), "SELL", new DateOnly(2025, 3, 4) },
                    { 6L, "ACC-002", new DateTime(2025, 3, 5, 8, 0, 0, 0, DateTimeKind.Utc), "TRX-2005", 2, new byte[] { 64, 173, 77, 25, 213, 13, 60, 192, 39, 42, 179, 112, 200, 103, 46, 28, 97, 188, 223, 162, 223, 105, 255, 221, 185, 83, 104, 86, 130, 69, 83, 141 }, 405.00m, 10m, new DateTime(2025, 3, 5, 8, 1, 0, 0, DateTimeKind.Utc), "BUY", new DateOnly(2025, 3, 3) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Accounts",
                keyColumn: "AccountId",
                keyValue: "ACC-001");

            migrationBuilder.DeleteData(
                table: "Prices",
                keyColumns: new[] { "InstrumentId", "PriceDate" },
                keyValues: new object[] { 1, new DateOnly(2025, 3, 1) });

            migrationBuilder.DeleteData(
                table: "Prices",
                keyColumns: new[] { "InstrumentId", "PriceDate" },
                keyValues: new object[] { 1, new DateOnly(2025, 3, 3) });

            migrationBuilder.DeleteData(
                table: "Prices",
                keyColumns: new[] { "InstrumentId", "PriceDate" },
                keyValues: new object[] { 1, new DateOnly(2025, 3, 5) });

            migrationBuilder.DeleteData(
                table: "Prices",
                keyColumns: new[] { "InstrumentId", "PriceDate" },
                keyValues: new object[] { 2, new DateOnly(2025, 3, 1) });

            migrationBuilder.DeleteData(
                table: "Prices",
                keyColumns: new[] { "InstrumentId", "PriceDate" },
                keyValues: new object[] { 2, new DateOnly(2025, 3, 4) });

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 1L);

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 2L);

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 3L);

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 4L);

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 5L);

            migrationBuilder.DeleteData(
                table: "TradeVersions",
                keyColumn: "TradeVersionId",
                keyValue: 6L);

            migrationBuilder.DeleteData(
                table: "Accounts",
                keyColumn: "AccountId",
                keyValue: "ACC-002");

            migrationBuilder.DeleteData(
                table: "Instruments",
                keyColumn: "InstrumentId",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Instruments",
                keyColumn: "InstrumentId",
                keyValue: 2);
        }
    }
}
