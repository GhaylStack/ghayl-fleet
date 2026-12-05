using GhaylFleet.Modules.Billing.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Billing.Contracts.v1.Wallets;

public sealed record GetMyWalletQuery : IQuery<WalletDto>;
