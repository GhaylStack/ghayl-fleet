using System.Globalization;
using System.Resources;

namespace GhaylFleet.Modules.Fleet.Localization;

// A marker for the module resource catalog consumed by the shared exception handler.
internal sealed class FleetResources { public FleetResources() { } }

internal static class FleetMessages
{
    private static readonly ResourceManager Resources = new(typeof(FleetResources));
    internal static string Format(string key, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key, arguments);
    internal static string Key(string message) => message switch
    {
        "Invalid organization lookup permission." => "Fleet.LookupPermissionInvalid",
        "Fleet record is unavailable." => "Fleet.RecordMissing",
        "The end must be after the start and the period cannot exceed 366 days." => "Fleet.PeriodInvalid",
        "This record changed. Refresh it before trying again." => "Fleet.StaleRevision",
        "The odometer reading cannot decrease." => "Fleet.OdometerDecrease",
        "This action is not available in the record's current state." => "Fleet.InvalidState",
        "The vehicle must be technically ready before dispatch." => "Fleet.VehicleNotReady",
        "Vehicle documents must remain valid for the entire trip." => "Fleet.DocumentsExpired",
        "The driver must be active with a licence valid for the entire trip." => "Fleet.DriverUnavailable",
        "A stock adjustment must have a non-zero quantity." => "Fleet.AdjustmentInvalid",
        "There is not enough stock for this movement." => "Fleet.InsufficientStock",
        "Vehicle year is outside the allowed range." => "Fleet.VehicleYearInvalid",
        "Seats are outside the allowed range." => "Fleet.SeatsInvalid",
        "An inspection requires between 1 and 100 checklist items." => "Fleet.InspectionItemsInvalid",
        "Inspection items cannot be empty." => "Fleet.InspectionItemMissing",
        "Explain each failed inspection item." => "Fleet.InspectionDefectNotesRequired",
        "At least one inspection item must be checked." => "Fleet.InspectionUnchecked",
        "A retired vehicle cannot receive a new work order." => "Fleet.RetiredWorkOrder",
        "Finish the in-progress trip before starting workshop service." => "Fleet.TripBlocksServiceStart",
        "A safety check is required to close blocking maintenance." => "Fleet.SafetyCheckRequired",
        "Finish the in-progress trip before completing workshop service." => "Fleet.TripBlocksServiceComplete",
        "Repair and safety-check inspection defects before closing their work order." => "Fleet.SafetyOrderCannotCancel",
        "A work order with issued parts must be completed to preserve its cost history." => "Fleet.IssuedPartsRequireCompletion",
        "A blocking inspection defect requires a work order so its repair can be verified." => "Fleet.BlockingDefectRequiresWorkOrder",
        "A retired vehicle cannot be inspected for active operation." => "Fleet.RetiredInspection",
        "Set a date, odometer, or engine-hour threshold for this service." => "Fleet.ServiceThresholdRequired",
        "A retired vehicle cannot receive a new service plan." => "Fleet.RetiredServicePlan",
        "This service reminder was already completed." => "Fleet.ServiceAlreadyCompleted",
        "Temporary access must cover the entire trip period." => "Fleet.AssignmentDoesNotCoverTrip",
        "Page must be positive and pageSize must be between 1 and 200." => "Fleet.PageInvalid",
        "Use a three-letter currency code." => "Fleet.CurrencyInvalid",
        "Time zone is not supported." => "Fleet.TimeZoneInvalid",
        "Reminder days must be between 1 and 365." => "Fleet.ReminderDaysInvalid",
        "Currency cannot change after financial entries exist. Export and migrate monetary data explicitly." => "Fleet.CurrencyLocked",
        "A new trip must end in the future." => "Fleet.TripEndPast",
        "The requested trip period has already ended." => "Fleet.RequestPeriodEnded",
        "The trip period has already ended." => "Fleet.TripPeriodEnded",
        "The vehicle or driver is already scheduled during this period." => "Fleet.ScheduleConflict",
        "The trip's scheduled start has not arrived." => "Fleet.TripTooEarly",
        "The scheduled trip period has ended. Create a new trip with the correct period." => "Fleet.TripExpired",
        "Assign a vehicle first." => "Fleet.VehicleRequired",
        "The vehicle or driver is still on another trip." => "Fleet.ResourceInProgress",
        "The vehicle has an unresolved safety restriction." => "Fleet.VehicleSafetyBlocked",
        "The vehicle is assigned to another unit during this trip." => "Fleet.AssignmentConflict",
        "Assign a driver before scheduling this trip." => "Fleet.DriverRequired",
        "Engine hours cannot decrease." => "Fleet.EngineHoursDecrease",
        "Resolve blocking maintenance and failed safety inspections before marking the vehicle ready." => "Fleet.SafetyBlocksReady",
        "Return active assignments and finish or cancel scheduled trips before changing the owner." => "Fleet.OwnerChangeBlocked",
        "An in-progress trip must be completed before retiring its vehicle." => "Fleet.RetirementBlocked",
        "The vehicle code or registration already exists in this workspace." => "Fleet.VehicleDuplicate",
        "Email address is invalid." => "Fleet.EmailInvalid",
        "Licence expiry is outside the allowed range." => "Fleet.LicenceExpiryInvalid",
        "The licence number already exists in this workspace." => "Fleet.LicenceDuplicate",
        "Finish or cancel this driver's scheduled trips before changing the unit." => "Fleet.DriverUnitChangeBlocked",
        "A temporary assignment must have a different beneficiary from the owner." => "Fleet.BeneficiaryInvalid",
        "A new assignment must end in the future." => "Fleet.AssignmentEndPast",
        "A retired vehicle cannot be assigned." => "Fleet.RetiredAssignment",
        "This vehicle already has an overlapping temporary assignment." => "Fleet.AssignmentOverlap",
        "Existing trips conflict with the temporary assignment." => "Fleet.TripsBlockAssignment",
        "The assignment was already returned." => "Fleet.AssignmentAlreadyReturned",
        "Finish or cancel the beneficiary's active trips before returning this assignment." => "Fleet.TripsBlockReturn",
        "Import between 1 and 500 vehicles at a time." => "Fleet.ImportSizeInvalid",
        "Vehicle row is missing." => "Fleet.ImportRowMissing",
        "Duplicate code or registration in the import." => "Fleet.ImportDuplicate",
        "Reports require an ordered date range of at most 367 days." => "Fleet.ReportRangeInvalid",
        "Narrow the organizational scope before exporting more than 50,000 vehicles." => "Fleet.ExportTooLarge",
        "A retired vehicle cannot receive new fuel entries." => "Fleet.RetiredFuel",
        "A charging transaction identifier is required." => "Fleet.ChargingTransactionRequired",
        "This charging transaction identifier is already in use." => "Fleet.ChargingTransactionConflict",
        "Only electric and hybrid vehicles can receive charging entries." => "Fleet.ChargingVehicleIneligible",
        "A retired vehicle cannot receive new charging entries." => "Fleet.RetiredCharging",
        "Charging times must be valid past or present dates." => "Fleet.ChargingTimesInvalid",
        "Charging currency must match the workspace currency." => "Fleet.ChargingCurrencyMismatch",
        "Recorded charging currencies do not match the workspace currency." => "Fleet.ChargingLedgerCurrencyMismatch",
        "Enter the total charging cost, including zero for free charging." => "Fleet.ChargingCostRequired",
        "Liquid-fuel entries do not apply to electric vehicles." => "Fleet.ElectricFuelInvalid",
        "Fuel date must be a valid past or present date." => "Fleet.FuelDateInvalid",
        "Fuel type must match the vehicle." => "Fleet.FuelTypeMismatch",
        "The odometer conflicts with adjacent fuel readings." => "Fleet.FuelOdometerConflict",
        "This fuel entry appears to have been recorded already." => "Fleet.FuelDuplicate",
        "The part SKU already exists in this workspace." => "Fleet.PartDuplicate",
        "The stock unit cannot change after movements are recorded." => "Fleet.StockUnitLocked",
        "Create a new stock record for another organizational unit to preserve movement access and history." => "Fleet.PartScopeLocked",
        "Only issue or return movements can be linked to a work order." => "Fleet.WorkOrderMovementInvalid",
        "Cannot return more parts than this work order received." => "Fleet.ReturnExceedsIssue",
        "Expense currency must match the workspace currency." => "Fleet.ExpenseCurrencyMismatch",
        "Expense date must be a valid past or present workspace date." => "Fleet.ExpenseDateInvalid",
        "A warranty's vehicle and part must belong to the same organizational scope." => "Fleet.WarrantyScopeMismatch",
        "Select the vehicle or part required by the warranty scope." => "Fleet.WarrantyTargetRequired",
        "Warranty dates must be valid and expiry cannot precede the start." => "Fleet.WarrantyDatesInvalid",
        "Set an expiry date or odometer limit for the warranty." => "Fleet.WarrantyLimitRequired",
        "An odometer warranty requires an associated vehicle." => "Fleet.WarrantyVehicleRequired",
        "Recorded expense currencies do not match the workspace currency. Review the ledger before reporting." => "Fleet.ExpenseLedgerCurrencyMismatch",
        "Expense filters require valid dates with the end on or after the start." => "Fleet.ExpenseFilterDatesInvalid",
        _ => "Fleet.InvalidState"
    };

    internal static object Field(string field)
    {
        string identifier = new(field.Where(char.IsLetterOrDigit).ToArray());
        return Enum.TryParse<FleetField>(identifier, true, out var value) ? value : field;
    }

    internal static string Render(GhaylFleet.Framework.Core.Exceptions.CustomException exception)
    {
        if (exception.MessageKey is null) return exception.Message;
        string? template = Resources.GetString(exception.MessageKey, CultureInfo.CurrentUICulture);
        if (template is null) return exception.Message;
        object[] arguments = exception.MessageArgs.Select(x => x is FleetField field
            ? Resources.GetString($"FleetField.{field}", CultureInfo.CurrentUICulture) ?? field.ToString() : x).ToArray();
        return string.Format(CultureInfo.InvariantCulture, template, arguments);
    }
}

internal enum FleetField
{
    VehicleCode,
    Registration,
    Make,
    Model,
    Odometer,
    EngineHours,
    Quantity,
    StockBalance,
    ChecklistLabel,
    WorkOrderTitle,
    Priority,
    EstimatedCost,
    ActualCost,
    CancellationReason,
    ServicePlanName,
    OdometerThreshold,
    EngineHourThreshold,
    WorkspaceMode,
    Currency,
    TimeZone,
    DistanceUnit,
    VolumeUnit,
    WorkspaceName,
    TripTitle,
    Origin,
    Destination,
    FuelLitres,
    TotalCost,
    LiquidFuelType,
    PartSku,
    PartName,
    StockUnit,
    ReorderPoint,
    UnitCost,
    StockMovement,
    MovementReason,
    DriverName,
    LicenceNumber,
    LicenceCategories,
    VehicleKind,
    FuelType,
    Ownership,
    TechnicalStatus,
    InspectionResult,
    MaintenanceRuleName,
    DistanceInterval,
    EngineHoursInterval,
    MaintenanceRuleStatus,
    ExpenseAmount,
    ExpenseCategory,
    WarrantyScope,
    WarrantyStatus,
    WarrantyOdometerLimit,
    WarrantyWarningDistance,
    WarrantyProvider,
    WarrantyTitle,
    FuelCardProvider,
    FuelCardReference,
    FuelCardOccurredAt,
    EnergyKwh,
    CorrectionReason,
}
