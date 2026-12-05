using System.Text.Json;
using GhaylFleet.Modules.Workflows.Contracts.v1;
using GhaylFleet.Modules.Workflows.Domain;

namespace GhaylFleet.Modules.Workflows.Features;

internal static class WorkflowProjection
{
    internal static DefinitionVersionDto Definition(WorkflowDefinition d) => new(d.Id, d.FamilyId, d.Version,
        d.UnitId, d.Name, d.PreventSelfApproval, d.Active, JsonSerializer.Deserialize<ApprovalStep[]>(d.StepsJson)!);

    internal static WorkflowRequestDto Request(WorkflowRequest r) => new(r.Id, r.VersionId, r.UnitId, r.RequesterId,
        r.Subject, r.SourceType, r.SourceId, r.Status, r.Step, r.Revision);
}
