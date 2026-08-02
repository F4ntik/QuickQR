namespace QuickQR.Core.Payloads;

public sealed record QrTemplateValidationError(string FieldKey, string Message);

public sealed class QrTemplateValidationException : ArgumentException
{
    public QrTemplateValidationException(IReadOnlyList<QrTemplateValidationError> errors)
        : base(string.Join(" ", errors.Select(error => error.Message)))
    {
        Errors = errors;
    }

    public IReadOnlyList<QrTemplateValidationError> Errors { get; }
}
