using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupOverdueReport
{
    public record ExportGroupOverdueReportQuery(
        Guid GroupId,
        Guid? MemberId,
        ReportExportFileFormat Format) : IRequest<ReportExportFile>;

    public class ExportGroupOverdueReportQueryHandler
        : IRequestHandler<ExportGroupOverdueReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportGroupOverdueReportQueryHandler(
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
            ExportGroupOverdueReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(
                new GetGroupOverdueReportQuery(request.GroupId, request.MemberId), cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken);
            var currency = group?.Currency.ToString();

            var summary = new List<ReportExportSummaryLine>
            {
                new("عدد الأقساط المتأخرة", report.OverdueCount.ToString()),
                new("عدد الأعضاء المتأثرين", report.AffectedMembersCount.ToString()),
                new("إجمالي المبلغ المتأخر", ReportExportFormat.Money(report.TotalOverdueAmount, currency)),
            };

            var table = new ReportExportTable(
                Title: null,
                Headers: ["الدورة", "العضو", "المبلغ", "المدفوع", "المتبقي", "تاريخ الاستحقاق", "أيام التأخير"],
                Rows: report.Items.Select(i => (IReadOnlyList<string>)
                [
                    $"#{i.CycleNumber}",
                    ReportExportFormat.NameOrDash(i.MemberFirstName, i.MemberLastName),
                    ReportExportFormat.Money(i.Amount, currency),
                    ReportExportFormat.Money(i.PaidAmount, currency),
                    ReportExportFormat.Money(i.RemainingAmount, currency),
                    ReportExportFormat.Date(i.DueDate),
                    i.DaysOverdue.ToString(),
                ]).ToList(),
                RightAlignColumns: [true, false, true, true, true, false, true]);

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"تقرير المتأخرات — {group?.Name}",
                Subtitle: $"عدد الأقساط المتأخرة: {report.OverdueCount}",
                Summary: summary,
                Tables: [table],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"overdue-report-{request.GroupId}");
        }
    }
}
