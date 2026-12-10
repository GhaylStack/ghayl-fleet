using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class MaintenanceTemplateLedger : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ServiceTemplates",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("PK_ServiceTemplates", x => x.Id);
                table.UniqueConstraint("AK_ServiceTemplates_TenantId_Id", x => new { x.TenantId, x.Id });
                table.CheckConstraint("CK_ServiceTemplates_Revision", "\"Revision\" > 0");
            });

        migrationBuilder.CreateTable(
            name: "ServiceTemplateVersions",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                IntervalDays = table.Column<int>(type: "integer", nullable: true),
                IntervalKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                IntervalEngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                BlocksOperation = table.Column<bool>(type: "boolean", nullable: false),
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
                table.PrimaryKey("PK_ServiceTemplateVersions", x => x.Id);
                table.UniqueConstraint("AK_ServiceTemplateVersions_TenantId_Id", x => new { x.TenantId, x.Id });
                table.CheckConstraint("CK_ServiceTemplateVersions_Days", "\"IntervalDays\" IS NULL OR \"IntervalDays\" BETWEEN 1 AND 36500");
                table.CheckConstraint("CK_ServiceTemplateVersions_Hours", "\"IntervalEngineHours\" IS NULL OR (\"IntervalEngineHours\" > 0 AND \"IntervalEngineHours\" <= 10000000)");
                table.CheckConstraint("CK_ServiceTemplateVersions_Interval", "\"IntervalDays\" IS NOT NULL OR \"IntervalKm\" IS NOT NULL OR \"IntervalEngineHours\" IS NOT NULL");
                table.CheckConstraint("CK_ServiceTemplateVersions_Km", "\"IntervalKm\" IS NULL OR (\"IntervalKm\" > 0 AND \"IntervalKm\" <= 100000000)");
                table.CheckConstraint("CK_ServiceTemplateVersions_Priority", "\"Priority\" IN ('low', 'normal', 'high', 'critical')");
                table.CheckConstraint("CK_ServiceTemplateVersions_Version", "\"Version\" > 0");
                table.ForeignKey(
                    name: "FK_ServiceTemplateVersions_ServiceTemplates_TenantId_TemplateId",
                    columns: x => new { x.TenantId, x.TemplateId },
                    principalSchema: "fleet",
                    principalTable: "ServiceTemplates",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MaintenanceRuleTemplateDecisions",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RuleId = table.Column<Guid>(type: "uuid", nullable: false),
                TemplateVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                RuleRevision = table.Column<int>(type: "integer", nullable: false),
                AfterOccurrenceSequence = table.Column<int>(type: "integer", nullable: false),
                Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                table.PrimaryKey("PK_MaintenanceRuleTemplateDecisions", x => x.Id);
                table.CheckConstraint("CK_MaintenanceRuleTemplateDecisions_Action", "\"Action\" IN ('copied', 'followed', 'advanced', 'detached')");
                table.CheckConstraint("CK_MaintenanceRuleTemplateDecisions_Revision", "\"RuleRevision\" > 0 AND \"AfterOccurrenceSequence\" >= 0");
                table.ForeignKey(
                    name: "FK_MaintenanceRuleTemplateDecisions_MaintenanceRules_TenantId_~",
                    columns: x => new { x.TenantId, x.RuleId },
                    principalSchema: "fleet",
                    principalTable: "MaintenanceRules",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MaintenanceRuleTemplateDecisions_ServiceTemplateVersions_Te~",
                    columns: x => new { x.TenantId, x.TemplateVersionId },
                    principalSchema: "fleet",
                    principalTable: "ServiceTemplateVersions",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRuleTemplateDecisions_TenantId_RuleId_RuleRevisi~",
            schema: "fleet",
            table: "MaintenanceRuleTemplateDecisions",
            columns: new[] { "TenantId", "RuleId", "RuleRevision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRuleTemplateDecisions_TenantId_TemplateVersionId",
            schema: "fleet",
            table: "MaintenanceRuleTemplateDecisions",
            columns: new[] { "TenantId", "TemplateVersionId" });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceRuleTemplateDecisions_TenantId_UnitId",
            schema: "fleet",
            table: "MaintenanceRuleTemplateDecisions",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ServiceTemplates_TenantId_UnitId",
            schema: "fleet",
            table: "ServiceTemplates",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ServiceTemplateVersions_TenantId_TemplateId_Version",
            schema: "fleet",
            table: "ServiceTemplateVersions",
            columns: new[] { "TenantId", "TemplateId", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ServiceTemplateVersions_TenantId_UnitId",
            schema: "fleet",
            table: "ServiceTemplateVersions",
            columns: new[] { "TenantId", "UnitId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MaintenanceRuleTemplateDecisions",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "ServiceTemplateVersions",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "ServiceTemplates",
            schema: "fleet");
    }
}
