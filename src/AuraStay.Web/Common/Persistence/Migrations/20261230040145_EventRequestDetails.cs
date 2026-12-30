using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EventRequestDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AssignedAtUtc",
                schema: "events",
                table: "PrivateEventInquiries",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomTypeName",
                schema: "events",
                table: "PrivateEventInquiries",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExtraAdults",
                schema: "events",
                table: "InquiryGuests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExtraMinors",
                schema: "events",
                table: "InquiryGuests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_InquiryGuests_Company",
                schema: "events",
                table: "InquiryGuests",
                sql: "[ExtraAdults] BETWEEN 0 AND 20 AND [ExtraMinors] BETWEEN 0 AND 20 AND ([Kind] = 'adult' OR [ExtraAdults] + [ExtraMinors] = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InquiryGuests_Company",
                schema: "events",
                table: "InquiryGuests");

            migrationBuilder.DropColumn(
                name: "AssignedAtUtc",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "CustomTypeName",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "ExtraAdults",
                schema: "events",
                table: "InquiryGuests");

            migrationBuilder.DropColumn(
                name: "ExtraMinors",
                schema: "events",
                table: "InquiryGuests");
        }
    }
}
