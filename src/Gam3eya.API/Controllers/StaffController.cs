using Gam3eya.API.Common;
using Gam3eya.Application.Features.StaffAccounts.Commands;
using Gam3eya.Application.Features.StaffAccounts.Dtos;
using Gam3eya.Application.Features.StaffAccounts.Queries;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers;

/// <summary>
/// Back-office team management: create staff accounts and hand out roles.
/// Every action is SuperAdmin-only (Permissions.StaffManage) - the class-level
/// policy is the enforcement, and each handler re-checks the same permission.
/// </summary>
[Route("api/admin/staff")]
[Authorize(Policy = Permissions.StaffManage)]
public class StaffController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public StaffController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StaffMemberDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStaff(CancellationToken cancellationToken)
        => Success(await _mediator.Send(new GetStaffMembersQuery(), cancellationToken), "Staff retrieved successfully.");

    /// <summary>The role catalog (Arabic labels, descriptions, permissions) for the "add / edit" forms.</summary>
    [HttpGet("roles")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StaffRoleInfo>>), StatusCodes.Status200OK)]
    public IActionResult GetRoles()
        => Success(StaffRoleCatalog.All(), "Staff roles retrieved successfully.");

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<CreateStaffResult>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateStaff([FromBody] CreateStaffRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CreateStaffCommand(request), cancellationToken);
        return CreatedResponse(
            result,
            result.InvitationEmailSent
                ? "تم إنشاء الحساب وإرسال رابط اختيار كلمة المرور."
                : "تم إنشاء الحساب لكن تعذّر إرسال الإيميل. استخدم \"إعادة إرسال الدعوة\".");
    }

    [HttpPut("{userId:guid}/roles")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetRoles(Guid userId, [FromBody] SetStaffRolesRequest request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new SetStaffRolesCommand(userId, request), cancellationToken);
        return Success("تم تحديث أدوار الموظف.", StatusCodes.Status200OK);
    }

    [HttpPost("{userId:guid}/resend-invitation")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ResendInvitation(Guid userId, CancellationToken cancellationToken)
    {
        await _mediator.Send(new ResendStaffInvitationCommand(userId), cancellationToken);
        return Success("تم إرسال الدعوة من جديد.", StatusCodes.Status200OK);
    }
}

/// <summary>
/// "What may I do?" for the admin UI. Open to ANY staff role (it only echoes the caller's own
/// roles/permissions); the UI uses it to show just the screens that person is allowed to open.
/// The server still enforces every permission on each endpoint - this is for display only.
/// </summary>
[Route("api/admin/access")]
[Authorize(Policy = Permissions.Staff)]
public class StaffAccessController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public StaffAccessController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<StaffAccessResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAccess(CancellationToken cancellationToken)
        => Success(await _mediator.Send(new GetMyStaffAccessQuery(), cancellationToken), "Access retrieved successfully.");
}
