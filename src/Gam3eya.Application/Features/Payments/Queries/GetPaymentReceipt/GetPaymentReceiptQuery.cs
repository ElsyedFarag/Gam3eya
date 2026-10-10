using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payments.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Queries.GetPaymentReceipt
{
    public record PaymentReceiptFile(byte[] Content, string FileName);

    public record GetPaymentReceiptQuery(Guid PaymentId) : IRequest<PaymentReceiptFile>;

    /// <summary>
    /// Assembles <see cref="PaymentReceiptData"/> from the payment's
    /// domain data and hands it to <see cref="IReceiptPdfService"/> - the
    /// only place in the Payments feature that touches PDF generation, and
    /// it never happens inside a Controller.
    /// </summary>
    public class GetPaymentReceiptQueryHandler : IRequestHandler<GetPaymentReceiptQuery, PaymentReceiptFile>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReceiptPdfService _receiptPdfService;

        public GetPaymentReceiptQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IReceiptPdfService receiptPdfService)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _receiptPdfService = receiptPdfService;
        }

        public async Task<PaymentReceiptFile> Handle(
            GetPaymentReceiptQuery request,
            CancellationToken cancellationToken)
        {
            var payment = await PaymentLookupGuard.GetByIdAsync(
                _unitOfWork, request.PaymentId, cancellationToken);

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, payment.GroupId, cancellationToken);

            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(payment.GroupId, cancellationToken);

            var member = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleAsync(m => m.Id == payment.GroupMemberId, cancellationToken);

            var recordedByUser = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(payment.RecordedByUserId, cancellationToken);

            var allocations = new List<PaymentReceiptAllocationLine>();

            if (payment.PaymentAllocations.Count > 0)
            {
                var installmentIds = payment.PaymentAllocations.Select(a => a.InstallmentId).ToList();

                var cycleNumbersByInstallment = await _unitOfWork.Repository<Domain.Entities.Installment>()
                    .Query()
                    .Where(i => installmentIds.Contains(i.Id))
                    .Select(i => new { i.Id, i.GroupCycle.CycleNumber })
                    .ToDictionaryAsync(x => x.Id, x => x.CycleNumber, cancellationToken);

                allocations.AddRange(payment.PaymentAllocations.Select(a => new PaymentReceiptAllocationLine(
                    cycleNumbersByInstallment.GetValueOrDefault(a.InstallmentId),
                    a.AllocatedAmount)));
            }

            var receiptData = new PaymentReceiptData(
                payment.Id,
                group?.Name ?? string.Empty,
                group?.Currency.ToString() ?? string.Empty,
                member.User?.FirstName ?? string.Empty,
                member.User?.LastName ?? string.Empty,
                payment.Amount,
                payment.PaymentDate,
                payment.PaymentMethod.ToString(),
                payment.ReferenceNumber,
                payment.Notes,
                recordedByUser is null ? string.Empty : $"{recordedByUser.FirstName} {recordedByUser.LastName}".Trim(),
                payment.IsReversed,
                payment.ReversedAt,
                allocations,
                DateTime.UtcNow);

            var pdfBytes = _receiptPdfService.GenerateReceipt(receiptData);

            var fileName = $"receipt-{payment.Id}.pdf";

            return new PaymentReceiptFile(pdfBytes, fileName);
        }
    }
}
