using Gam3eya.Application.Common.Models;

namespace Gam3eya.Application.Common.Interfaces
{
    /// <summary>
    /// PDF generation lives in its own Infrastructure-layer service, never
    /// inside a Controller (per the project's "Controllers = Thin" rule).
    /// Synchronous on purpose: rendering a PDF is CPU-bound layout work
    /// with no I/O, so wrapping it in a fake Task would add nothing.
    /// </summary>
    public interface IReceiptPdfService
    {
        byte[] GenerateReceipt(PaymentReceiptData data);
    }
}
