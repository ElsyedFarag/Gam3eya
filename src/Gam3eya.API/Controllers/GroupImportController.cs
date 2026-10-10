using Gam3eya.API.Common;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Import;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers;

/// <summary>
/// Bulk-create a group (and invite its members) from an Excel file.
/// Two steps by design: <c>preview</c> changes nothing and reports every
/// problem row by row; <c>commit</c> re-validates and creates everything or
/// nothing.
/// </summary>
[Route("api/admin/import/groups")]
[Authorize(Policy = Permissions.Staff)]
public class GroupImportController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly IGroupImportService _import;

    public GroupImportController(IMediator mediator, IGroupImportService import)
    {
        _mediator = mediator;
        _import = import;
    }

    [HttpGet("template")]
    [Authorize(Policy = Permissions.ImportManage)]
    public IActionResult Template() =>
        File(_import.BuildTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "gam3eya-group-import-template.xlsx");

    [HttpPost("preview")]
    [Authorize(Policy = Permissions.ImportManage)]
    [RequestSizeLimit(GroupImportLimits.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<GroupImportPreview>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Preview(IFormFile? file, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new PreviewGroupImportQuery(await ReadAsync(file, cancellationToken)), cancellationToken);
        return Success(result, "Import preview generated successfully.");
    }

    [HttpPost("commit")]
    [Authorize(Policy = Permissions.ImportManage)]
    [RequestSizeLimit(GroupImportLimits.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<GroupImportResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Commit(IFormFile? file, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CommitGroupImportCommand(await ReadAsync(file, cancellationToken)), cancellationToken);
        return Success(result, "تم إنشاء الجمعية وإرسال الدعوات.");
    }

    /// <summary>Copies at most one byte over the cap, so an oversized upload is rejected without buffering all of it.</summary>
    private static async Task<byte[]> ReadAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return Array.Empty<byte>();
        if (file.Length > GroupImportLimits.MaxFileBytes) return new byte[GroupImportLimits.MaxFileBytes + 1];

        using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream, cancellationToken);
        return stream.ToArray();
    }
}
