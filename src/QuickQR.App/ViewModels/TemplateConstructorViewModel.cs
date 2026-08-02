using System.Collections.ObjectModel;
using System.ComponentModel;
using QuickQR.App.Services;
using QuickQR.Core.Models;
using QuickQR.Core.Payloads;

namespace QuickQR.App.ViewModels;

public sealed class TemplateConstructorViewModel : ObservableObject
{
    private readonly QrTemplatePayloadBuilder _builder;
    private string? _selectedCategory;
    private BuiltInQrTemplate? _selectedTemplate;
    private string _payloadPreview = string.Empty;
    private string _statusMessage = "Выберите шаблон и заполните поля.";
    private QrTemplateBuildResult? _currentResult;

    public TemplateConstructorViewModel(QrTemplatePayloadBuilder builder)
    {
        _builder = builder;
        Categories = new ObservableCollection<string>(
            BuiltInQrTemplates.All
                .Select(template => template.Category)
                .Distinct()
                .OrderBy(category => category, StringComparer.CurrentCulture));
        Templates = [];
        Fields = [];

        SelectedCategory = Categories.FirstOrDefault();
    }

    public ObservableCollection<string> Categories { get; }
    public ObservableCollection<BuiltInQrTemplate> Templates { get; }
    public ObservableCollection<TemplateFieldViewModel> Fields { get; }

    public string? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                RefreshTemplates();
            }
        }
    }

    public BuiltInQrTemplate? SelectedTemplate
    {
        get => _selectedTemplate;
        set
        {
            if (SetProperty(ref _selectedTemplate, value))
            {
                RefreshFields();
            }
        }
    }

    public string PayloadPreview
    {
        get => _payloadPreview;
        private set => SetProperty(ref _payloadPreview, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public QrTemplateBuildResult? CurrentResult
    {
        get => _currentResult;
        private set => SetProperty(ref _currentResult, value);
    }

    public void SelectTemplate(string templateId)
    {
        var template = BuiltInQrTemplates.Find(templateId)
            ?? throw new ArgumentException("Unknown QR template: " + templateId, nameof(templateId));

        SelectedCategory = template.Category;
        SelectedTemplate = Templates.First(item => item.Id.Equals(templateId, StringComparison.OrdinalIgnoreCase));
    }

    public void ResetFields()
    {
        foreach (var field in Fields)
        {
            field.Reset();
        }

        RebuildPreview();
    }

    public QrTemplateBuildResult Apply()
    {
        RebuildPreview();
        return CurrentResult ?? throw new InvalidOperationException(StatusMessage);
    }

    public void SetClipboardStatus(ClipboardAccessResult<bool> result)
    {
        StatusMessage = result.Succeeded ? "Payload скопирован." : result.ErrorMessage!;
    }

    public bool CanApply => CurrentResult is not null;

    private void RefreshTemplates()
    {
        Templates.Clear();
        foreach (var template in BuiltInQrTemplates.All.Where(template => template.Category == SelectedCategory))
        {
            Templates.Add(template);
        }

        SelectedTemplate = Templates.FirstOrDefault();
    }

    private void RefreshFields()
    {
        foreach (var field in Fields)
        {
            field.PropertyChanged -= Field_PropertyChanged;
        }

        Fields.Clear();
        if (SelectedTemplate is not null)
        {
            foreach (var definition in SelectedTemplate.Fields)
            {
                var field = new TemplateFieldViewModel(definition);
                field.PropertyChanged += Field_PropertyChanged;
                Fields.Add(field);
            }
        }

        RebuildPreview();
    }

    private void Field_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TemplateFieldViewModel.Value) or nameof(TemplateFieldViewModel.BoolValue))
        {
            RebuildPreview();
        }
    }

    private void RebuildPreview()
    {
        if (SelectedTemplate is null)
        {
            CurrentResult = null;
            PayloadPreview = string.Empty;
            StatusMessage = "Шаблон не выбран.";
            OnPropertyChanged(nameof(CanApply));
            return;
        }

        foreach (var field in Fields)
        {
            field.ValidationError = string.Empty;
        }

        try
        {
            CurrentResult = _builder.Build(new QrTemplateBuildRequest
            {
                TemplateId = SelectedTemplate.Id,
                Fields = Fields.ToDictionary(field => field.Key, field => field.Value, StringComparer.OrdinalIgnoreCase)
            });
            PayloadPreview = CurrentResult.Payload;
            StatusMessage = string.IsNullOrWhiteSpace(CurrentResult.Warning)
                ? SelectedTemplate.Reliability
                : SelectedTemplate.Reliability + ". " + CurrentResult.Warning;
        }
        catch (QrTemplateValidationException ex)
        {
            CurrentResult = null;
            PayloadPreview = string.Empty;
            foreach (var error in ex.Errors)
            {
                var field = Fields.FirstOrDefault(item => item.Key.Equals(error.FieldKey, StringComparison.OrdinalIgnoreCase));
                if (field is not null)
                {
                    field.ValidationError = error.Message;
                }
            }

            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            CurrentResult = null;
            PayloadPreview = string.Empty;
            StatusMessage = ex.Message;
        }
        finally
        {
            OnPropertyChanged(nameof(CanApply));
        }
    }
}
