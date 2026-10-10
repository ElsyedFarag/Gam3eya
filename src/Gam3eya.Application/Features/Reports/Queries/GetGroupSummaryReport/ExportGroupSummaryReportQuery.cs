using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupSummaryReport
{
    public record ExportGroupSummaryReportQuery(Guid GroupId, ReportExportFileFormat Format)
        : IRequest<ReportExportFile>;

    public class ExportGroupSummaryReportQueryHandler
        : IRequestHandler<ExportGroupSummaryReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportGroupSummaryReportQueryHandler(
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
            ExportGroupSummaryReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(new GetGroupSummaryReportQuery(request.GroupId), cancellationToken);

            var summary = new List<ReportExportSummaryLine>
            {
                new("الحالة", ReportExportFormat.Status(report.Status)),
                new("قيمة القسط", ReportExportFormat.Money(report.ContributionAmount, report.Currency)),
                new("دورية التحصيل", report.Frequency),
                new("تاريخ البدء", ReportExportFormat.Date(report.StartDate)),
                new("تاريخ الانتهاء", ReportExportFormat.DateOrDash(report.EndDate)),
                new("إجمالي الأعضاء", report.TotalMembers.ToString()),
                new("الأعضاء النشطون", report.ActiveMembers.ToString()),
                new("إجمالي الدورات", report.TotalCycles.ToString()),
                new("الدورات المكتملة", report.CompletedCycles.ToString()),
                new("نسبة الإنجاز", ReportExportFormat.Percent(report.CompletionPercentage)),
                new("إجمالي المحصّل", ReportExportFormat.Money(report.TotalCollected, report.Currency)),
                new("إجمالي المستحق المتبقي", ReportExportFormat.Money(report.TotalOutstanding, report.Currency)),
                new("إجمالي الصرفيات", ReportExportFormat.Money(report.TotalPayouts, report.Currency)),
                new("عدد الأقساط المتأخرة", report.OverdueInstallmentsCount.ToString()),
            };

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"ملخص الجمعية — {report.GroupName}",
                Subtitle: "لمحة عامة",
                Summary: summary,
                Tables: [],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"summary-report-{request.GroupId}");
        }
    }
}
