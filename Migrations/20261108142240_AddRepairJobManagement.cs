using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NEXFIX.Migrations
{
    /// <inheritdoc />
    public partial class AddRepairJobManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_users_CompanyId_Email",
                table: "users");

            migrationBuilder.CreateTable(
                name: "repair_jobs",
                columns: table => new
                {
                    RepairJobId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CompanyId = table.Column<int>(type: "integer", nullable: false),
                    CustomerId = table.Column<int>(type: "integer", nullable: false),
                    DeviceId = table.Column<int>(type: "integer", nullable: false),
                    JobNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ProblemReported = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Diagnosis = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EstimatedCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    FinalCost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    AssignedTechnicianId = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<int>(type: "integer", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpectedDeliveryAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_jobs", x => x.RepairJobId);
                    table.ForeignKey(
                        name: "FK_repair_jobs_companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "companies",
                        principalColumn: "CompanyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_jobs_customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "customers",
                        principalColumn: "CustomerId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_jobs_devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "devices",
                        principalColumn: "DeviceId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_jobs_users_AssignedTechnicianId",
                        column: x => x.AssignedTechnicianId,
                        principalTable: "users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_repair_jobs_users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_repair_jobs_AssignedTechnicianId",
                table: "repair_jobs",
                column: "AssignedTechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_jobs_CompanyId_JobNumber",
                table: "repair_jobs",
                columns: new[] { "CompanyId", "JobNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_repair_jobs_CreatedByUserId",
                table: "repair_jobs",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_jobs_CustomerId",
                table: "repair_jobs",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_jobs_DeviceId",
                table: "repair_jobs",
                column: "DeviceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "repair_jobs");

            migrationBuilder.DropIndex(
                name: "IX_users_CompanyId_NormalizedEmail",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_NormalizedEmail",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_user_roles_RoleName",
                table: "user_roles");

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
        }
    }
}
