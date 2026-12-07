using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Company.Commands.Create;
using Application.Company.Commands.Update;
using Application.Company.Dtos.Request;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Email and phone numbers typed while editing a company are saved, and can be cleared.</summary>
public class CompanyContactDetailsTests
{
    private readonly Domain.Entities.Company _company = new()
    {
        Id = 5, CompanyCode = "ABC", Name = "Abc MMC", CountryCode = "AZE", Country = Country.Azerbaijan,
        Email = "old@abc.az", PrimaryPhoneNumber = "+994501111111", SecondaryPhoneNumber = "+994502222222",
    };

    private async Task Save(UpdateCompanyRequest request)
    {
        var repository = Substitute.For<ICompanyRepository>();
        repository.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(_company);
        var handler = new UpdateCompanyCommandHandler(
            repository, Substitute.For<IAuditLogService>(), NullLogger<UpdateCompanyCommandHandler>.Instance);

        Assert.True((await handler.Handle(new UpdateCompanyCommand(5, request), default)).Success);
    }

    [Fact]
    public async Task New_contact_details_are_saved()
    {
        await Save(new UpdateCompanyRequest { Email = "new@abc.az", PrimaryPhoneNumber = "+994503333333", SecondaryPhoneNumber = "0124444444" });

        Assert.Equal("new@abc.az", _company.Email);
        Assert.Equal("+994503333333", _company.PrimaryPhoneNumber);
        Assert.Equal("0124444444", _company.SecondaryPhoneNumber);
    }

    [Fact]
    public async Task An_emptied_field_is_cleared_and_a_field_not_sent_is_kept()
    {
        await Save(new UpdateCompanyRequest { Email = "", SecondaryPhoneNumber = "  " });

        Assert.Null(_company.Email);
        Assert.Null(_company.SecondaryPhoneNumber);
        Assert.Equal("+994501111111", _company.PrimaryPhoneNumber);
    }

    private static UpdateCompanyRequest Valid() =>
        new() { CompanyCode = "ABC", Name = "Abc MMC", TaxNumber = "1", TaxOfficeCode = "2", Country = Country.Azerbaijan };

    private static bool Accepts(Action<UpdateCompanyRequest> change)
    {
        var request = Valid();
        change(request);
        return new UpdateCompanyCommandValidator().Validate(new UpdateCompanyCommand(5, request)).IsValid;
    }

    [Fact]
    public void Editing_checks_contact_details_and_the_name_length_the_database_holds()
    {
        Assert.True(Accepts(r => { r.Email = ""; r.PrimaryPhoneNumber = "+994501234567"; }));
        Assert.False(Accepts(r => r.Email = "not-an-email"));
        Assert.False(Accepts(r => r.PrimaryPhoneNumber = new string('1', 31)));
        Assert.False(Accepts(r => r.SecondaryPhoneNumber = new string('1', 31)));
        Assert.False(Accepts(r => r.Name = new string('a', 151)));
    }

    [Fact]
    public void A_phone_number_with_the_country_code_is_accepted_for_a_new_company()
    {
        var result = new CreateCompanyCommandValidator().Validate(new CreateCompanyCommand(new CreateCompanyRequest
        {
            CompanyCode = "ABC", Name = "Abc MMC", TaxNumber = "1", TaxOfficeCode = "2", OwnerCode = "123456",
            Country = Country.Azerbaijan, PrimaryPhoneNumber = "+994501234567", SecondaryPhoneNumber = "+994 12 444 44 44",
        }));

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }
}
