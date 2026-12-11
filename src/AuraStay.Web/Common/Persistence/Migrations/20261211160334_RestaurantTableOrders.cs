using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestaurantTableOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "BookingId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<Guid>(
                name: "TableCheckId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ReservationDietFlags",
                schema: "restaurant",
                columns: table => new
                {
                    RestaurantReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Seat = table.Column<int>(type: "int", nullable: false),
                    Flag = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservationDietFlags", x => new { x.RestaurantReservationId, x.Seat, x.Flag });
                    table.CheckConstraint("CK_ReservationDietFlags_Seat", "[Seat] >= 0");
                    table.ForeignKey(
                        name: "FK_ReservationDietFlags_RestaurantReservations_RestaurantReservationId",
                        column: x => x.RestaurantReservationId,
                        principalSchema: "restaurant",
                        principalTable: "RestaurantReservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TableChecks",
                schema: "restaurant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestaurantReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    TipCard = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    TipCash = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Billing = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ChargeReference = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TipPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TableChecks", x => x.Id);
                    table.CheckConstraint("CK_TableChecks_Amounts", "[Total] >= 0 AND [TipCard] >= 0 AND [TipCash] >= 0");
                    table.CheckConstraint("CK_TableChecks_CashTip", "[Billing] <> 'cash' OR [TipCard] = 0");
                    table.CheckConstraint("CK_TableChecks_RoomTip", "[Billing] <> 'room' OR [TipCard] = 0");
                    table.ForeignKey(
                        name: "FK_TableChecks_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "core",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableChecks_Payments_TipPaymentId",
                        column: x => x.TipPaymentId,
                        principalSchema: "core",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableChecks_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableChecks_RestaurantReservations_RestaurantReservationId",
                        column: x => x.RestaurantReservationId,
                        principalSchema: "restaurant",
                        principalTable: "RestaurantReservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableChecks_Users_ClosedByUserId",
                        column: x => x.ClosedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipPayouts",
                schema: "restaurant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CommandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    CashOutflowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegisteredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipPayouts", x => x.Id);
                    table.CheckConstraint("CK_TipPayouts_Total", "[Total] > 0");
                    table.ForeignKey(
                        name: "FK_TipPayouts_CashOutflows_CashOutflowId",
                        column: x => x.CashOutflowId,
                        principalSchema: "ops",
                        principalTable: "CashOutflows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TipPayouts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TipPayouts_Users_RegisteredByUserId",
                        column: x => x.RegisteredByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TableOrderLines",
                schema: "restaurant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestaurantReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Seat = table.Column<int>(type: "int", nullable: false),
                    DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TableCheckId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ServedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TableOrderLines", x => x.Id);
                    table.CheckConstraint("CK_TableOrderLines_Price", "[UnitPrice] >= 0");
                    table.CheckConstraint("CK_TableOrderLines_Quantity", "[Quantity] BETWEEN 1 AND 20");
                    table.CheckConstraint("CK_TableOrderLines_Seat", "[Seat] >= 1");
                    table.ForeignKey(
                        name: "FK_TableOrderLines_Dishes_DishId",
                        column: x => x.DishId,
                        principalSchema: "restaurant",
                        principalTable: "Dishes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TableOrderLines_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableOrderLines_RestaurantReservations_RestaurantReservationId",
                        column: x => x.RestaurantReservationId,
                        principalSchema: "restaurant",
                        principalTable: "RestaurantReservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableOrderLines_TableChecks_TableCheckId",
                        column: x => x.TableCheckId,
                        principalSchema: "restaurant",
                        principalTable: "TableChecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TableOrderLines_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipPayoutShares",
                schema: "restaurant",
                columns: table => new
                {
                    TipPayoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipPayoutShares", x => new { x.TipPayoutId, x.UserId });
                    table.CheckConstraint("CK_TipPayoutShares_Amount", "[Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_TipPayoutShares_TipPayouts_TipPayoutId",
                        column: x => x.TipPayoutId,
                        principalSchema: "restaurant",
                        principalTable: "TipPayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TipPayoutShares_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_TableCheckId",
                schema: "core",
                table: "Payments",
                column: "TableCheckId",
                filter: "[TableCheckId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Owner",
                schema: "core",
                table: "Payments",
                sql: "([BookingId] IS NOT NULL AND [TableCheckId] IS NULL) OR ([BookingId] IS NULL AND [TableCheckId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_TableChecks_ClosedByUserId",
                schema: "restaurant",
                table: "TableChecks",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TableChecks_PaymentId",
                schema: "restaurant",
                table: "TableChecks",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_TableChecks_PropertyId_ClosedAtUtc",
                schema: "restaurant",
                table: "TableChecks",
                columns: new[] { "PropertyId", "ClosedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TableChecks_PropertyId_Code",
                schema: "restaurant",
                table: "TableChecks",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TableChecks_RestaurantReservationId",
                schema: "restaurant",
                table: "TableChecks",
                column: "RestaurantReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_TableChecks_TipPaymentId",
                schema: "restaurant",
                table: "TableChecks",
                column: "TipPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_TableOrderLines_CreatedByUserId",
                schema: "restaurant",
                table: "TableOrderLines",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TableOrderLines_DishId",
                schema: "restaurant",
                table: "TableOrderLines",
                column: "DishId");

            migrationBuilder.CreateIndex(
                name: "IX_TableOrderLines_PropertyId",
                schema: "restaurant",
                table: "TableOrderLines",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_TableOrderLines_RestaurantReservationId_Seat",
                schema: "restaurant",
                table: "TableOrderLines",
                columns: new[] { "RestaurantReservationId", "Seat" });

            migrationBuilder.CreateIndex(
                name: "IX_TableOrderLines_TableCheckId",
                schema: "restaurant",
                table: "TableOrderLines",
                column: "TableCheckId",
                filter: "[TableCheckId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TipPayouts_CashOutflowId",
                schema: "restaurant",
                table: "TipPayouts",
                column: "CashOutflowId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipPayouts_PropertyId_CommandId",
                schema: "restaurant",
                table: "TipPayouts",
                columns: new[] { "PropertyId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipPayouts_PropertyId_ServiceDate",
                schema: "restaurant",
                table: "TipPayouts",
                columns: new[] { "PropertyId", "ServiceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TipPayouts_RegisteredByUserId",
                schema: "restaurant",
                table: "TipPayouts",
                column: "RegisteredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TipPayoutShares_UserId",
                schema: "restaurant",
                table: "TipPayoutShares",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_TableChecks_TableCheckId",
                schema: "core",
                table: "Payments",
                column: "TableCheckId",
                principalSchema: "restaurant",
                principalTable: "TableChecks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_TableChecks_TableCheckId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "ReservationDietFlags",
                schema: "restaurant");

            migrationBuilder.DropTable(
                name: "TableOrderLines",
                schema: "restaurant");

            migrationBuilder.DropTable(
                name: "TipPayoutShares",
                schema: "restaurant");

            migrationBuilder.DropTable(
                name: "TableChecks",
                schema: "restaurant");

            migrationBuilder.DropTable(
                name: "TipPayouts",
                schema: "restaurant");

            migrationBuilder.DropIndex(
                name: "IX_Payments_TableCheckId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Owner",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "TableCheckId",
                schema: "core",
                table: "Payments");

            migrationBuilder.AlterColumn<Guid>(
                name: "BookingId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
