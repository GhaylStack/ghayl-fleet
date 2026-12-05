using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class CompetitiveFleetOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Expenses",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                IncurredOn = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Vendor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Expenses", x => x.Id);
                table.CheckConstraint("CK_Expenses_Amount", "\"Amount\" > 0");
                table.CheckConstraint("CK_Expenses_Category", "\"Category\" IN ('insurance', 'registration', 'tolls', 'parking', 'lease', 'acquisition', 'other')");
                table.CheckConstraint("CK_Expenses_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                table.ForeignKey(
                    name: "FK_Expenses_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MaintenanceRules",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                IntervalDays = table.Column<int>(type: "integer", nullable: true),
                IntervalKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                IntervalEngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                NextDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                NextDueOdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                NextDueEngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                BlocksOperation = table.Column<bool>(type: "boolean", nullable: false),
                ActiveWorkOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                LastCompletedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastCompletedOdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                LastCompletedEngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                GeneratedCount = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaintenanceRules", x => x.Id);
                table.UniqueConstraint("AK_MaintenanceRules_TenantId_Id", x => new { x.TenantId, x.Id });
                table.CheckConstraint("CK_MaintenanceRules_Days", "(\"IntervalDays\" IS NULL AND \"NextDueDate\" IS NULL) OR (\"IntervalDays\" IS NOT NULL AND \"IntervalDays\" BETWEEN 1 AND 36500 AND \"NextDueDate\" IS NOT NULL)");
                table.CheckConstraint("CK_MaintenanceRules_GeneratedCount", "\"GeneratedCount\" >= 0");
                table.CheckConstraint("CK_MaintenanceRules_Hours", "(\"IntervalEngineHours\" IS NULL AND \"NextDueEngineHours\" IS NULL) OR (\"IntervalEngineHours\" IS NOT NULL AND \"NextDueEngineHours\" IS NOT NULL AND \"IntervalEngineHours\" > 0 AND \"NextDueEngineHours\" >= 0)");
                table.CheckConstraint("CK_MaintenanceRules_Interval", "\"IntervalDays\" IS NOT NULL OR \"IntervalKm\" IS NOT NULL OR \"IntervalEngineHours\" IS NOT NULL");
                table.CheckConstraint("CK_MaintenanceRules_Km", "(\"IntervalKm\" IS NULL AND \"NextDueOdometerKm\" IS NULL) OR (\"IntervalKm\" IS NOT NULL AND \"NextDueOdometerKm\" IS NOT NULL AND \"IntervalKm\" > 0 AND \"NextDueOdometerKm\" >= 0)");
                table.ForeignKey(
                    name: "FK_MaintenanceRules_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MaintenanceRules_WorkOrders_TenantId_ActiveWorkOrderId",
                    columns: x => new { x.TenantId, x.ActiveWorkOrderId },
                    principalSchema: "fleet",
                    principalTable: "WorkOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Warranties",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Scope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: true),
                PartId = table.Column<Guid>(type: "uuid", nullable: true),
                Provider = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                PolicyReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                OdometerLimitKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                WarningKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                CoverageNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Warranties", x => x.Id);
                table.CheckConstraint("CK_Warranties_Bound", "\"ExpiresOn\" IS NOT NULL OR \"OdometerLimitKm\" IS NOT NULL");
                table.CheckConstraint("CK_Warranties_DateRange", "\"ExpiresOn\" IS NULL OR \"ExpiresOn\" >= \"StartsOn\"");
                table.CheckConstraint("CK_Warranties_Odometer", "\"OdometerLimitKm\" IS NULL OR (\"OdometerLimitKm\" > 0 AND \"VehicleId\" IS NOT NULL)");
                table.CheckConstraint("CK_Warranties_Scope", "(\"Scope\" = 'vehicle' AND \"VehicleId\" IS NOT NULL AND \"PartId\" IS NULL) OR (\"Scope\" = 'part' AND \"PartId\" IS NOT NULL)");
                table.CheckConstraint("CK_Warranties_WarningKm", "\"WarningKm\" >= 0");
                table.ForeignKey(
                    name: "FK_Warranties_Parts_TenantId_PartId",
                    columns: x => new { x.TenantId, x.PartId },
                    principalSchema: "fleet",
                    principalTable: "Parts",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Warranties_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MaintenanceOccurrences",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RuleId = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                Sequence = table.Column<int>(type: "integer", nullable: false),
                ClosedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                CompletedOdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                CompletedEngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaintenanceOccurrences", x => x.Id);
                table.CheckConstraint("CK_MaintenanceOccurrences_Outcome", "(\"ClosedOnUtc\" IS NULL AND \"Outcome\" IS NULL) OR (\"ClosedOnUtc\" IS NOT NULL AND \"Outcome\" IS NOT NULL AND \"Outcome\" IN ('completed', 'cancelled'))");
                table.CheckConstraint("CK_MaintenanceOccurrences_Sequence", "\"Sequence\" > 0");
                table.ForeignKey(
                    name: "FK_MaintenanceOccurrences_MaintenanceRules_TenantId_RuleId",
                    columns: x => new { x.TenantId, x.RuleId },
                    principalSchema: "fleet",
                    principalTable: "MaintenanceRules",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MaintenanceOccurrences_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MaintenanceOccurrences_WorkOrders_TenantId_WorkOrderId",
                    columns: x => new { x.TenantId, x.WorkOrderId },
                    principalSchema: "fleet",
                    principalTable: "WorkOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Expenses_TenantId_Category_IncurredOn",
            schema: "fleet",
            table: "Expenses",
            columns: new[] { "TenantId", "Category", "IncurredOn" });

        migrationBuilder.CreateIndex(
            name: "IX_Expenses_TenantId_UnitId",
            schema: "fleet",
            table: "Expenses",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_Expenses_TenantId_VehicleId_IncurredOn",
            schema: "fleet",
            table: "Expenses",
            columns: new[] { "TenantId", "VehicleId", "IncurredOn" });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceOccurrences_TenantId_RuleId",
            schema: "fleet",
            table: "MaintenanceOccurrences",
            columns: new[] { "TenantId", "RuleId" },
            unique: true,
            filter: "\"ClosedOnUtc\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceOccurrences_TenantId_RuleId_Sequence",
            schema: "fleet",
            table: "MaintenanceOccurrences",
            columns: new[] { "TenantId", "RuleId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceOccurrences_TenantId_UnitId",
            schema: "fleet",
            table: "MaintenanceOccurrences",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceOccurrences_TenantId_VehicleId",
            schema: "fleet",
            table: "MaintenanceOccurrences",
            columns: new[] { "TenantId", "VehicleId" });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceOccurrences_TenantId_WorkOrderId",
            schema: "fleet",
            table: "MaintenanceOccurrences",
            columns: new[] { "TenantId", "WorkOrderId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRules_TenantId_ActiveWorkOrderId",
            schema: "fleet",
            table: "MaintenanceRules",
            columns: new[] { "TenantId", "ActiveWorkOrderId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRules_TenantId_Enabled_NextDueDate",
            schema: "fleet",
            table: "MaintenanceRules",
            columns: new[] { "TenantId", "Enabled", "NextDueDate" });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRules_TenantId_UnitId",
            schema: "fleet",
            table: "MaintenanceRules",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRules_TenantId_VehicleId",
            schema: "fleet",
            table: "MaintenanceRules",
            columns: new[] { "TenantId", "VehicleId" });

        migrationBuilder.CreateIndex(
            name: "IX_Warranties_TenantId_PartId",
            schema: "fleet",
            table: "Warranties",
            columns: new[] { "TenantId", "PartId" });

        migrationBuilder.CreateIndex(
            name: "IX_Warranties_TenantId_UnitId",
            schema: "fleet",
            table: "Warranties",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_Warranties_TenantId_VehicleId_ExpiresOn",
            schema: "fleet",
            table: "Warranties",
            columns: new[] { "TenantId", "VehicleId", "ExpiresOn" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Expenses",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "MaintenanceOccurrences",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Warranties",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "MaintenanceRules",
            schema: "fleet");
    }
}
