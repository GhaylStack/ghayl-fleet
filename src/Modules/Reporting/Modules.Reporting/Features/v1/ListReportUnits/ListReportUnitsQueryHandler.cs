using GhaylFleet.Modules.Reporting.Contracts;
using GhaylFleet.Modules.Reporting.Contracts.v1;
using Mediator;

namespace GhaylFleet.Modules.Reporting.Features.v1.ListReportUnits;

public sealed class ListReportUnitsQueryHandler(ReportService service) : IQueryHandler<ListReportUnitsQuery, List<ReportUnit>>
{
    public async ValueTask<List<ReportUnit>> Handle(ListReportUnitsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await service.UnitsAsync(query.Id, cancellationToken).ConfigureAwait(false);
    }
}