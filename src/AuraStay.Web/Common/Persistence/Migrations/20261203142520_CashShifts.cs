using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CashShifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CashShiftId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CashShifts",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CommandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    OpeningFloat = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    OpenedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashShifts", x => x.Id);
                    table.CheckConstraint("CK_CashShifts_Closed", "([Status] = 'closed' AND [ClosedAtUtc] IS NOT NULL) OR ([Status] = 'open' AND [ClosedAtUtc] IS NULL)");
                    table.CheckConstraint("CK_CashShifts_Float", "[OpeningFloat] >= 0");
                    table.ForeignKey(
                        name: "FK_CashShifts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashShifts_Users_OpenedByUserId",
                        column: x => x.OpenedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashCuts",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CommandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    OpeningFloat = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    CashReceipts = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    CashRefunds = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    OutflowsTotal = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    ExpectedCash = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    CountedCash = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    RetainedFloat = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TransferExpected = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TransferConfirmed = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    PosExpected = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    PosConfirmed = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    StripeExpected = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    MercadoPagoExpected = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    CountedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CountedByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ReceivedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceivedByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IdentitySource = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashCuts", x => x.Id);
                    table.CheckConstraint("CK_CashCuts_Amounts", "[CountedCash] >= 0 AND [RetainedFloat] >= 0 AND [RetainedFloat] <= [CountedCash]");
                    table.CheckConstraint("CK_CashCuts_DistinctReceiver", "[ReceivedByUserId] IS NULL OR [ReceivedByUserId] <> [CountedByUserId]");
                    table.CheckConstraint("CK_CashCuts_Receiver", "[Type] = 'partial' OR [ReceivedByUserId] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_CashCuts_CashShifts_CashShiftId",
                        column: x => x.CashShiftId,
                        principalSchema: "ops",
                        principalTable: "CashShifts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashCuts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashCuts_Users_CountedByUserId",
                        column: x => x.CountedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashCuts_Users_ReceivedByUserId",
                        column: x => x.ReceivedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashCuts_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashOutflows",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CommandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Concept = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    RegisteredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegisteredByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    AtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashOutflows", x => x.Id);
                    table.CheckConstraint("CK_CashOutflows_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_CashOutflows_CashShifts_CashShiftId",
                        column: x => x.CashShiftId,
                        principalSchema: "ops",
                        principalTable: "CashShifts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashOutflows_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashOutflows_Users_RegisteredByUserId",
                        column: x => x.RegisteredByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashCutDenominations",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashCutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    IsBill = table.Column<bool>(type: "bit", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashCutDenominations", x => x.Id);
                    table.CheckConstraint("CK_CashCutDenominations_Quantity", "[Quantity] BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_CashCutDenominations_CashCuts_CashCutId",
                        column: x => x.CashCutId,
                        principalSchema: "ops",
                        principalTable: "CashCuts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CashCutDenominations_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashCutOutflows",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashCutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsSupplyPurchase = table.Column<bool>(type: "bit", nullable: false),
                    Concept = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    RegisteredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RegisteredByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    AtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashCutOutflows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashCutOutflows_CashCuts_CashCutId",
                        column: x => x.CashCutId,
                        principalSchema: "ops",
                        principalTable: "CashCuts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CashCutOutflows_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CashShiftId",
                schema: "core",
                table: "Payments",
                column: "CashShiftId",
                filter: "[CashShiftId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CashCutDenominations_CashCutId_Value_IsBill",
                schema: "ops",
                table: "CashCutDenominations",
                columns: new[] { "CashCutId", "Value", "IsBill" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashCutDenominations_PropertyId",
                schema: "ops",
                table: "CashCutDenominations",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCutOutflows_CashCutId",
                schema: "ops",
                table: "CashCutOutflows",
                column: "CashCutId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCutOutflows_PropertyId",
                schema: "ops",
                table: "CashCutOutflows",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_CountedByUserId",
                schema: "ops",
                table: "CashCuts",
                column: "CountedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_PropertyId_Code",
                schema: "ops",
                table: "CashCuts",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_PropertyId_CommandId",
                schema: "ops",
                table: "CashCuts",
                columns: new[] { "PropertyId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_PropertyId_CreatedAtUtc",
                schema: "ops",
                table: "CashCuts",
                columns: new[] { "PropertyId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_ReceivedByUserId",
                schema: "ops",
                table: "CashCuts",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_RecordedByUserId",
                schema: "ops",
                table: "CashCuts",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_CashCuts_OneFinal",
                schema: "ops",
                table: "CashCuts",
                column: "CashShiftId",
                unique: true,
                filter: "[Type] = 'final'");

            migrationBuilder.CreateIndex(
                name: "IX_CashOutflows_CashShiftId_AtUtc",
                schema: "ops",
                table: "CashOutflows",
                columns: new[] { "CashShiftId", "AtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashOutflows_PropertyId_CommandId",
                schema: "ops",
                table: "CashOutflows",
                columns: new[] { "PropertyId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashOutflows_RegisteredByUserId",
                schema: "ops",
                table: "CashOutflows",
                column: "RegisteredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashShifts_OpenedByUserId",
                schema: "ops",
                table: "CashShifts",
                column: "OpenedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashShifts_PropertyId_Code",
                schema: "ops",
                table: "CashShifts",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashShifts_PropertyId_CommandId",
                schema: "ops",
                table: "CashShifts",
                columns: new[] { "PropertyId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CashShifts_OneOpen",
                schema: "ops",
                table: "CashShifts",
                column: "PropertyId",
                unique: true,
                filter: "[Status] = 'open'");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_CashShifts_CashShiftId",
                schema: "core",
                table: "Payments",
                column: "CashShiftId",
                principalSchema: "ops",
                principalTable: "CashShifts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_CashShifts_CashShiftId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "CashCutDenominations",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "CashCutOutflows",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "CashOutflows",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "CashCuts",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "CashShifts",
                schema: "ops");

            migrationBuilder.DropIndex(
                name: "IX_Payments_CashShiftId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CashShiftId",
                schema: "core",
                table: "Payments");
        }
    }
}
