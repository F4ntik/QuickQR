using QRCoder;

namespace QuickQR.Core.Generation;

public sealed class QrGeneratorService
{
    public byte[] GeneratePng(string payload, string errorCorrectionLevel = "M", int pixelsPerModule = 12)
    {
        ValidatePayload(payload);

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, ParseErrorCorrectionLevel(errorCorrectionLevel));
        using var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    public string GenerateSvg(string payload, string errorCorrectionLevel = "M", int pixelsPerModule = 12)
    {
        ValidatePayload(payload);

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, ParseErrorCorrectionLevel(errorCorrectionLevel));
        using var qrCode = new SvgQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    private static void ValidatePayload(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("QR payload cannot be empty.", nameof(payload));
        }
    }

    private static QRCodeGenerator.ECCLevel ParseErrorCorrectionLevel(string? value)
    {
        return value?.Trim().ToUpperInvariant() switch
        {
            "L" => QRCodeGenerator.ECCLevel.L,
            "Q" => QRCodeGenerator.ECCLevel.Q,
            "H" => QRCodeGenerator.ECCLevel.H,
            _ => QRCodeGenerator.ECCLevel.M
        };
    }
}
