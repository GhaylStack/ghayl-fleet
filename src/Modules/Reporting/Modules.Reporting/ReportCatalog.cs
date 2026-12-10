using System.Globalization;
using System.Resources;
using GhaylFleet.Modules.Reporting.Contracts;
using GhaylFleet.Modules.Reporting.Localization;

namespace GhaylFleet.Modules.Reporting;

internal static class ReportCatalog
{
    private static readonly ResourceManager Text = new(typeof(ReportingResources));
    internal static string Label(string key, CultureInfo culture) => Text.GetString(key, culture) ?? key;
    internal static ReportDefinition Describe(IReportDataProvider provider, CultureInfo culture, ReportingOptions options)
    {
        string id = provider.Id;
        (string[] filters, string schema) = id switch
        {
            "directory" => (new string[] { "status", "unitId" }, "user:text email:text roles:text accountActive:boolean unit:text"),
            "tickets" => (new string[] { "from", "to", "status", "priority", "unitId" }, "number:text status:enum priority:enum created:date responseDue:date responseAt:date responseStatus:enum responseEscalation:enum resolutionDue:date resolutionAt:date resolutionStatus:enum resolutionEscalation:enum"),
            "fleet-summary" => (new string[] { "from", "to", "unitId" }, "vehicleCode:text registration:text distanceKm:number fuelLitres:number fuelCost:number maintenanceCost:number currency:text from:text to:text"),
            "fleet-costs" => (new string[] { "from", "to", "vehicleId", "unitId" }, "vehicleCode:text registration:text currency:text distanceKm:number fuelCost:number maintenanceCost:number additionalExpenseCost:number totalCost:number costPerKm:number chargingEnergyKwh:number chargingCost:number from:text to:text"),
            "billing" => (new string[] { "from", "to" }, "year:number month:number item:text currency:text amount:number used:number limit:number"),
            _ => throw new InvalidOperationException("Missing report definition.")
        };
        var columns = schema.Split(' ').Select(pair => pair.Split(':')).Select(parts =>
            new ReportColumn(parts[0], Label(ColumnLabel(id, parts[0]), culture), parts[1])).ToArray();
        return new(id, Label(id, culture), Label(id + "Desc", culture), provider.Permissions, filters, columns,
            ["pdf", "xlsx", "csv", "print"], options.MaxPreviewSize, options.MaxExportRows);
    }
    private static string ColumnLabel(string id, string key) =>
        id is "fleet-summary" or "fleet-costs" && key is "currency" or "from" or "to" ? "fleet-" + key : key;

    internal static void Validate(ReportDefinition definition, ReportParameters p, bool export)
    {
        if (p.Page < 1 || p.Page > 100000 || p.PageSize < 1 || p.PageSize > definition.MaxPreviewSize ||
            (export && p.Page != 1) || p.From > p.To || p.To == DateOnly.MaxValue || p.UnitId == Guid.Empty)
            throw new ReportParameterException();
        if (p.VehicleId == Guid.Empty || (!definition.Filters.Contains("vehicleId") && p.VehicleId.HasValue) ||
            (!definition.Filters.Contains("unitId") && p.UnitId.HasValue) ||
            (!definition.Filters.Contains("from") && (p.From.HasValue || p.To.HasValue)) ||
            (p.Priority is not null && (definition.Id != "tickets" || p.Priority is not ("Low" or "Medium" or "High" or "Critical"))))
            throw new ReportParameterException();
        bool validStatus = p.Status is null || definition.Id switch
        {
            "directory" => p.Status is "Active" or "Inactive",
            "tickets" => p.Status is "Open" or "InProgress" or "Resolved" or "Closed",
            _ => false
        };
        if (!validStatus) throw new ReportParameterException();
    }
}