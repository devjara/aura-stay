using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffAccessTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AccessRoleId",
                schema: "auth",
                table: "Users",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InvitedAtUtc",
                schema: "auth",
                table: "Users",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PinHash",
                schema: "auth",
                table: "Users",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AccessRoles",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccessRoles_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuditEntries",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                    Module = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditEntries_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditEntries_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "AccessRoleGrants",
                schema: "auth",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Module = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CanView = table.Column<bool>(type: "bit", nullable: false),
                    CanEdit = table.Column<bool>(type: "bit", nullable: false),
                    CanCritical = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessRoleGrants", x => new { x.RoleId, x.Module });
                    table.CheckConstraint("CK_AccessRoleGrants_ViewFirst", "[CanView] = 1 OR ([CanEdit] = 0 AND [CanCritical] = 0)");
                    table.ForeignKey(
                        name: "FK_AccessRoleGrants_AccessRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "auth",
                        principalTable: "AccessRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_AccessRoleId",
                schema: "auth",
                table: "Users",
                column: "AccessRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AccessRoles_PropertyId_Name",
                schema: "auth",
                table: "AccessRoles",
                columns: new[] { "PropertyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AccessRoles_System",
                schema: "auth",
                table: "AccessRoles",
                column: "PropertyId",
                unique: true,
                filter: "[IsSystem] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_ActorUserId",
                schema: "auth",
                table: "AuditEntries",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_PropertyId_AtUtc",
                schema: "auth",
                table: "AuditEntries",
                columns: new[] { "PropertyId", "AtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_Users_AccessRoles_AccessRoleId",
                schema: "auth",
                table: "Users",
                column: "AccessRoleId",
                principalSchema: "auth",
                principalTable: "AccessRoles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Users_AccessRoles_AccessRoleId",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropTable(
                name: "AccessRoleGrants",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "AuditEntries",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "AccessRoles",
                schema: "auth");

            migrationBuilder.DropIndex(
                name: "IX_Users_AccessRoleId",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AccessRoleId",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "InvitedAtUtc",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PinHash",
                schema: "auth",
                table: "Users");
        }
    }
}
