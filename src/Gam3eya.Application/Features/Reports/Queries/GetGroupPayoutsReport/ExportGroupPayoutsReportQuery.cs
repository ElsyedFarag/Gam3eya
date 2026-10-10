using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupPayoutsReport
{
    public record ExportGroupPayoutsReportQuery(
        Guid GroupId,
        DateTime? From,
        DateTime? To,
        PayoutStatus? Status,
        ReportExportFileFormat Format) : IRequest<ReportExportFile>;

    public class ExportGroupPayoutsReportQueryHandler
        : IRequestHandler<ExportGroupPayoutsReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportGroupPayoutsReportQueryHandler(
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
            ExportGroupPayoutsReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(
                new GetGroupPayoutsReportQuery(request.GroupId, request.From, request.To, request.Status),
                cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken);
            var currency = group?.Currency.ToString();

            var summary = new List<ReportExportSummaryLine>
            {
                new("إجمالي المصروف", ReportExportFormat.Money(report.TotalPaid, currency)),
                new("عدد المصروف", report.PaidCount.ToString()),
                new("إجمالي المعلّق", ReportExportFormat.Money(report.TotalPending, currency)),
                new("عدد المعلّق", report.PendingCount.ToString()),
                new("إجمالي الملغى", ReportExportFormat.Money(report.TotalCancelled, currency)),
                new("عدد الملغى", report.CancelledCount.ToString()),
            };

            var table = new ReportExportTable(
                Title: null,
                Headers: ["الدورة", "المستفيد", "المبلغ", "الحالة", "تاريخ الصرف"],
                Rows: report.Items.Select(p => (IReadOnlyList<string>)
                [
                    $"#{p.CycleNumber}",
                    ReportExportFormat.NameOrDash(p.BeneficiaryFirstName, p.BeneficiaryLastName),
                    ReportExportFormat.Money(p.Amount, currency),
                    ReportExportFormat.Status(p.Status),
                    ReportExportFormat.Date(p.PayoutDate),
                ]).ToList(),
                RightAlignColumns: [true, false, true, false, false]);

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"تقرير الصرفيات — {group?.Name}",
                Subtitle: request.From is null && request.To is null
                    ? "كل الفترات"
                    : $"{(request.From is { } f ? ReportExportFormat.Date(f) : "البداية")} — {(request.To is { } t ? ReportExportFormat.Date(t) : "الآن")}",
                Summary: summary,
                Tables: [table],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"payouts-report-{request.GroupId}");
        }
    }
}
