using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class _20261210150958_ChargingSessionLedger : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChargingEvents",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                StartedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EndedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                StartOffsetMinutes = table.Column<int>(type: "integer", nullable: false),
                EndOffsetMinutes = table.Column<int>(type: "integer", nullable: false),
                EnergyKwh = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                TotalCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                table.PrimaryKey("PK_ChargingEvents", x => x.Id);
                table.UniqueConstraint("AK_ChargingEvents_TenantId_Id", x => new { x.TenantId, x.Id });
                table.CheckConstraint("CK_ChargingEvents_Cost", "\"TotalCost\" BETWEEN 0 AND 1000000000");
                table.CheckConstraint("CK_ChargingEvents_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                table.CheckConstraint("CK_ChargingEvents_Energy", "\"EnergyKwh\" > 0 AND \"EnergyKwh\" <= 1000000000");
                table.CheckConstraint("CK_ChargingEvents_Offsets", "\"StartOffsetMinutes\" BETWEEN -840 AND 840 AND \"EndOffsetMinutes\" BETWEEN -840 AND 840");
                table.CheckConstraint("CK_ChargingEvents_Period", "isfinite(\"StartedOnUtc\") AND isfinite(\"EndedOnUtc\") AND \"EndedOnUtc\" > \"StartedOnUtc\" AND \"EndedOnUtc\" - \"StartedOnUtc\" <= interval '366 days'");
                table.CheckConstraint("CK_ChargingEvents_Transaction", "\"TransactionId\" <> '00000000-0000-0000-0000-000000000000'::uuid");
                table.ForeignKey(
                    name: "FK_ChargingEvents_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ChargingRevisions",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                EventRevision = table.Column<int>(type: "integer", nullable: false),
                StartedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EndedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                StartOffsetMinutes = table.Column<int>(type: "integer", nullable: false),
                EndOffsetMinutes = table.Column<int>(type: "integer", nullable: false),
                EnergyKwh = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                TotalCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                table.PrimaryKey("PK_ChargingRevisions", x => x.Id);
                table.CheckConstraint("CK_ChargingRevisions_Cost", "\"TotalCost\" BETWEEN 0 AND 1000000000");
                table.CheckConstraint("CK_ChargingRevisions_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                table.CheckConstraint("CK_ChargingRevisions_Energy", "\"EnergyKwh\" > 0 AND \"EnergyKwh\" <= 1000000000");
                table.CheckConstraint("CK_ChargingRevisions_Offsets", "\"StartOffsetMinutes\" BETWEEN -840 AND 840 AND \"EndOffsetMinutes\" BETWEEN -840 AND 840");
                table.CheckConstraint("CK_ChargingRevisions_Period", "isfinite(\"StartedOnUtc\") AND isfinite(\"EndedOnUtc\") AND \"EndedOnUtc\" > \"StartedOnUtc\" AND \"EndedOnUtc\" - \"StartedOnUtc\" <= interval '366 days'");
                table.CheckConstraint("CK_ChargingRevisions_Reason", "(\"EventRevision\" = 1 AND \"Reason\" IS NULL) OR (\"EventRevision\" > 1 AND \"Reason\" IS NOT NULL AND btrim(\"Reason\") <> '')");
                table.ForeignKey(
                    name: "FK_ChargingRevisions_ChargingEvents_TenantId_EventId",
                    columns: x => new { x.TenantId, x.EventId },
                    principalSchema: "fleet",
                    principalTable: "ChargingEvents",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChargingEvents_TenantId_TransactionId",
            schema: "fleet",
            table: "ChargingEvents",
            columns: new[] { "TenantId", "TransactionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChargingEvents_TenantId_UnitId",
            schema: "fleet",
            table: "ChargingEvents",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ChargingEvents_TenantId_VehicleId_EndedOnUtc",
            schema: "fleet",
            table: "ChargingEvents",
            columns: new[] { "TenantId", "VehicleId", "EndedOnUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ChargingRevisions_TenantId_EventId_EventRevision",
            schema: "fleet",
            table: "ChargingRevisions",
            columns: new[] { "TenantId", "EventId", "EventRevision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ChargingRevisions_TenantId_UnitId",
            schema: "fleet",
            table: "ChargingRevisions",
            columns: new[] { "TenantId", "UnitId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChargingRevisions",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "ChargingEvents",
            schema: "fleet");
    }
}
