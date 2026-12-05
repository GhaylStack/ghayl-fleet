using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Modules.Billing.Contracts.Dtos;
using GhaylFleet.Modules.Billing.Contracts.v1.Invoices;
using GhaylFleet.Modules.Billing.Data;
using GhaylFleet.Modules.Billing.Localization;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Billing.Features.v1.Invoices.GetInvoiceById;

public sealed class GetInvoiceByIdQueryHandler(
    BillingDbContext dbContext,
    IMultiTenantContextAccessor<AppTenantInfo> tenantAccessor)
    : IQueryHandler<GetInvoiceByIdQuery, InvoiceDto>
{
    public async ValueTask<InvoiceDto> Handle(GetInvoiceByIdQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // BillingDbContext isn't tenant-filtered (raw DbContext for cross-tenant admin visibility): root
        // reads any invoice by id; a tenant caller is pinned to its own so it can't read another's. Mirrors GetSubscriptionQueryHandler.
        var callerTenantId = tenantAccessor.MultiTenantContext?.TenantInfo?.Id
            ?? throw new UnauthorizedException("Tenant context is required.").Localized("Error.TenantContextRequired");
        var isRoot = callerTenantId == MultitenancyConstants.Root.Id;

        var invoice = await dbContext.Invoices.AsNoTracking()
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(
                i => i.Id == query.InvoiceId && (isRoot || i.TenantId == callerTenantId),
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new NotFoundException($"Invoice {query.InvoiceId} not found.")
                .Localized<BillingResources>("Billing.InvoiceNotFound", query.InvoiceId);

        return invoice.ToDto();
    }
}
