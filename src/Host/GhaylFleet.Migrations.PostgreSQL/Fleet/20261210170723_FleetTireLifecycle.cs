using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class FleetTireLifecycle : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Tires",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SerialKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                StockIssueId = table.Column<Guid>(type: "uuid", nullable: true),
                ExternalReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                ActiveVehicleId = table.Column<Guid>(type: "uuid", nullable: true),
                ActivePosition = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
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
                table.PrimaryKey("PK_Tires", x => x.Id);
                table.UniqueConstraint("AK_Tires_TenantId_Id", x => new { x.TenantId, x.Id });
                table.CheckConstraint("CK_Tires_Position", "(\"ActiveVehicleId\" IS NULL AND \"ActivePosition\" IS NULL)\r\nOR (\"ActiveVehicleId\" IS NOT NULL AND \"ActivePosition\" IS NOT NULL\r\n    AND \"ActivePosition\" ~ '^[A-Z0-9][A-Z0-9-]{0,31}$')");
                table.CheckConstraint("CK_Tires_Provenance", "(\"StockIssueId\" IS NOT NULL AND \"ExternalReference\" IS NULL)\r\nOR (\"StockIssueId\" IS NULL AND \"ExternalReference\" IS NOT NULL AND btrim(\"ExternalReference\") <> '')");
                table.ForeignKey(
                    name: "FK_Tires_StockMovements_TenantId_StockIssueId",
                    columns: x => new { x.TenantId, x.StockIssueId },
                    principalSchema: "fleet",
                    principalTable: "StockMovements",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tires_Vehicles_TenantId_ActiveVehicleId",
                    columns: x => new { x.TenantId, x.ActiveVehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TireEvents",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                TireId = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                Action = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                PreviousPosition = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                NextPosition = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                TireRevision = table.Column<int>(type: "integer", nullable: false),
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
                table.PrimaryKey("PK_TireEvents", x => x.Id);
                table.CheckConstraint("CK_TireEvents_Change", "\"TireRevision\" > 1 AND\r\n((\"Action\" = 'install' AND \"PreviousPosition\" IS NULL AND \"NextPosition\" IS NOT NULL)\r\n OR (\"Action\" = 'rotate' AND \"PreviousPosition\" IS NOT NULL AND \"NextPosition\" IS NOT NULL\r\n    AND \"PreviousPosition\" <> \"NextPosition\")\r\n OR (\"Action\" = 'remove' AND \"PreviousPosition\" IS NOT NULL AND \"NextPosition\" IS NULL))");
                table.ForeignKey(
                    name: "FK_TireEvents_Tires_TenantId_TireId",
                    columns: x => new { x.TenantId, x.TireId },
                    principalSchema: "fleet",
                    principalTable: "Tires",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TireEvents_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TireEvents_WorkOrders_TenantId_WorkOrderId",
                    columns: x => new { x.TenantId, x.WorkOrderId },
                    principalSchema: "fleet",
                    principalTable: "WorkOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TireEvents_TenantId_TireId_TireRevision",
            schema: "fleet",
            table: "TireEvents",
            columns: new[] { "TenantId", "TireId", "TireRevision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TireEvents_TenantId_UnitId",
            schema: "fleet",
            table: "TireEvents",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_TireEvents_TenantId_VehicleId",
            schema: "fleet",
            table: "TireEvents",
            columns: new[] { "TenantId", "VehicleId" });

        migrationBuilder.CreateIndex(
            name: "IX_TireEvents_TenantId_WorkOrderId",
            schema: "fleet",
            table: "TireEvents",
            columns: new[] { "TenantId", "WorkOrderId" });

        migrationBuilder.CreateIndex(
            name: "IX_Tires_TenantId_ActiveVehicleId_ActivePosition",
            schema: "fleet",
            table: "Tires",
            columns: new[] { "TenantId", "ActiveVehicleId", "ActivePosition" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tires_TenantId_SerialKey",
            schema: "fleet",
            table: "Tires",
            columns: new[] { "TenantId", "SerialKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tires_TenantId_StockIssueId",
            schema: "fleet",
            table: "Tires",
            columns: new[] { "TenantId", "StockIssueId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tires_TenantId_UnitId",
            schema: "fleet",
            table: "Tires",
            columns: new[] { "TenantId", "UnitId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TireEvents",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Tires",
            schema: "fleet");
    }
}
