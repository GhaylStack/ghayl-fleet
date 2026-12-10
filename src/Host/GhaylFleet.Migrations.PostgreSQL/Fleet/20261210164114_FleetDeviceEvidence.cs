using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class FleetDeviceEvidence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DeviceMappings",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InstallationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeviceId = table.Column<long>(type: "bigint", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                FromUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UntilUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PositionApprovalId = table.Column<Guid>(type: "uuid", nullable: true),
                DiagnosticsApprovalId = table.Column<Guid>(type: "uuid", nullable: true),
                RetentionPolicyId = table.Column<Guid>(type: "uuid", nullable: false),
                ReplacesId = table.Column<Guid>(type: "uuid", nullable: true),
                RevokedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Closure = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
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
                table.PrimaryKey("PK_DeviceMappings", x => x.Id);
                table.UniqueConstraint("AK_DeviceMappings_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_DeviceMappings_DeviceMappings_TenantId_ReplacesId",
                    columns: x => new { x.TenantId, x.ReplacesId },
                    principalSchema: "fleet",
                    principalTable: "DeviceMappings",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DeviceMappings_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DiagnosticCaptures",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MappingId = table.Column<Guid>(type: "uuid", nullable: false),
                MappingRevision = table.Column<int>(type: "integer", nullable: false),
                InstallationId = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                DeviceId = table.Column<long>(type: "bigint", nullable: false),
                ApprovalId = table.Column<Guid>(type: "uuid", nullable: false),
                RetentionPolicyId = table.Column<Guid>(type: "uuid", nullable: false),
                CaptureId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "C"),
                EarliestEventUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EventTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ProviderReceivedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FirstObservedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RecordedById = table.Column<Guid>(type: "uuid", nullable: false),
                ProfileDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SourceDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SnapshotJson = table.Column<string>(type: "text", nullable: false),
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
                table.PrimaryKey("PK_DiagnosticCaptures", x => x.Id);
                table.CheckConstraint("CK_DiagnosticCaptures_Identity", "\"Revision\" = 1 AND \"MappingRevision\" > 0 AND \"DeviceId\" > 0\r\nAND \"CaptureId\" ~ '^[A-Za-z0-9_.-]{1,100}$' AND \"ProfileDigest\" ~ '^[A-F0-9]{64}$'\r\nAND \"SourceDigest\" ~ '^[A-F0-9]{64}$'");
                table.CheckConstraint("CK_DiagnosticCaptures_Size", "octet_length(\"SnapshotJson\") BETWEEN 1 AND 131072");
                table.CheckConstraint("CK_DiagnosticCaptures_Time", "\"EarliestEventUtc\" <= \"EventTimeUtc\" AND \"EventTimeUtc\" <= \"ProviderReceivedUtc\"\r\nAND \"ProviderReceivedUtc\" <= \"FirstObservedUtc\" AND \"FirstObservedUtc\" < \"ExpiresUtc\"\r\nAND \"ExpiresUtc\" <= \"EarliestEventUtc\" + interval '8760 hours'");
                table.ForeignKey(
                    name: "FK_DiagnosticCaptures_DeviceMappings_TenantId_MappingId",
                    columns: x => new { x.TenantId, x.MappingId },
                    principalSchema: "fleet",
                    principalTable: "DeviceMappings",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DiagnosticCaptures_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceMappings_TenantId_InstallationId_DeviceId_UntilUtc",
            schema: "fleet",
            table: "DeviceMappings",
            columns: new[] { "TenantId", "InstallationId", "DeviceId", "UntilUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceMappings_TenantId_ReplacesId",
            schema: "fleet",
            table: "DeviceMappings",
            columns: new[] { "TenantId", "ReplacesId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeviceMappings_TenantId_UnitId",
            schema: "fleet",
            table: "DeviceMappings",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceMappings_TenantId_VehicleId_UntilUtc",
            schema: "fleet",
            table: "DeviceMappings",
            columns: new[] { "TenantId", "VehicleId", "UntilUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_DiagnosticCaptures_TenantId_ExpiresUtc",
            schema: "fleet",
            table: "DiagnosticCaptures",
            columns: new[] { "TenantId", "ExpiresUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_DiagnosticCaptures_TenantId_MappingId_EventTimeUtc",
            schema: "fleet",
            table: "DiagnosticCaptures",
            columns: new[] { "TenantId", "MappingId", "EventTimeUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_DiagnosticCaptures_TenantId_MappingId_MappingRevision_Captu~",
            schema: "fleet",
            table: "DiagnosticCaptures",
            columns: new[] { "TenantId", "MappingId", "MappingRevision", "CaptureId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DiagnosticCaptures_TenantId_UnitId",
            schema: "fleet",
            table: "DiagnosticCaptures",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_DiagnosticCaptures_TenantId_VehicleId",
            schema: "fleet",
            table: "DiagnosticCaptures",
            columns: new[] { "TenantId", "VehicleId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DiagnosticCaptures",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "DeviceMappings",
            schema: "fleet");
    }
}
