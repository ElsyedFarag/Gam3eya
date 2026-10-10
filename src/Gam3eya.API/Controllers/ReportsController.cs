using Gam3eya.API.Common;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Application.Features.Reports.Queries.GetGroupFinancialReport;
using Gam3eya.Application.Features.Reports.Queries.GetGroupInstallmentsReport;
using Gam3eya.Application.Features.Reports.Queries.GetGroupMembersReport;
using Gam3eya.Application.Features.Reports.Queries.GetGroupOverdueReport;
using Gam3eya.Application.Features.Reports.Queries.GetGroupPayoutsReport;
using Gam3eya.Application.Features.Reports.Queries.GetGroupSummaryReport;
using Gam3eya.Application.Features.Reports.Queries.GetMemberReport;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/reports")]
    [Authorize]
    public class ReportsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public ReportsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>High-level snapshot: membership, cycle progress, totals.</summary>
        [HttpGet("groups/{groupId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<GroupSummaryReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupSummary(Guid groupId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGroupSummaryReportQuery(groupId), cancellationToken);

            return Success(result, "Group summary report retrieved successfully.");
        }

        /// <summary>Downloads the group summary report as a PDF or Excel file.</summary>
        [HttpGet("groups/{groupId:guid}/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportGroupSummary(
            Guid groupId,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(new ExportGroupSummaryReportQuery(groupId, format), cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }

        /// <summary>Money breakdown for a group, optionally windowed by from/to.</summary>
        [HttpGet("groups/{groupId:guid}/financial")]
        [ProducesResponseType(typeof(ApiResponse<GroupFinancialReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupFinancial(
            Guid groupId,
            [FromQuery] GroupFinancialReportQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGroupFinancialReportQuery(groupId, parameters.From, parameters.To),
                cancellationToken);

            return Success(result, "Group financial report retrieved successfully.");
        }

        /// <summary>Downloads the group financial report as a PDF or Excel file.</summary>
        [HttpGet("groups/{groupId:guid}/financial/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportGroupFinancial(
            Guid groupId,
            [FromQuery] GroupFinancialReportQueryParameters parameters,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(
                new ExportGroupFinancialReportQuery(groupId, parameters.From, parameters.To, format),
                cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }

        /// <summary>Per-member standing (due/paid/outstanding/overdue/payout) for a group.</summary>
        [HttpGet("groups/{groupId:guid}/members")]
        [ProducesResponseType(typeof(ApiResponse<GroupMembersReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupMembers(
            Guid groupId,
            [FromQuery] GroupMembersReportQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGroupMembersReportQuery(groupId, parameters.MemberId, parameters.Status),
                cancellationToken);

            return Success(result, "Group members report retrieved successfully.");
        }

        /// <summary>Downloads the group members report as a PDF or Excel file.</summary>
        [HttpGet("groups/{groupId:guid}/members/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportGroupMembers(
            Guid groupId,
            [FromQuery] GroupMembersReportQueryParameters parameters,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(
                new ExportGroupMembersReportQuery(groupId, parameters.MemberId, parameters.Status, format),
                cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }

        /// <summary>Installments listing/breakdown for a group.</summary>
        [HttpGet("groups/{groupId:guid}/installments")]
        [ProducesResponseType(typeof(ApiResponse<GroupInstallmentsReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupInstallments(
            Guid groupId,
            [FromQuery] GroupInstallmentsReportQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGroupInstallmentsReportQuery(
                    groupId, parameters.From, parameters.To, parameters.Status, parameters.MemberId),
                cancellationToken);

            return Success(result, "Group installments report retrieved successfully.");
        }

        /// <summary>Downloads the group installments report as a PDF or Excel file.</summary>
        [HttpGet("groups/{groupId:guid}/installments/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportGroupInstallments(
            Guid groupId,
            [FromQuery] GroupInstallmentsReportQueryParameters parameters,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(
                new ExportGroupInstallmentsReportQuery(
                    groupId, parameters.From, parameters.To, parameters.Status, parameters.MemberId, format),
                cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }

        /// <summary>Overdue-only installments view with DaysOverdue precomputed.</summary>
        [HttpGet("groups/{groupId:guid}/overdue")]
        [ProducesResponseType(typeof(ApiResponse<GroupOverdueReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupOverdue(
            Guid groupId,
            [FromQuery] GroupOverdueReportQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGroupOverdueReportQuery(groupId, parameters.MemberId),
                cancellationToken);

            return Success(result, "Group overdue report retrieved successfully.");
        }

        /// <summary>Downloads the group overdue report as a PDF or Excel file.</summary>
        [HttpGet("groups/{groupId:guid}/overdue/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportGroupOverdue(
            Guid groupId,
            [FromQuery] GroupOverdueReportQueryParameters parameters,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(
                new ExportGroupOverdueReportQuery(groupId, parameters.MemberId, format), cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }

        /// <summary>Payouts listing/breakdown for a group.</summary>
        [HttpGet("groups/{groupId:guid}/payouts")]
        [ProducesResponseType(typeof(ApiResponse<GroupPayoutsReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetGroupPayouts(
            Guid groupId,
            [FromQuery] GroupPayoutsReportQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetGroupPayoutsReportQuery(groupId, parameters.From, parameters.To, parameters.Status),
                cancellationToken);

            return Success(result, "Group payouts report retrieved successfully.");
        }

        /// <summary>Downloads the group payouts report as a PDF or Excel file.</summary>
        [HttpGet("groups/{groupId:guid}/payouts/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportGroupPayouts(
            Guid groupId,
            [FromQuery] GroupPayoutsReportQueryParameters parameters,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(
                new ExportGroupPayoutsReportQuery(groupId, parameters.From, parameters.To, parameters.Status, format),
                cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }

        /// <summary>Deep single-member report: installments, payments, payout status.</summary>
        [HttpGet("members/{memberId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<MemberReportResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMemberReport(Guid memberId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMemberReportQuery(memberId), cancellationToken);

            return Success(result, "Member report retrieved successfully.");
        }

        /// <summary>Downloads the single-member report as a PDF or Excel file.</summary>
        [HttpGet("members/{memberId:guid}/export")]
        [Produces("application/pdf", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ExportMemberReport(
            Guid memberId,
            [FromQuery] ReportExportFileFormat format,
            CancellationToken cancellationToken)
        {
            var file = await _mediator.Send(new ExportMemberReportQuery(memberId, format), cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        }
    }
}
