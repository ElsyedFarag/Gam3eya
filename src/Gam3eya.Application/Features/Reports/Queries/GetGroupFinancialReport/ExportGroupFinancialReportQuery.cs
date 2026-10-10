using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupFinancialReport
{
    public record ExportGroupFinancialReportQuery(
        Guid GroupId,
        DateTime? From,
        DateTime? To,
        ReportExportFileFormat Format) : IRequest<ReportExportFile>;

    /// <summary>
    /// Wraps <see cref="GetGroupFinancialReportQuery"/> via IMediator
    /// rather than re-fetching the data itself - all authorization
    /// (GroupAuthorizationGuard) and the actual money math stay defined in
    /// exactly one place. This handler only maps the resulting DTO into a
    /// <see cref="ReportExportDocument"/> and renders it.
    /// </summary>
    public class ExportGroupFinancialReportQueryHandler
        : IRequestHandler<ExportGroupFinancialReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportGroupFinancialReportQueryHandler(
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
            ExportGroupFinancialReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(
                new GetGroupFinancialReportQuery(request.GroupId, request.From, request.To),
                cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken);
            var currency = group?.Currency.ToString();

            var rangeLabel = request.From is null && request.To is null
                ? "كل الفترات"
                : $"{(request.From is { } f ? ReportExportFormat.Date(f) : "البداية")} — {(request.To is { } t ? ReportExportFormat.Date(t) : "الآن")}";

            var summary = new List<ReportExportSummaryLine>
            {
                new("إجمالي المحصّل", ReportExportFormat.Money(report.TotalCollected, currency)),
                new("عدد الدفعات", report.PaymentsCount.ToString()),
                new("إجمالي المعكوس", ReportExportFormat.Money(report.TotalReversed, currency)),
                new("عدد الدفعات المعكوسة", report.ReversedPaymentsCount.ToString()),
                new("إجمالي المستحق المتبقي", ReportExportFormat.Money(report.TotalOutstanding, currency)),
                new("إجمالي الصرفيات", ReportExportFormat.Money(report.TotalPayouts, currency)),
                new("عدد الصرفيات", report.PayoutsCount.ToString()),
                new("معدّل التحصيل", ReportExportFormat.Percent(report.CollectionRatePercentage)),
            };

            var methodTable = new ReportExportTable(
                "التحصيل حسب طريقة الدفع",
                ["طريقة الدفع", "المبلغ"],
                report.CollectedByPaymentMethod
                    .Select(kv => (IReadOnlyList<string>)[kv.Key, ReportExportFormat.Money(kv.Value, currency)])
                    .ToList(),
                RightAlignColumns: [false, true]);

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"التقرير المالي — {group?.Name}",
                Subtitle: rangeLabel,
                Summary: summary,
                Tables: [methodTable],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"financial-report-{request.GroupId}");
        }
    }
}
