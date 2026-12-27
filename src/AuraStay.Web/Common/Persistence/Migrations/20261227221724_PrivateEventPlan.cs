using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrivateEventPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Owner",
                schema: "core",
                table: "Payments");

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAtUtc",
                schema: "events",
                table: "PrivateEventInquiries",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Nights",
                schema: "events",
                table: "PrivateEventInquiries",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<decimal>(
                name: "VenueFee",
                schema: "events",
                table: "PrivateEventInquiries",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "InquiryId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EventTypeRules",
                schema: "events",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MaxGuests = table.Column<int>(type: "int", nullable: true),
                    MusicUntil = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    DamageDeposit = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventTypeRules", x => new { x.PropertyId, x.EventType });
                    table.CheckConstraint("CK_EventTypeRules_Deposit", "[DamageDeposit] IS NULL OR [DamageDeposit] >= 0");
                    table.CheckConstraint("CK_EventTypeRules_Guests", "[MaxGuests] IS NULL OR [MaxGuests] >= 1");
                    table.ForeignKey(
                        name: "FK_EventTypeRules_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InquiryTasks",
                schema: "events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InquiryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsDone = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InquiryTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InquiryTasks_PrivateEventInquiries_InquiryId",
                        column: x => x.InquiryId,
                        principalSchema: "events",
                        principalTable: "PrivateEventInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InquiryUnits",
                schema: "events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InquiryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ManualBlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InquiryUnits", x => x.Id);
                    table.CheckConstraint("CK_InquiryUnits_Amount", "[StayAmount] >= 0");
                    table.ForeignKey(
                        name: "FK_InquiryUnits_ManualBlocks_ManualBlockId",
                        column: x => x.ManualBlockId,
                        principalSchema: "core",
                        principalTable: "ManualBlocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_InquiryUnits_PrivateEventInquiries_InquiryId",
                        column: x => x.InquiryId,
                        principalSchema: "events",
                        principalTable: "PrivateEventInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InquiryUnits_Units_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "core",
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PrivateEventInquiries_Nights",
                schema: "events",
                table: "PrivateEventInquiries",
                sql: "[Nights] BETWEEN 0 AND 30");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PrivateEventInquiries_Venue",
                schema: "events",
                table: "PrivateEventInquiries",
                sql: "[VenueFee] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_InquiryId",
                schema: "core",
                table: "Payments",
                column: "InquiryId",
                filter: "[InquiryId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Owner",
                schema: "core",
                table: "Payments",
                sql: "(CASE WHEN [BookingId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [TableCheckId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [InquiryId] IS NULL THEN 0 ELSE 1 END) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_InquiryTasks_InquiryId_SortOrder",
                schema: "events",
                table: "InquiryTasks",
                columns: new[] { "InquiryId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_InquiryUnits_InquiryId_UnitId",
                schema: "events",
                table: "InquiryUnits",
                columns: new[] { "InquiryId", "UnitId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InquiryUnits_ManualBlockId",
                schema: "events",
                table: "InquiryUnits",
                column: "ManualBlockId");

            migrationBuilder.CreateIndex(
                name: "IX_InquiryUnits_UnitId",
                schema: "events",
                table: "InquiryUnits",
                column: "UnitId");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_PrivateEventInquiries_InquiryId",
                schema: "core",
                table: "Payments",
                column: "InquiryId",
                principalSchema: "events",
                principalTable: "PrivateEventInquiries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                INSERT INTO [events].[InquiryTasks] ([Id], [InquiryId], [Name], [IsDone], [SortOrder])
                SELECT NEWID(), i.[Id], t.[Name], 0, t.[SortOrder]
                FROM [events].[PrivateEventInquiries] AS i
                CROSS JOIN (VALUES (N'Lista de invitados', 1), (N'Menú definitivo', 2), (N'Horario de proveedores', 3), (N'Depósito por daños', 4)) AS t([Name], [SortOrder])
                WHERE i.[Status] <> 'discarded';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_PrivateEventInquiries_InquiryId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "EventTypeRules",
                schema: "events");

            migrationBuilder.DropTable(
                name: "InquiryTasks",
                schema: "events");

            migrationBuilder.DropTable(
                name: "InquiryUnits",
                schema: "events");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PrivateEventInquiries_Nights",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PrivateEventInquiries_Venue",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropIndex(
                name: "IX_Payments_InquiryId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Owner",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ConfirmedAtUtc",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "Nights",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "VenueFee",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "InquiryId",
                schema: "core",
                table: "Payments");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Owner",
                schema: "core",
                table: "Payments",
                sql: "([BookingId] IS NOT NULL AND [TableCheckId] IS NULL) OR ([BookingId] IS NULL AND [TableCheckId] IS NOT NULL)");
        }
    }
}
