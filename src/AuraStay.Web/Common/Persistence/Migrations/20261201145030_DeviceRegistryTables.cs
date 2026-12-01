using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DeviceRegistryTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Condition",
                schema: "ops",
                table: "LuggageTags",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "ok");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "ops",
                table: "LuggageTags",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "luggage");

            migrationBuilder.AddColumn<string>(
                name: "Material",
                schema: "ops",
                table: "LuggageTags",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Uid",
                schema: "ops",
                table: "LuggageTags",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            // IsActive solo distinguía «sirve» de «no sirve». Un tag apagado no
            // dice si se rompió o se perdió: pasa a dado de baja, que es lo
            // único seguro. Se convierte antes de borrar la columna.
            migrationBuilder.Sql("UPDATE [ops].[LuggageTags] SET [Condition] = 'retired' WHERE [IsActive] = 0;");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "ops",
                table: "LuggageTags");

            migrationBuilder.CreateTable(
                name: "FixedPlates",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LocationKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TargetPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FixedPlates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FixedPlates_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Peripherals",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Connection = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    Port = table.Column<int>(type: "int", nullable: true),
                    Station = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    LastProbeOk = table.Column<bool>(type: "bit", nullable: true),
                    LastHeartbeatAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UsageCount = table.Column<int>(type: "int", nullable: false),
                    UsageDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Peripherals", x => x.Id);
                    table.CheckConstraint("CK_Peripherals_Network", "[Connection] <> 'network' OR ([IpAddress] IS NOT NULL AND [Port] BETWEEN 1 AND 65535)");
                    table.CheckConstraint("CK_Peripherals_Usage", "[UsageCount] >= 0");
                    table.ForeignKey(
                        name: "FK_Peripherals_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTags_PropertyId_Uid",
                schema: "ops",
                table: "LuggageTags",
                columns: new[] { "PropertyId", "Uid" },
                unique: true,
                filter: "[Uid] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FixedPlates_PropertyId_Code",
                schema: "ops",
                table: "FixedPlates",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Peripherals_PropertyId",
                schema: "ops",
                table: "Peripherals",
                column: "PropertyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FixedPlates",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "Peripherals",
                schema: "ops");

            migrationBuilder.DropIndex(
                name: "IX_LuggageTags_PropertyId_Uid",
                schema: "ops",
                table: "LuggageTags");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "ops",
                table: "LuggageTags",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Las pulseras no existían antes de esta migración: se borran.
            // Cualquier tag que no esté bien pasa a apagado.
            migrationBuilder.Sql("DELETE FROM [ops].[LuggageTags] WHERE [Kind] = 'wristband';");
            migrationBuilder.Sql("UPDATE [ops].[LuggageTags] SET [IsActive] = 0 WHERE [Condition] <> 'ok';");

            migrationBuilder.DropColumn(
                name: "Condition",
                schema: "ops",
                table: "LuggageTags");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "ops",
                table: "LuggageTags");

            migrationBuilder.DropColumn(
                name: "Material",
                schema: "ops",
                table: "LuggageTags");

            migrationBuilder.DropColumn(
                name: "Uid",
                schema: "ops",
                table: "LuggageTags");
        }
    }
}
