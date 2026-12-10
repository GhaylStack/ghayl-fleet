using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class FleetOperationLedgers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddUniqueConstraint(
            name: "AK_StockMovements_TenantId_Id",
            schema: "fleet",
            table: "StockMovements",
            columns: new[] { "TenantId", "Id" });

        migrationBuilder.AddUniqueConstraint(
            name: "AK_Inspections_TenantId_Id",
            schema: "fleet",
            table: "Inspections",
            columns: new[] { "TenantId", "Id" });

        migrationBuilder.AddUniqueConstraint(
            name: "AK_FuelEntries_TenantId_Id",
            schema: "fleet",
            table: "FuelEntries",
            columns: new[] { "TenantId", "Id" });

        migrationBuilder.AddUniqueConstraint(
            name: "AK_FuelCardTransactions_TenantId_Id",
            schema: "fleet",
            table: "FuelCardTransactions",
            columns: new[] { "TenantId", "Id" });

        migrationBuilder.CreateTable(
            name: "FuelCardDecisions",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                EvidenceRevision = table.Column<int>(type: "integer", nullable: false),
                VehicleRevision = table.Column<int>(type: "integer", nullable: false),
                Sequence = table.Column<int>(type: "integer", nullable: false),
                PreviousDecisionId = table.Column<Guid>(type: "uuid", nullable: true),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewerId = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Action = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                Reason = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                State = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                FuelEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                FuelRevision = table.Column<int>(type: "integer", nullable: true),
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
                table.PrimaryKey("PK_FuelCardDecisions", x => x.Id);
                table.UniqueConstraint("AK_FuelCardDecisions_TenantId_EvidenceId_Id", x => new { x.TenantId, x.EvidenceId, x.Id });
                table.CheckConstraint("CK_FuelCardDecisions_Codes", "(\"Action\" = 'match' AND \"Reason\" = 'verified' AND \"State\" = 'matched') OR\r\n(\"Action\" = 'reject' AND \"Reason\" IN ('duplicate', 'unrelated', 'disputed') AND \"State\" = 'rejected') OR\r\n(\"Action\" = 'unmatch' AND \"Reason\" IN ('wrong-link', 'disputed') AND \"State\" = 'unmatched') OR\r\n(\"Action\" = 'correct' AND \"Reason\" = 'wrong-link' AND \"State\" = 'matched') OR\r\n(\"Action\" = 'correct' AND \"Reason\" = 'reopen' AND \"State\" = 'unmatched')");
                table.CheckConstraint("CK_FuelCardDecisions_Link", "((\"State\" = 'matched' AND \"FuelEntryId\" IS NOT NULL AND \"FuelRevision\" IS NOT NULL AND \"FuelRevision\" > 0)\r\nOR (\"State\" IN ('unmatched', 'rejected') AND \"FuelEntryId\" IS NULL AND \"FuelRevision\" IS NULL))");
                table.CheckConstraint("CK_FuelCardDecisions_Sequence", "\"Revision\" = 1 AND \"EvidenceRevision\" > 0 AND \"VehicleRevision\" > 0 AND\r\n((\"Sequence\" = 1 AND \"PreviousDecisionId\" IS NULL) OR\r\n (\"Sequence\" > 1 AND \"PreviousDecisionId\" IS NOT NULL AND \"PreviousDecisionId\" <> \"Id\"))");
                table.ForeignKey(
                    name: "FK_FuelCardDecisions_FuelCardDecisions_TenantId_EvidenceId_Pre~",
                    columns: x => new { x.TenantId, x.EvidenceId, x.PreviousDecisionId },
                    principalSchema: "fleet",
                    principalTable: "FuelCardDecisions",
                    principalColumns: new[] { "TenantId", "EvidenceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_FuelCardDecisions_FuelCardTransactions_TenantId_EvidenceId",
                    columns: x => new { x.TenantId, x.EvidenceId },
                    principalSchema: "fleet",
                    principalTable: "FuelCardTransactions",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_FuelCardDecisions_FuelEntries_TenantId_FuelEntryId",
                    columns: x => new { x.TenantId, x.FuelEntryId },
                    principalSchema: "fleet",
                    principalTable: "FuelEntries",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InspectionSyncReceipts",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                InspectionId = table.Column<Guid>(type: "uuid", nullable: false),
                Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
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
                table.PrimaryKey("PK_InspectionSyncReceipts", x => x.Id);
                table.ForeignKey(
                    name: "FK_InspectionSyncReceipts_Inspections_TenantId_InspectionId",
                    columns: x => new { x.TenantId, x.InspectionId },
                    principalSchema: "fleet",
                    principalTable: "Inspections",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseOrders",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Supplier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                SupplierReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                table.PrimaryKey("PK_PurchaseOrders", x => x.Id);
                table.UniqueConstraint("AK_PurchaseOrders_TenantId_Id", x => new { x.TenantId, x.Id });
                table.CheckConstraint("CK_PurchaseOrders_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                table.CheckConstraint("CK_PurchaseOrders_Status", "\"Status\" IN ('draft', 'approved', 'cancelled')");
            });

        migrationBuilder.CreateTable(
            name: "FuelCardReviewHeads",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                DecisionId = table.Column<Guid>(type: "uuid", nullable: false),
                FuelEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                table.PrimaryKey("PK_FuelCardReviewHeads", x => x.Id);
                table.ForeignKey(
                    name: "FK_FuelCardReviewHeads_FuelCardDecisions_TenantId_EvidenceId_D~",
                    columns: x => new { x.TenantId, x.EvidenceId, x.DecisionId },
                    principalSchema: "fleet",
                    principalTable: "FuelCardDecisions",
                    principalColumns: new[] { "TenantId", "EvidenceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_FuelCardReviewHeads_FuelEntries_TenantId_FuelEntryId",
                    columns: x => new { x.TenantId, x.FuelEntryId },
                    principalSchema: "fleet",
                    principalTable: "FuelEntries",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseOrderLines",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                PartId = table.Column<Guid>(type: "uuid", nullable: false),
                StockUnit = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                OrderedQuantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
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
                table.PrimaryKey("PK_PurchaseOrderLines", x => x.Id);
                table.UniqueConstraint("AK_PurchaseOrderLines_TenantId_OrderId_Id", x => new { x.TenantId, x.OrderId, x.Id });
                table.CheckConstraint("CK_PurchaseOrderLines_Price", "\"UnitPrice\" BETWEEN 0 AND 1000000000");
                table.CheckConstraint("CK_PurchaseOrderLines_Quantity", "\"OrderedQuantity\" > 0 AND \"OrderedQuantity\" <= 1000000000");
                table.ForeignKey(
                    name: "FK_PurchaseOrderLines_Parts_TenantId_PartId",
                    columns: x => new { x.TenantId, x.PartId },
                    principalSchema: "fleet",
                    principalTable: "Parts",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PurchaseOrderLines_PurchaseOrders_TenantId_OrderId",
                    columns: x => new { x.TenantId, x.OrderId },
                    principalSchema: "fleet",
                    principalTable: "PurchaseOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseOrderOperations",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                RequestFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                OrderRevision = table.Column<int>(type: "integer", nullable: false),
                LineId = table.Column<Guid>(type: "uuid", nullable: true),
                StockMovementId = table.Column<Guid>(type: "uuid", nullable: true),
                ReversedReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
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
                table.PrimaryKey("PK_PurchaseOrderOperations", x => x.Id);
                table.UniqueConstraint("AK_PurchaseOrderOperations_TenantId_OrderId_Id", x => new { x.TenantId, x.OrderId, x.Id });
                table.CheckConstraint("CK_PurchaseOrderOperations_Request", "\"RequestId\" <> '00000000-0000-0000-0000-000000000000'::uuid\r\nAND \"RequestFingerprint\" ~ '^[0-9A-F]{64}$' AND \"OrderRevision\" > 0");
                table.CheckConstraint("CK_PurchaseOrderOperations_Shape", "(\"Action\" IN ('created', 'approved', 'cancelled') AND \"LineId\" IS NULL AND \"Quantity\" IS NULL\r\n    AND \"StockMovementId\" IS NULL AND \"ReversedReceiptId\" IS NULL AND \"Reason\" IS NULL)\r\nOR\r\n(\"Action\" IN ('received', 'reversed') AND \"LineId\" IS NOT NULL AND \"Quantity\" IS NOT NULL\r\n    AND \"Quantity\" > 0 AND \"Quantity\" <= 1000000000 AND \"StockMovementId\" IS NOT NULL\r\n    AND ((\"Action\" = 'received' AND \"ReversedReceiptId\" IS NULL AND \"Reason\" IS NULL)\r\n        OR (\"Action\" = 'reversed' AND \"ReversedReceiptId\" IS NOT NULL AND \"Reason\" IS NOT NULL AND btrim(\"Reason\") <> '')))");
                table.ForeignKey(
                    name: "FK_PurchaseOrderOperations_PurchaseOrderLines_TenantId_OrderId~",
                    columns: x => new { x.TenantId, x.OrderId, x.LineId },
                    principalSchema: "fleet",
                    principalTable: "PurchaseOrderLines",
                    principalColumns: new[] { "TenantId", "OrderId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PurchaseOrderOperations_PurchaseOrderOperations_TenantId_Or~",
                    columns: x => new { x.TenantId, x.OrderId, x.ReversedReceiptId },
                    principalSchema: "fleet",
                    principalTable: "PurchaseOrderOperations",
                    principalColumns: new[] { "TenantId", "OrderId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PurchaseOrderOperations_PurchaseOrders_TenantId_OrderId",
                    columns: x => new { x.TenantId, x.OrderId },
                    principalSchema: "fleet",
                    principalTable: "PurchaseOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PurchaseOrderOperations_StockMovements_TenantId_StockMoveme~",
                    columns: x => new { x.TenantId, x.StockMovementId },
                    principalSchema: "fleet",
                    principalTable: "StockMovements",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardDecisions_TenantId_EvidenceId_PreviousDecisionId",
            schema: "fleet",
            table: "FuelCardDecisions",
            columns: new[] { "TenantId", "EvidenceId", "PreviousDecisionId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardDecisions_TenantId_EvidenceId_Sequence",
            schema: "fleet",
            table: "FuelCardDecisions",
            columns: new[] { "TenantId", "EvidenceId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardDecisions_TenantId_FuelEntryId",
            schema: "fleet",
            table: "FuelCardDecisions",
            columns: new[] { "TenantId", "FuelEntryId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardDecisions_TenantId_RequestId",
            schema: "fleet",
            table: "FuelCardDecisions",
            columns: new[] { "TenantId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardDecisions_TenantId_UnitId",
            schema: "fleet",
            table: "FuelCardDecisions",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardReviewHeads_TenantId_EvidenceId",
            schema: "fleet",
            table: "FuelCardReviewHeads",
            columns: new[] { "TenantId", "EvidenceId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardReviewHeads_TenantId_EvidenceId_DecisionId",
            schema: "fleet",
            table: "FuelCardReviewHeads",
            columns: new[] { "TenantId", "EvidenceId", "DecisionId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardReviewHeads_TenantId_FuelEntryId",
            schema: "fleet",
            table: "FuelCardReviewHeads",
            columns: new[] { "TenantId", "FuelEntryId" },
            unique: true,
            filter: "\"FuelEntryId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardReviewHeads_TenantId_UnitId",
            schema: "fleet",
            table: "FuelCardReviewHeads",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_InspectionSyncReceipts_TenantId_InspectionId",
            schema: "fleet",
            table: "InspectionSyncReceipts",
            columns: new[] { "TenantId", "InspectionId" });

        migrationBuilder.CreateIndex(
            name: "IX_InspectionSyncReceipts_TenantId_OperationId",
            schema: "fleet",
            table: "InspectionSyncReceipts",
            columns: new[] { "TenantId", "OperationId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InspectionSyncReceipts_TenantId_UnitId",
            schema: "fleet",
            table: "InspectionSyncReceipts",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderLines_TenantId_OrderId_PartId",
            schema: "fleet",
            table: "PurchaseOrderLines",
            columns: new[] { "TenantId", "OrderId", "PartId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderLines_TenantId_PartId",
            schema: "fleet",
            table: "PurchaseOrderLines",
            columns: new[] { "TenantId", "PartId" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderLines_TenantId_UnitId",
            schema: "fleet",
            table: "PurchaseOrderLines",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderOperations_TenantId_OrderId_LineId",
            schema: "fleet",
            table: "PurchaseOrderOperations",
            columns: new[] { "TenantId", "OrderId", "LineId" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderOperations_TenantId_OrderId_OrderRevision",
            schema: "fleet",
            table: "PurchaseOrderOperations",
            columns: new[] { "TenantId", "OrderId", "OrderRevision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderOperations_TenantId_OrderId_ReversedReceiptId",
            schema: "fleet",
            table: "PurchaseOrderOperations",
            columns: new[] { "TenantId", "OrderId", "ReversedReceiptId" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderOperations_TenantId_RequestId",
            schema: "fleet",
            table: "PurchaseOrderOperations",
            columns: new[] { "TenantId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderOperations_TenantId_StockMovementId",
            schema: "fleet",
            table: "PurchaseOrderOperations",
            columns: new[] { "TenantId", "StockMovementId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrderOperations_TenantId_UnitId",
            schema: "fleet",
            table: "PurchaseOrderOperations",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseOrders_TenantId_UnitId",
            schema: "fleet",
            table: "PurchaseOrders",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.Sql("""
            CREATE FUNCTION fleet.reject_fuel_card_history_change()
            RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION USING ERRCODE = '55000',
                    MESSAGE = 'Fuel-card evidence and decisions are append-only';
            END;
            $$;
            CREATE TRIGGER fleet_fuel_card_transactions_immutable
                BEFORE UPDATE OR DELETE ON fleet."FuelCardTransactions"
                FOR EACH ROW EXECUTE FUNCTION fleet.reject_fuel_card_history_change();
            CREATE TRIGGER fleet_fuel_card_decisions_immutable
                BEFORE UPDATE OR DELETE ON fleet."FuelCardDecisions"
                FOR EACH ROW EXECUTE FUNCTION fleet.reject_fuel_card_history_change();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER fleet_fuel_card_decisions_immutable ON fleet."FuelCardDecisions";
            DROP TRIGGER fleet_fuel_card_transactions_immutable ON fleet."FuelCardTransactions";
            DROP FUNCTION fleet.reject_fuel_card_history_change();
            """);

        migrationBuilder.DropTable(
            name: "FuelCardReviewHeads",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "InspectionSyncReceipts",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "PurchaseOrderOperations",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "FuelCardDecisions",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "PurchaseOrderLines",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "PurchaseOrders",
            schema: "fleet");

        migrationBuilder.DropUniqueConstraint(
            name: "AK_StockMovements_TenantId_Id",
            schema: "fleet",
            table: "StockMovements");

        migrationBuilder.DropUniqueConstraint(
            name: "AK_Inspections_TenantId_Id",
            schema: "fleet",
            table: "Inspections");

        migrationBuilder.DropUniqueConstraint(
            name: "AK_FuelEntries_TenantId_Id",
            schema: "fleet",
            table: "FuelEntries");

        migrationBuilder.DropUniqueConstraint(
            name: "AK_FuelCardTransactions_TenantId_Id",
            schema: "fleet",
            table: "FuelCardTransactions");
    }
}
