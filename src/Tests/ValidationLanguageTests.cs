using Application.DependencyInjection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests;

public class ValidationLanguageTests
{
    private sealed record Model(int CompanyId);

    private class ModelValidator : AbstractValidator<Model>
    {
        public ModelValidator() => RuleFor(x => x.CompanyId).NotEmpty();
    }

    [Fact]
    public void A_rule_without_its_own_message_answers_in_Azerbaijani_with_the_field_name()
    {
        new ServiceCollection().AddApplicationServices();

        var error = Assert.Single(new ModelValidator().Validate(new Model(0)).Errors);

        Assert.Equal("'Şirkət' boş ola bilməz.", error.ErrorMessage);
        // The screens find the field by this, so it keeps the code's name.
        Assert.Equal("CompanyId", error.PropertyName);
    }
}
