using Gam3eya.Contracts.Options;
using MediatR;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Notifications.Queries.GetVapidPublicKey
{
    /// <summary>
    /// Serves VapidSettings:PublicKey from server config rather than
    /// baking it into the frontend build (the way VITE_API_BASE_URL is) -
    /// this value can then be rotated by changing configuration alone,
    /// with no frontend rebuild/redeploy required.
    /// </summary>
    public record GetVapidPublicKeyQuery : IRequest<string>;

    public class GetVapidPublicKeyQueryHandler : IRequestHandler<GetVapidPublicKeyQuery, string>
    {
        private readonly VapidSettings _vapidSettings;

        public GetVapidPublicKeyQueryHandler(IOptions<VapidSettings> vapidSettings)
        {
            _vapidSettings = vapidSettings.Value;
        }

        public Task<string> Handle(GetVapidPublicKeyQuery request, CancellationToken cancellationToken)
            => Task.FromResult(_vapidSettings.PublicKey);
    }
}
