using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity;

/// <summary>The account rules Identity itself checks, in the language of the users.</summary>
public class AzerbaijaniIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Parol ən azı {length} simvol olmalıdır." };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "Parolda ən azı bir rəqəm olmalıdır." };

    public override IdentityError PasswordRequiresLower() =>
        new() { Code = nameof(PasswordRequiresLower), Description = "Parolda ən azı bir kiçik hərf olmalıdır." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"Parolda ən azı {uniqueChars} fərqli simvol olmalıdır." };

    public override IdentityError PasswordMismatch() =>
        new() { Code = nameof(PasswordMismatch), Description = "Parol yanlışdır." };

    public override IdentityError InvalidUserName(string? userName) =>
        new() { Code = nameof(InvalidUserName), Description = "İstifadəçi adında icazə verilməyən simvol var." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = "Bu istifadəçi adı artıq istifadə olunur." };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "E-poçt ünvanı düzgün deyil." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = "Bu e-poçt artıq istifadə olunur." };

    public override IdentityError DuplicateRoleName(string role) =>
        new() { Code = nameof(DuplicateRoleName), Description = "Bu adda rol artıq mövcuddur." };

    public override IdentityError InvalidRoleName(string? role) =>
        new() { Code = nameof(InvalidRoleName), Description = "Rolun adı düzgün deyil." };

    public override IdentityError ConcurrencyFailure() =>
        new() { Code = nameof(ConcurrencyFailure), Description = "Məlumat başqa yerdə dəyişdirilib. Səhifəni yeniləyib təkrar edin." };

    public override IdentityError DefaultError() =>
        new() { Code = nameof(DefaultError), Description = "Əməliyyat alınmadı." };
}
