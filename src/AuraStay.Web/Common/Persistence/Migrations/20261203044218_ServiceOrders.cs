using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ServicesAmount",
                schema: "core",
                table: "Bookings",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "ServiceOrders",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CommandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Billing = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ScheduledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Total = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ChargeReference = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CancelReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DeliveredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceOrders", x => x.Id);
                    table.CheckConstraint("CK_ServiceOrders_Cancel", "([State] = 'cancelled' AND [CancelReason] IS NOT NULL AND [CancelledAtUtc] IS NOT NULL) OR ([State] <> 'cancelled' AND [CancelReason] IS NULL AND [CancelledAtUtc] IS NULL)");
                    table.CheckConstraint("CK_ServiceOrders_Charge", "[ChargeReference] IS NULL OR [State] = 'delivered'");
                    table.CheckConstraint("CK_ServiceOrders_Delivered", "([State] = 'delivered' AND [DeliveredAtUtc] IS NOT NULL) OR ([State] <> 'delivered' AND [DeliveredAtUtc] IS NULL)");
                    table.CheckConstraint("CK_ServiceOrders_Payment", "[PaymentId] IS NULL OR [State] = 'delivered'");
                    table.CheckConstraint("CK_ServiceOrders_Total", "[Total] >= 0");
                    table.ForeignKey(
                        name: "FK_ServiceOrders_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceOrders_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "core",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceOrders_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceOrders_Users_ClosedByUserId",
                        column: x => x.ClosedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceOrders_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceOrderLines",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogKey = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Area = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceOrderLines", x => x.Id);
                    table.CheckConstraint("CK_ServiceOrderLines_Price", "[UnitPrice] >= 0 AND [LineTotal] >= 0");
                    table.CheckConstraint("CK_ServiceOrderLines_Quantity", "[Quantity] BETWEEN 1 AND 20");
                    table.ForeignKey(
                        name: "FK_ServiceOrderLines_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceOrderLines_ServiceOrders_ServiceOrderId",
                        column: x => x.ServiceOrderId,
                        principalSchema: "ops",
                        principalTable: "ServiceOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrderLines_PropertyId",
                schema: "ops",
                table: "ServiceOrderLines",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrderLines_ServiceOrderId",
                schema: "ops",
                table: "ServiceOrderLines",
                column: "ServiceOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_BookingId_CreatedAtUtc",
                schema: "ops",
                table: "ServiceOrders",
                columns: new[] { "BookingId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_ClosedByUserId",
                schema: "ops",
                table: "ServiceOrders",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_CreatedByUserId",
                schema: "ops",
                table: "ServiceOrders",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_PaymentId",
                schema: "ops",
                table: "ServiceOrders",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_PropertyId_BookingId_CommandId",
                schema: "ops",
                table: "ServiceOrders",
                columns: new[] { "PropertyId", "BookingId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_PropertyId_Code",
                schema: "ops",
                table: "ServiceOrders",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_PropertyId_State",
                schema: "ops",
                table: "ServiceOrders",
                columns: new[] { "PropertyId", "State" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceOrderLines",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "ServiceOrders",
                schema: "ops");

            migrationBuilder.DropColumn(
                name: "ServicesAmount",
                schema: "core",
                table: "Bookings");
        }
    }
}
