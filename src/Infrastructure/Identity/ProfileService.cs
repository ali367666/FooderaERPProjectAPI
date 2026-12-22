using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.MyProfile.Dtos.Request;
using Application.MyProfile.Dtos.Response;
using Domain.Constants;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Identity;

public class ProfileService : IProfileService
{
    private readonly AppDbContext _db;

    private readonly UserManager<User> _users;

    public ProfileService(AppDbContext db, UserManager<User> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<ProfileDto?> GetAsync(int userId, CancellationToken cancellationToken)
    {
        var profile = await _db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new ProfileDto
            {
                Id = u.Id,
                FullName = u.FullName,
                UserName = u.UserName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                AvatarUrl = u.AvatarUrl,
                WorkplaceType = u.WorkplaceType,
                RestaurantName = u.Restaurant != null ? u.Restaurant.Name : null,
                WarehouseName = u.Warehouse != null ? u.Warehouse.Name : null,
                CompanyId = u.CompanyId,
                CompanyName = u.Company.Name,
                CompanyCode = u.Company.CompanyCode,
                CompanyTaxNumber = u.Company.TaxNumber,
                CompanyAddress = u.Company.Address,
                CompanyPhoneNumber = u.Company.PrimaryPhoneNumber,
                CompanyEmail = u.Company.Email
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
            return null;

        profile.Roles = await (
            from ur in _db.UserRoles
            join r in _db.Roles on ur.RoleId equals r.Id
            where ur.UserId == userId
            orderby r.Name
            select r.Name!).ToListAsync(cancellationToken);

        // The same rule as signing in: company staff with a code sign in with it, everyone else with a password.
        var code = await _db.Users.Where(u => u.Id == userId).Select(u => u.Code).FirstOrDefaultAsync(cancellationToken);
        profile.UsesPassword = UsesPassword(code, profile.Roles);

        var employee = await _db.Employees.AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => new { Department = e.Department.Name, Position = e.Position.Name, e.HireDate })
            .FirstOrDefaultAsync(cancellationToken);

        if (employee is not null)
        {
            profile.DepartmentName = employee.Department;
            profile.PositionName = employee.Position;
            profile.HireDate = employee.HireDate;
        }

        return profile;
    }

    public async Task<bool> SetAvatarAsync(int userId, string? avatarUrl, CancellationToken cancellationToken)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return false;

        user.AvatarUrl = avatarUrl;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task UpdateAsync(int userId, UpdateMyProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await FindAsync(userId);
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        // The email is a sign-in name: two accounts may not share it.
        if (email is not null && await _users.FindByEmailAsync(email) is { } other && other.Id != userId)
            throw new BadRequestException("Bu e-poçt artıq istifadə olunur.");

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        Require(await _users.UpdateAsync(user));
    }

    public async Task ChangePasswordAsync(
        int userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await FindAsync(userId);
        var roles = await _users.GetRolesAsync(user);
        if (!UsesPassword(user.Code, roles))
            throw new BadRequestException("Bu hesab parolla deyil, işçi kodu ilə daxil olur.");
        if (IsSuperAdmin(roles) && newPassword.Length < 12)
            throw new BadRequestException("Superadmin parolu ən azı 12 simvol olmalıdır.");

        // Wrong tries count towards the lockout, as at sign-in: a session left open must not let the password be guessed.
        if (await _users.IsLockedOutAsync(user))
            throw new BadRequestException("Çox sayda səhv cəhd oldu. Bir neçə dəqiqə sonra yenidən yoxlayın.");
        if (!await _users.CheckPasswordAsync(user, currentPassword))
        {
            await _users.AccessFailedAsync(user);
            throw new BadRequestException("Hazırkı parol yanlışdır.");
        }

        Require(await _users.ChangePasswordAsync(user, currentPassword, newPassword));
        await _users.ResetAccessFailedCountAsync(user);
    }

    private async Task<User> FindAsync(int userId) =>
        await _users.FindByIdAsync(userId.ToString()) ?? throw new BadRequestException("İstifadəçi tapılmadı.");

    private static bool IsSuperAdmin(IEnumerable<string> roles) =>
        roles.Any(r => string.Equals(r, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase));

    private static bool UsesPassword(string? code, IEnumerable<string> roles) =>
        string.IsNullOrEmpty(code) || IsSuperAdmin(roles);

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new BadRequestException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
