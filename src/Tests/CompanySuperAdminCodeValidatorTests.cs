using Application.Company.Commands.Create;
using Application.Company.Dtos.Request;
using Domain.Enums;
using Xunit;

namespace Tests;

public class CompanySuperAdminCodeValidatorTests
{
    [Theory]
    [InlineData("482193", true)]
    [InlineData("48219348219348219348", true)]
    [InlineData("48219", true)]
    [InlineData("1", true)]
    [InlineData("482193482193482193482", false)]
    [InlineData("48219a", false)]
    [InlineData("", false)]
    public void The_code_is_digits_only_like_every_staff_code(string code, bool valid)
    {
        var command = new CreateCompanyCommand(new CreateCompanyRequest
        {
            CompanyCode = "ACME", Name = "Acme", Country = Country.Azerbaijan, OwnerCode = code,
        });

        var result = new CreateCompanyCommandValidator().Validate(command);

        Assert.Equal(valid, !result.Errors.Any(e => e.PropertyName.EndsWith("OwnerCode")));
    }
}
