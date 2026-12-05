using GhaylFleet.Modules.Billing.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Billing.Contracts.v1.Invoices;

public sealed record GetInvoiceByIdQuery(Guid InvoiceId) : IQuery<InvoiceDto>;
