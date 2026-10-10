using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Reports.Common;
using Gam3eya.Application.Features.Reports.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Reports.Queries.GetGroupInstallmentsReport
{
    public record ExportGroupInstallmentsReportQuery(
        Guid GroupId,
        DateTime? From,
        DateTime? To,
        InstallmentStatus? Status,
        Guid? MemberId,
        ReportExportFileFormat Format) : IRequest<ReportExportFile>;

    public class ExportGroupInstallmentsReportQueryHandler
        : IRequestHandler<ExportGroupInstallmentsReportQuery, ReportExportFile>
    {
        private readonly IMediator _mediator;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReportExportService _exportService;

        public ExportGroupInstallmentsReportQueryHandler(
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
            ExportGroupInstallmentsReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _mediator.Send(
                new GetGroupInstallmentsReportQuery(
                    request.GroupId, request.From, request.To, request.Status, request.MemberId),
                cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken);
            var currency = group?.Currency.ToString();

            var summary = new List<ReportExportSummaryLine>
            {
                new("إجمالي المبلغ", ReportExportFormat.Money(report.TotalAmount, currency)),
                new("إجمالي المدفوع", ReportExportFormat.Money(report.TotalPaid, currency)),
                new("إجمالي المتبقي", ReportExportFormat.Money(report.TotalRemaining, currency)),
            };
            summary.AddRange(report.CountByStatus.Select(kv =>
                new ReportExportSummaryLine($"عدد الأقساط ({ReportExportFormat.Status(kv.Key)})", kv.Value.ToString())));

            var table = new ReportExportTable(
                Title: null,
                Headers: ["الدورة", "العضو", "المبلغ", "المدفوع", "المتبقي", "الحالة", "تاريخ الاستحقاق", "تاريخ السداد"],
                Rows: report.Items.Select(i => (IReadOnlyList<string>)
                [
                    $"#{i.CycleNumber}",
                    ReportExportFormat.NameOrDash(i.MemberFirstName, i.MemberLastName),
                    ReportExportFormat.Money(i.Amount, currency),
                    ReportExportFormat.Money(i.PaidAmount, currency),
                    ReportExportFormat.Money(i.RemainingAmount, currency),
                    ReportExportFormat.Status(i.Status),
                    ReportExportFormat.Date(i.DueDate),
                    ReportExportFormat.DateOrDash(i.PaidAt),
                ]).ToList(),
                RightAlignColumns: [true, false, true, true, true, false, false, false]);

            var generatedBy = await ReportExportFormat.GeneratedByNameAsync(_unitOfWork, _currentUser, cancellationToken);

            var document = new ReportExportDocument(
                Title: $"تقرير الأقساط — {group?.Name}",
                Subtitle: request.From is null && request.To is null
                    ? "كل الفترات"
                    : $"{(request.From is { } f ? ReportExportFormat.Date(f) : "البداية")} — {(request.To is { } t ? ReportExportFormat.Date(t) : "الآن")}",
                Summary: summary,
                Tables: [table],
                GeneratedByName: generatedBy,
                GeneratedAt: DateTime.UtcNow);

            return ReportExportRenderer.Render(
                _exportService, document, request.Format, $"installments-report-{request.GroupId}");
        }
    }
}
