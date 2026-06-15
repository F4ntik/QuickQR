namespace QuickQR.Core.Generation;

public sealed class QrReadabilityService
{
    public string GetReadability(string? payload)
    {
        var length = payload?.Length ?? 0;
        return length switch
        {
            <= 150 => "Хорошая",
            <= 500 => "Средняя",
            <= 1000 => "Плохая",
            _ => "Слишком много текста"
        };
    }
}
