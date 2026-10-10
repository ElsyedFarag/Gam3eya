using Gam3eya.API.Common;
using Gam3eya.Application.Features.FeatureFlags.Commands;
using Gam3eya.Application.Features.FeatureFlags.Queries;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers;

[Route("api/feature-flags")]
[Authorize]
public class FeatureFlagsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public FeatureFlagsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Every flag evaluated for the signed-in user. The frontend calls this once and caches it.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyDictionary<string, bool>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetMyFeatureFlagsQuery(), cancellationToken);

        return Success(result, "Feature flags retrieved successfully.");
    }

    /// <summary>Raw configuration of every flag (admin screen).</summary>
    [HttpGet("admin")]
    [Authorize(Policy = Permissions.FeatureFlagsView)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<FeatureFlagResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetFeatureFlagsAdminQuery(), cancellationToken);

        return Success(result, "Feature flags retrieved successfully.");
    }

    /// <summary>Create or update a flag. SuperAdmin only (enforced in the handler); audited.</summary>
    [HttpPut("admin/{key}")]
    [Authorize(Policy = Permissions.FeatureFlagsManage)]
    [ProducesResponseType(typeof(ApiResponse<FeatureFlagResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Upsert(
        string key,
        [FromBody] UpsertFeatureFlagRequest body,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new UpsertFeatureFlagCommand(key, body.Description, body.IsEnabled, body.RolloutPercentage, body.AdminsOnly),
            cancellationToken);

        return Success(result, "Feature flag saved successfully.");
    }
}

public class UpsertFeatureFlagRequest
{
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public int RolloutPercentage { get; set; }
    public bool AdminsOnly { get; set; }
}
