using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NEXFIX.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_users_CompanyId_NormalizedEmail",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_NormalizedEmail",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_user_roles_RoleName",
                table: "user_roles");

            migrationBuilder.CreateTable(
                name: "devices",
                columns: table => new
                {
                    DeviceId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CustomerId = table.Column<int>(type: "integer", nullable: false),
                    DeviceType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Brand = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ProblemDescription = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_devices", x => x.DeviceId);
                    table.ForeignKey(
                        name: "FK_devices_customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "customers",
                        principalColumn: "CustomerId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 1,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 2,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 3,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 4,
                column: "Description",
                value: null);

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 5,
                column: "Description",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_users_CompanyId_Email",
                table: "users",
                columns: new[] { "CompanyId", "Email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_devices_CustomerId",
                table: "devices",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_devices_SerialNumber",
                table: "devices",
                column: "SerialNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "devices");

            migrationBuilder.DropIndex(
                name: "IX_users_CompanyId_Email",
                table: "users");

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 1,
                column: "Description",
                value: "Manages the entire NEXFIX system.");

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 2,
                column: "Description",
                value: "Manages one repair shop.");

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 3,
                column: "Description",
                value: "Manages daily shop operations.");

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 4,
                column: "Description",
                value: "Handles assigned repair jobs.");

            migrationBuilder.UpdateData(
                table: "user_roles",
                keyColumn: "RoleId",
                keyValue: 5,
                column: "Description",
                value: "Handles customers and repair reception.");

            migrationBuilder.CreateIndex(
                name: "IX_users_CompanyId_NormalizedEmail",
                table: "users",
                columns: new[] { "CompanyId", "NormalizedEmail" },
                unique: true,
                filter: "\"CompanyId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_users_NormalizedEmail",
                table: "users",
                column: "NormalizedEmail",
                unique: true,
                filter: "\"CompanyId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_user_roles_RoleName",
                table: "user_roles",
                column: "RoleName",
                unique: true);
        }
    }
}
