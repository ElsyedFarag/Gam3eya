using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetMemberReport
{
    public record ExportMemberReportQuery(Guid MemberId, ReportExportFileFormat Format)
        : IRequest<ReportExportFile>;

    public class ExportMemberReportQueryHandler : IRequestHandler<ExportMemberReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportMemberReportQueryHandler(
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
            ExportMemberReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(new GetMemberReportQuery(request.MemberId), cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(report.GroupId, cancellationToken);
            var currency = group?.Currency.ToString();

            var summary = new List<ReportExportSummaryLine>
            {
                new("الدور", report.Role),
                new("الحالة", ReportExportFormat.Status(report.Status)),
                new("ترتيب الاستلام", report.CollectionOrder.ToString()),
                new("تاريخ الانضمام", ReportExportFormat.Date(report.JoinDate)),
                new("قيمة القسط", ReportExportFormat.Money(report.ContributionAmount, currency)),
                new("إجمالي الأقساط", report.TotalInstallments.ToString()),
                new("أقساط مدفوعة", report.PaidInstallmentsCount.ToString()),
                new("أقساط مدفوعة جزئيًا", report.PartiallyPaidInstallmentsCount.ToString()),
                new("أقساط متأخرة", report.OverdueInstallmentsCount.ToString()),
                new("أقساط معلّقة", report.PendingInstallmentsCount.ToString()),
                new("إجمالي المستحق", ReportExportFormat.Money(report.TotalDue, currency)),
                new("إجمالي المدفوع", ReportExportFormat.Money(report.TotalPaid, currency)),
                new("إجمالي المتبقي", ReportExportFormat.Money(report.TotalOutstanding, currency)),
                new("عدد الدفعات", report.PaymentsCount.ToString()),
                new("إجمالي قيمة الدفعات", ReportExportFormat.Money(report.TotalPaymentsAmount, currency)),
                new("استلم صرفه؟", ReportExportFormat.YesNo(report.HasReceivedPayout)),
            };

            if (report.HasReceivedPayout)
            {
                summary.Add(new ReportExportSummaryLine(
                    "قيمة الصرف", ReportExportFormat.Money(report.PayoutAmount ?? 0m, currency)));
                summary.Add(new ReportExportSummaryLine(
                    "تاريخ الصرف", ReportExportFormat.DateOrDash(report.PayoutDate)));
            }

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"تقرير العضو — {ReportExportFormat.NameOrDash(report.FirstName, report.LastName)}",
                Subtitle: $"الجمعية: {report.GroupName}",
                Summary: summary,
                Tables: [],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"member-report-{request.MemberId}");
        }
    }
}
