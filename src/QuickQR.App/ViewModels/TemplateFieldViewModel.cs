using QuickQR.Core.Models;

namespace QuickQR.App.ViewModels;

public sealed class TemplateFieldViewModel : ObservableObject
{
    private string _value;
    private string _validationError = string.Empty;

    public TemplateFieldViewModel(QrTemplateFieldDefinition definition)
    {
        Definition = definition;
        _value = definition.DefaultValue;
    }

    public QrTemplateFieldDefinition Definition { get; }

    public string Key => Definition.Key;
    public string Label => Definition.Label;
    public string Placeholder => Definition.Placeholder;
    public bool IsRequired => Definition.IsRequired;
    public bool IsAdvanced => Definition.IsAdvanced;
    public IReadOnlyList<string> Options => Definition.Options;
    public bool IsText => Definition.Kind == QrTemplateFieldKind.Text;
    public bool IsMultiline => Definition.Kind == QrTemplateFieldKind.Multiline;
    public bool IsChoice => Definition.Kind == QrTemplateFieldKind.Choice;
    public bool IsBoolean => Definition.Kind == QrTemplateFieldKind.Boolean;

    public string ValidationError
    {
        get => _validationError;
        set => SetProperty(ref _validationError, value);
    }

    public string Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, value))
            {
                OnPropertyChanged(nameof(BoolValue));
            }
        }
    }

    public bool BoolValue
    {
        get => bool.TryParse(Value, out var parsed) && parsed;
        set => Value = value ? "true" : "false";
    }

    public void Reset()
    {
        Value = Definition.DefaultValue;
    }
}
