using QuickQR.App.ViewModels;
using QuickQR.Core.Payloads;

namespace QuickQR.Tests;

public sealed class TemplateConstructorViewModelTests
{
    [Fact]
    public void Constructor_selects_first_category_template_and_validates_preview()
    {
        var viewModel = new TemplateConstructorViewModel(new QrTemplatePayloadBuilder());

        Assert.NotEmpty(viewModel.Categories);
        Assert.NotNull(viewModel.SelectedTemplate);
        Assert.NotEmpty(viewModel.Fields);
        Assert.True(viewModel.CanApply);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.PayloadPreview));
    }

    [Fact]
    public void Updating_field_value_rebuilds_preview()
    {
        var viewModel = new TemplateConstructorViewModel(new QrTemplatePayloadBuilder());
        viewModel.SelectTemplate("whatsapp");

        viewModel.Fields.Single(field => field.Key == "phone").Value = "+31 6 12345678";
        viewModel.Fields.Single(field => field.Key == "text").Value = "Hello World";

        Assert.Equal("https://wa.me/31612345678?text=Hello%20World", viewModel.PayloadPreview);
        Assert.Equal("whatsapp", viewModel.CurrentResult?.Template.Id);
    }

    [Fact]
    public void Reset_restores_selected_template_defaults()
    {
        var viewModel = new TemplateConstructorViewModel(new QrTemplatePayloadBuilder());
        viewModel.SelectTemplate("maps");
        var query = viewModel.Fields.Single(field => field.Key == "query");
        query.Value = "Berlin";

        viewModel.ResetFields();

        Assert.Equal("Dam Square, Amsterdam", query.Value);
        Assert.DoesNotContain("Berlin", viewModel.PayloadPreview);
    }

    [Fact]
    public void Reset_restores_an_applyable_state_for_required_fields()
    {
        var viewModel = new TemplateConstructorViewModel(new QrTemplatePayloadBuilder());
        viewModel.SelectTemplate("app-link");
        viewModel.Fields.Single(field => field.Key == "domain").Value = "https://example.org";
        viewModel.Fields.Single(field => field.Key == "token").Value = "token-123";

        Assert.True(viewModel.CanApply);

        viewModel.ResetFields();

        Assert.True(viewModel.CanApply);
    }

    [Fact]
    public void Reset_restores_an_applyable_state_for_every_built_in_template()
    {
        var viewModel = new TemplateConstructorViewModel(new QrTemplatePayloadBuilder());

        foreach (var template in QuickQR.Core.Models.BuiltInQrTemplates.All)
        {
            viewModel.SelectTemplate(template.Id);
            viewModel.ResetFields();

            Assert.True(viewModel.CanApply, template.Id);
            Assert.False(string.IsNullOrWhiteSpace(viewModel.PayloadPreview), template.Id);
        }
    }
}
