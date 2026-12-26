using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingCodeFormatAndAmountChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BookingCodeLetters",
                schema: "core",
                table: "Properties",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: false,
                defaultValue: "AUR");

            migrationBuilder.AddColumn<bool>(
                name: "BookingCodeWithYear",
                schema: "core",
                table: "Properties",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql("""
                UPDATE b
                SET b.PaidAmount = CASE WHEN p.Net > 0 THEN p.Net ELSE 0 END
                FROM core.Bookings b
                CROSS APPLY (
                    SELECT COALESCE(SUM(CASE WHEN x.PaymentType = 'refund' THEN -x.Amount ELSE x.Amount END), 0) AS Net
                    FROM core.Payments x
                    WHERE x.BookingId = b.Id AND x.Status IN ('succeeded', 'refunded')
                ) p
                WHERE b.PaidAmount < 0;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Properties_BookingCodeLetters",
                schema: "core",
                table: "Properties",
                sql: "LEN([BookingCodeLetters]) >= 2 AND [BookingCodeLetters] COLLATE Latin1_General_BIN2 NOT LIKE '%[^A-Z0-9]%'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Amount",
                schema: "core",
                table: "Payments",
                sql: "[Amount] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Amounts",
                schema: "core",
                table: "Bookings",
                sql: "[SubtotalAmount] >= 0 AND [AddonsAmount] >= 0 AND [DiscountAmount] >= 0 AND [TaxAmount] >= 0 AND [ServicesAmount] >= 0 AND [TotalAmount] >= 0 AND [PaidAmount] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Properties_BookingCodeLetters",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Amount",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Amounts",
                schema: "core",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "BookingCodeLetters",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "BookingCodeWithYear",
                schema: "core",
                table: "Properties");
        }
    }
}
