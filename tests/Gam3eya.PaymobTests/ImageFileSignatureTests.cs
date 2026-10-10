using FluentAssertions;
using Gam3eya.Domain.Common;
using Xunit;

namespace Gam3eya.PaymobTests;

public class ImageFileSignatureTests
{
    [Fact]
    public void A_real_JPEG_signature_matches_the_declared_JPEG_content_type()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

        ImageFileSignature.MatchesDeclaredType(jpeg, "image/jpeg").Should().BeTrue();
    }

    [Fact]
    public void A_real_PNG_signature_matches_the_declared_PNG_content_type()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];

        ImageFileSignature.MatchesDeclaredType(png, "image/png").Should().BeTrue();
    }

    [Fact]
    public void A_real_WEBP_signature_matches_the_declared_WEBP_content_type()
    {
        byte[] webp =
        [
            0x52, 0x49, 0x46, 0x46, // "RIFF"
            0x00, 0x00, 0x00, 0x00, // file size (irrelevant to the check)
            0x57, 0x45, 0x42, 0x50, // "WEBP"
        ];

        ImageFileSignature.MatchesDeclaredType(webp, "image/webp").Should().BeTrue();
    }

    [Fact]
    public void A_PNG_file_relabeled_as_JPEG_is_rejected()
    {
        // This is exactly the attack this check exists for: real bytes of
        // one format, a spoofed Content-Type claiming another.
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        ImageFileSignature.MatchesDeclaredType(png, "image/jpeg").Should().BeFalse();
    }

    [Fact]
    public void An_HTML_file_disguised_as_an_image_is_rejected()
    {
        var html = System.Text.Encoding.ASCII.GetBytes("<html><script>alert(1)</script></html>");

        ImageFileSignature.MatchesDeclaredType(html, "image/jpeg").Should().BeFalse();
        ImageFileSignature.MatchesDeclaredType(html, "image/png").Should().BeFalse();
        ImageFileSignature.MatchesDeclaredType(html, "image/webp").Should().BeFalse();
    }

    [Fact]
    public void Null_content_or_content_type_is_rejected()
    {
        ImageFileSignature.MatchesDeclaredType(null, "image/jpeg").Should().BeFalse();
        ImageFileSignature.MatchesDeclaredType([0xFF, 0xD8, 0xFF], null).Should().BeFalse();
    }

    [Fact]
    public void An_unrecognized_content_type_is_rejected_even_with_valid_looking_bytes()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF];

        ImageFileSignature.MatchesDeclaredType(jpeg, "image/gif").Should().BeFalse();
    }

    [Fact]
    public void Content_shorter_than_the_signature_is_rejected_not_thrown()
    {
        byte[] tooShort = [0x89, 0x50];

        ImageFileSignature.MatchesDeclaredType(tooShort, "image/png").Should().BeFalse();
    }
}
