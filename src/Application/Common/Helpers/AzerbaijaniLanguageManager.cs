using System.Globalization;
using FluentValidation.Resources;

namespace Application.Common.Helpers;

/// <summary>Texts of the validation rules that have no message of their own (this FluentValidation has no "az").</summary>
public class AzerbaijaniLanguageManager : LanguageManager
{
    private const string Language = "az";

    public AzerbaijaniLanguageManager()
    {
        Culture = new CultureInfo(Language);

        Add("NotEmptyValidator", "'{PropertyName}' boş ola bilməz.");
        Add("NotNullValidator", "'{PropertyName}' boş ola bilməz.");
        Add("GreaterThanValidator", "'{PropertyName}' {ComparisonValue} dəyərindən böyük olmalıdır.");
        Add("GreaterThanOrEqualValidator", "'{PropertyName}' ən azı {ComparisonValue} olmalıdır.");
        Add("LessThanValidator", "'{PropertyName}' {ComparisonValue} dəyərindən kiçik olmalıdır.");
        Add("LessThanOrEqualValidator", "'{PropertyName}' ən çox {ComparisonValue} ola bilər.");
        Add("InclusiveBetweenValidator", "'{PropertyName}' {From} ilə {To} arasında olmalıdır.");
        Add("MaximumLengthValidator", "'{PropertyName}' {MaxLength} simvoldan uzun ola bilməz.");
        Add("MinimumLengthValidator", "'{PropertyName}' ən azı {MinLength} simvol olmalıdır.");
        Add("LengthValidator", "'{PropertyName}' {MinLength} ilə {MaxLength} simvol arasında olmalıdır.");
        Add("ExactLengthValidator", "'{PropertyName}' {MaxLength} simvol olmalıdır.");
        Add("EnumValidator", "'{PropertyName}' düzgün seçilməyib.");
        Add("EmailValidator", "'{PropertyName}' düzgün e-poçt ünvanı deyil.");
        Add("EqualValidator", "'{PropertyName}' '{ComparisonValue}' ilə eyni olmalıdır.");
        Add("NotEqualValidator", "'{PropertyName}' '{ComparisonValue}' ilə eyni ola bilməz.");
        Add("RegularExpressionValidator", "'{PropertyName}' düzgün formatda deyil.");
        Add("PredicateValidator", "'{PropertyName}' düzgün deyil.");
    }

    private void Add(string rule, string message) => AddTranslation(Language, rule, message);
}
