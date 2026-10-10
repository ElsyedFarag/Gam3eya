using Gam3eya.API.Common;
using Gam3eya.Application.Features.Dashboard.Dtos;
using Gam3eya.Application.Features.Dashboard.Queries.GetDashboard;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/dashboard")]
    [Authorize]
    public class DashboardController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public DashboardController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>
        /// Platform-wide stats for a global admin, or the same shape scoped
        /// to the groups the caller actually belongs to otherwise.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<DashboardResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetDashboardQuery(), cancellationToken);

            return Success(result, "Dashboard retrieved successfully.");
        }
    }
}
