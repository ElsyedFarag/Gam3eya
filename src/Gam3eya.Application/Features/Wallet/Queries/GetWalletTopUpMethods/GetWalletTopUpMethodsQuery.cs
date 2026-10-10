using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Options;
using MediatR;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Wallet.Queries.GetWalletTopUpMethods
{
    /// <summary>Which top-up methods are set up on this server - the frontend only ever offers these.</summary>
    public record GetWalletTopUpMethodsQuery : IRequest<IReadOnlyList<WalletTopUpMethodResponse>>;

    public class GetWalletTopUpMethodsQueryHandler
        : IRequestHandler<GetWalletTopUpMethodsQuery, IReadOnlyList<WalletTopUpMethodResponse>>
    {
        private readonly PaymobOptions _options;
        private readonly InstaPaySettings _instaPay;

        public GetWalletTopUpMethodsQueryHandler(IOptions<PaymobOptions> options, IOptions<InstaPaySettings> instaPay)
        {
            _options = options.Value;
            _instaPay = instaPay.Value;
        }

        public Task<IReadOnlyList<WalletTopUpMethodResponse>> Handle(
            GetWalletTopUpMethodsQuery request,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<WalletTopUpMethodResponse> methods = WalletTopUpMethods.Available(_options, _instaPay)
                .Select(m => new WalletTopUpMethodResponse(
                    m.ToString(),
                    WalletTopUpMethods.IsDeferred(m),
                    WalletTopUpMethods.ResolveFlow(_options, _instaPay, m)!.Value.ToString()))
                .ToList();

            return Task.FromResult(methods);
        }
    }
}
