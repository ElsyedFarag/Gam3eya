using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupMembersReport
{
    public record ExportGroupMembersReportQuery(
        Guid GroupId,
        Guid? MemberId,
        GroupMemberStatus? Status,
        ReportExportFileFormat Format) : IRequest<ReportExportFile>;

    public class ExportGroupMembersReportQueryHandler
        : IRequestHandler<ExportGroupMembersReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportGroupMembersReportQueryHandler(
            IMediator mediator,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IReportExportService exportService)
        {
            _mediator = mediator;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _exportService = exportService;
        }

        public async Task<ReportExportFile> Handle(
            ExportGroupMembersReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(
                new GetGroupMembersReportQuery(request.GroupId, request.MemberId, request.Status),
                cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken);
            var currency = group?.Currency.ToString();

            var table = new ReportExportTable(
                Title: null,
                Headers: ["الاسم", "الدور", "الحالة", "ترتيب الاستلام", "تاريخ الانضمام", "القسط", "المستحق", "المدفوع", "المتبقي", "أقساط متأخرة", "استلم صرفه؟"],
                Rows: report.Members.Select(m => (IReadOnlyList<string>)
                [
                    ReportExportFormat.NameOrDash(m.FirstName, m.LastName),
                    m.Role,
                    ReportExportFormat.Status(m.Status),
                    m.CollectionOrder.ToString(),
                    ReportExportFormat.Date(m.JoinDate),
                    ReportExportFormat.Money(m.ContributionAmount, currency),
                    ReportExportFormat.Money(m.TotalDue, currency),
                    ReportExportFormat.Money(m.TotalPaid, currency),
                    ReportExportFormat.Money(m.TotalOutstanding, currency),
                    m.OverdueInstallmentsCount.ToString(),
                    ReportExportFormat.YesNo(m.HasReceivedPayout),
                ]).ToList(),
                RightAlignColumns: [false, false, false, true, false, true, true, true, true, true, false]);

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"تقرير الأعضاء — {group?.Name}",
                Subtitle: $"إجمالي الأعضاء: {report.TotalCount}",
                Summary: [new ReportExportSummaryLine("إجمالي الأعضاء", report.TotalCount.ToString())],
                Tables: [table],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"members-report-{request.GroupId}");
        }
    }
}
