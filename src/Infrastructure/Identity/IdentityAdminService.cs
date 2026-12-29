using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.IdentityAdmin;
using Application.UserCodes.Dtos.Response;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Seeds;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Infrastructure.Identity;

public class IdentityAdminService : IIdentityAdminService
{
    private static readonly string StaffCodeLengthMessage =
        $"Kod {StaffCodeRules.MinLength}-{StaffCodeRules.MaxLength} rəqəmdən ibarət olmalıdır.";

    private static readonly string StoreStaffCodeMessage =
        $"Kod {StaffCodeRules.MinLength}-{StaffCodeRules.StoreMaxLength} hərf (A-Z) və ya rəqəmdən ibarət olmalıdır.";

    /// <summary>Store companies may use letters in the staff code; restaurants stay with digits.</summary>
    private async Task<bool> CodeMayHaveLettersAsync(int companyId, CancellationToken cancellationToken)
        => await _db.CompanySettings.AsNoTracking().AnyAsync(x => x.CompanyId == companyId && x.ModuleDataSecimi, cancellationToken);

    /// <summary>Permissions reserved for the platform SuperAdmin — never visible/assignable to a tenant.</summary>
    private static readonly string[] PlatformOnlyPermissions =
    [
        AppPermissions.CompanyView,
        AppPermissions.CompanyCreate,
        AppPermissions.CompanyUpdate,
        AppPermissions.CompanyDelete,
    ];

    private readonly UserManager<User> _userManager;
    private readonly RoleManager<AppRole> _roleManager;
    private readonly AppDbContext _db;
    private readonly ICompanyRepository _companyRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IStaffSecretHasher _staff;

    public IdentityAdminService(
        UserManager<User> userManager,
        RoleManager<AppRole> roleManager,
        AppDbContext db,
        ICompanyRepository companyRepository,
        IEmployeeRepository employeeRepository,
        ICurrentUserService currentUserService,
        IStaffSecretHasher staff)
    {
        _staff = staff;
        _userManager = userManager;
        _roleManager = roleManager;
        _db = db;
        _companyRepository = companyRepository;
        _employeeRepository = employeeRepository;
        _currentUserService = currentUserService;
    }

    private bool IsSuperAdmin => _currentUserService.IsSuperAdmin;

    private static readonly string SuperAdminNormalizedName = AppRoles.SuperAdmin.ToUpperInvariant();

    /// <summary>Users holding the global (CompanyId = null) SuperAdmin role.</summary>
    private IQueryable<int> PlatformSuperAdminUserIds =>
        from ur in _db.UserRoles
        join r in _db.Roles on ur.RoleId equals r.Id
        where r.CompanyId == null && r.NormalizedName == SuperAdminNormalizedName
        select ur.UserId;

    private static readonly string CompanySuperAdminNormalizedName = AppRoles.CompanySuperAdmin.ToUpperInvariant();

    /// <summary>Users holding a global role: the platform SuperAdmin or a company's own SuperAdmin.</summary>
    private IQueryable<int> ProtectedUserIds =>
        from ur in _db.UserRoles
        join r in _db.Roles on ur.RoleId equals r.Id
        where r.CompanyId == null
            && (r.NormalizedName == SuperAdminNormalizedName || r.NormalizedName == CompanySuperAdminNormalizedName)
        select ur.UserId;

    /// <summary>The only global role the platform SuperAdmin may hand out from the Users screen.</summary>
    private bool IsAssignableGlobalRole(AppRole r) =>
        IsSuperAdmin && r.CompanyId == null && r.NormalizedName == CompanySuperAdminNormalizedName;

    /// <summary>
    /// The platform SuperAdmin (seeded into a regular company) and each company's own SuperAdmin
    /// can only be edited, deleted or have their roles changed by the platform SuperAdmin — never
    /// by anyone inside the company, the company SuperAdmin included.
    /// </summary>
    private async Task<bool> CanManageUserAsync(User user, CancellationToken cancellationToken)
    {
        if (!_currentUserService.CanAccessCompany(user.CompanyId)) return false;
        if (IsSuperAdmin) return true;
        return !await ProtectedUserIds.AnyAsync(id => id == user.Id, cancellationToken);
    }

    private async Task<int> AddUserToRoleAsync(User user, AppRole role, CancellationToken cancellationToken)
    {
        var exists = await _db.UserRoles.AnyAsync(
            ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken);
        if (exists) return 0;
        _db.UserRoles.Add(new IdentityUserRole<int> { UserId = user.Id, RoleId = role.Id });
        return await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<int> RemoveUserFromRoleAsync(User user, AppRole role, CancellationToken cancellationToken)
    {
        var existing = await _db.UserRoles.FirstOrDefaultAsync(
            ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken);
        if (existing is null) return 0;
        _db.UserRoles.Remove(existing);
        return await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Inserts a role directly, bypassing RoleManager.CreateAsync — ASP.NET Identity's default
    /// RoleValidator enforces a GLOBALLY unique name, which would reject every per-company role
    /// whose name matches another company's (or a global template's) role.
    /// </summary>
    private async Task CreateRoleDirectAsync(AppRole role, CancellationToken cancellationToken)
    {
        _db.Roles.Add(role);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<UserListItemDto>> GetUsersAsync(int? companyIdFilter, CancellationToken cancellationToken = default)
    {
        var q = _db.Users.AsNoTracking().Include(u => u.Company).Include(u => u.Restaurant).Include(u => u.Warehouse).AsQueryable();
        var effectiveCompanyId = IsSuperAdmin ? companyIdFilter : _currentUserService.CompanyId;
        if (effectiveCompanyId is > 0)
            q = q.Where(u => u.CompanyId == effectiveCompanyId);
        if (!IsSuperAdmin)
            q = q.Where(u => !ProtectedUserIds.Contains(u.Id));

        var users = await q.OrderBy(u => u.Id).ToListAsync(cancellationToken);
        var result = new List<UserListItemDto>();

        foreach (var u in users)
        {
            var trackUser = await _userManager.FindByIdAsync(u.Id.ToString());
            if (trackUser is null) continue;
            var roles = (await _userManager.GetRolesAsync(trackUser)).ToList();
            var emp = await _db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == u.Id, cancellationToken);

            result.Add(new UserListItemDto
            {
                Id = u.Id,
                FullName = u.FullName,
                UserName = u.UserName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                IsActive = u.IsActive,
                CompanyId = u.CompanyId,
                CompanyName = u.Company?.Name,
                Roles = roles,
                LinkedEmployeeId = emp?.Id,
                HasCode = u.Code != null,
                HasRfidCard = u.RfidCardId != null,
                CanAccessAdminPanel = u.CanAccessAdminPanel,
                CanAccessFrontOffice = u.CanAccessFrontOffice,
                WorkplaceType = u.WorkplaceType,
                RestaurantId = u.RestaurantId,
                RestaurantName = u.Restaurant?.Name,
                WarehouseId = u.WarehouseId,
                WarehouseName = u.Warehouse?.Name
            });
        }

        return result;
    }

    public async Task<UserDetailDto?> GetUserByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var u = await _db.Users.AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Restaurant)
            .Include(x => x.Warehouse)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (u is null) return null;

        var trackUser = await _userManager.FindByIdAsync(id.ToString());
        if (trackUser is null || !await CanManageUserAsync(trackUser, cancellationToken)) return null;
        var roles = (await _userManager.GetRolesAsync(trackUser)).ToList();
        var emp = await _db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == u.Id, cancellationToken);

        return new UserDetailDto
        {
            Id = u.Id,
            FullName = u.FullName,
            UserName = u.UserName,
            Email = u.Email,
            PhoneNumber = u.PhoneNumber,
            IsActive = u.IsActive,
            CompanyId = u.CompanyId,
            CompanyName = u.Company?.Name,
            Roles = roles,
            LinkedEmployeeId = emp?.Id,
            HasCode = u.Code != null,
            HasRfidCard = u.RfidCardId != null,
            CanAccessAdminPanel = u.CanAccessAdminPanel,
            CanAccessFrontOffice = u.CanAccessFrontOffice,
            WorkplaceType = u.WorkplaceType,
            RestaurantId = u.RestaurantId,
            RestaurantName = u.Restaurant?.Name,
            WarehouseId = u.WarehouseId,
            WarehouseName = u.Warehouse?.Name
        };
    }

    public async Task<UserCodeResponse?> GetUserCodeAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null || !await CanManageUserAsync(user, cancellationToken)) return null;

        return new UserCodeResponse(user.ProtectedCode is null
            ? null
            : await _staff.RevealAsync(user.CompanyId, user.ProtectedCode, cancellationToken));
    }

    public async Task<(bool Ok, int? UserId, string? Error, Dictionary<string, string[]>? FieldErrors)> CreateUserAsync(
        CreateUserAdminRequest request,
        CancellationToken cancellationToken = default)
    {
        request.CompanyId = _currentUserService.ResolveCompanyId(request.CompanyId);
        if (!await _companyRepository.ExistsAsync(request.CompanyId, cancellationToken))
            return (false, null, "Şirkət tapılmadı.", null);

        // Company staff are identified by username + numeric code only; full name and email are
        // optional (the display name falls back to the linked employee or the username).
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var userName = request.UserName.Trim();
        var fullName = request.FullName?.Trim();
        if (string.IsNullOrEmpty(userName))
            return (false, null, "İstifadəçi adını daxil edin.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["UserName"] = new[] { "İstifadəçi adını daxil edin." } });

        if (email is not null && await _userManager.FindByEmailAsync(email) is not null)
            return (false, null, "Bu e-poçt artıq istifadə olunur.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Email"] = new[] { "Bu e-poçt artıq istifadə olunur." } });
        if (await _userManager.FindByNameAsync(userName) is not null)
            return (false, null, "Bu istifadəçi adı artıq istifadə olunur.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["UserName"] = new[] { "Bu istifadəçi adı artıq istifadə olunur." } });

        if (request.CanAccessAdminPanel && request.CanAccessFrontOffice)
            return (false, null, "İstifadəçi ya POS-a, ya admin panelə giriş ala bilər — ikisi birlikdə yox.", null);

        var code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        // The code is the staff member's only secret, used as it is on the POS and in the admin panel.
        if (code is null && (request.CanAccessAdminPanel || request.CanAccessFrontOffice))
            return (false, null, "Kod tələb olunur.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Code"] = new[] { "Kod tələb olunur." } });
        if (code is not null)
        {
            var withLetters = await CodeMayHaveLettersAsync(request.CompanyId, cancellationToken);
            if (!StaffCodeRules.IsValid(code, withLetters))
            {
                var message = withLetters ? StoreStaffCodeMessage : StaffCodeLengthMessage;
                return (false, null, message,
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Code"] = new[] { message } });
            }

            var codeHash = await _staff.HashAsync(request.CompanyId, code, cancellationToken);
            var codeTaken = await _db.Users.AsNoTracking()
                .AnyAsync(x => x.CompanyId == request.CompanyId && x.Code == codeHash, cancellationToken);
            if (codeTaken)
                return (false, null, "Bu kod şirkətdə artıq istifadə olunur.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Code"] = new[] { "Bu kod artıq istifadə olunur." } });
        }

        if (request.WorkplaceType == EmployeeWorkplaceType.Restaurant)
        {
            if (!request.RestaurantId.HasValue)
                return (false, null, "Filiala bağlı istifadəçi üçün filial seçin.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["RestaurantId"] = new[] { "Filial seçin." } });

            var restaurantExists = await _db.Restaurants.AsNoTracking()
                .AnyAsync(r => r.Id == request.RestaurantId.Value && r.CompanyId == request.CompanyId, cancellationToken);
            if (!restaurantExists)
                return (false, null, "Filial bu şirkətdə tapılmadı.", null);
        }

        Employee? employee = null;
        if (request.EmployeeId is > 0)
        {
            employee = await _employeeRepository.GetByIdAsync(
                request.EmployeeId.Value,
                request.CompanyId,
                cancellationToken);
            if (employee is null)
                return (false, null, "İşçi bu şirkətdə tapılmadı.", null);
            if (employee.UserId.HasValue)
                return (false, null, "Bu işçi artıq bir istifadəçiyə bağlıdır.", null);
        }

        if (request.WarehouseId is > 0)
        {
            var warehouseExists = await _db.Warehouses.AsNoTracking()
                .AnyAsync(w => w.Id == request.WarehouseId.Value && w.CompanyId == request.CompanyId, cancellationToken);
            if (!warehouseExists)
                return (false, null, "Anbar bu şirkətdə tapılmadı.", null);
        }

        if (string.IsNullOrEmpty(fullName))
            fullName = employee is not null ? $"{employee.FirstName} {employee.LastName}".Trim() : userName;

        var user = new User
        {
            UserName = userName,
            Email = email,
            FullName = fullName,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            IsActive = request.IsActive,
            CompanyId = request.CompanyId,
            WorkplaceType = request.WorkplaceType,
            RestaurantId = request.WorkplaceType == EmployeeWorkplaceType.Restaurant ? request.RestaurantId : null,
            WarehouseId = request.WarehouseId is > 0 ? request.WarehouseId : null,
            EmailConfirmed = true,
            Code = code is null ? null : await _staff.HashAsync(request.CompanyId, code, cancellationToken),
            ProtectedCode = code is null ? null : await _staff.ProtectAsync(request.CompanyId, code, cancellationToken),
            RfidCardId = string.IsNullOrWhiteSpace(request.RfidCardId)
                ? null
                : await _staff.HashAsync(request.CompanyId, request.RfidCardId, cancellationToken),
            CanAccessAdminPanel = request.CanAccessAdminPanel,
            CanAccessFrontOffice = request.CanAccessFrontOffice
        };

        var res = string.IsNullOrEmpty(request.Password)
            ? await _userManager.CreateAsync(user)
            : await _userManager.CreateAsync(user, request.Password);
        if (!res.Succeeded)
        {
            var fe = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            var msg = string.Join(" ", res.Errors.Select(x => x.Description));
            return (false, null, string.IsNullOrEmpty(msg) ? "İstifadəçi hesabı yaradılmadı." : msg, fe);
        }

        if (employee is not null)
        {
            employee.UserId = user.Id;
            _employeeRepository.Update(employee);
            await _employeeRepository.SaveChangesAsync(cancellationToken);
        }

        var defaultRole = await _roleManager.Roles.FirstOrDefaultAsync(
            r => r.CompanyId == user.CompanyId && r.NormalizedName == "USER", cancellationToken);
        if (defaultRole is not null)
            await AddUserToRoleAsync(user, defaultRole, cancellationToken);

        // The linked employee's job title is a role: the account gets it, whatever else is ticked.
        if (employee is not null)
        {
            var positionRoleId = await _db.Positions.AsNoTracking()
                .Where(p => p.Id == employee.PositionId).Select(p => p.RoleId).FirstOrDefaultAsync(cancellationToken);
            if (positionRoleId is { } roleOfPosition && !(request.RoleIds?.Contains(roleOfPosition) ?? false))
            {
                var positionRole = await _roleManager.Roles.FirstOrDefaultAsync(r => r.Id == roleOfPosition && r.CompanyId == user.CompanyId, cancellationToken);
                if (positionRole is not null)
                    await AddUserToRoleAsync(user, positionRole, cancellationToken);
            }
        }

        if (request.RoleIds is { Count: > 0 })
        {
            var roles = (await _roleManager.Roles
                    .Where(r => request.RoleIds.Contains(r.Id) && (r.CompanyId == user.CompanyId || r.CompanyId == null))
                    .ToListAsync(cancellationToken))
                .Where(r => r.CompanyId == user.CompanyId || IsAssignableGlobalRole(r));
            foreach (var role in roles)
                await AddUserToRoleAsync(user, role, cancellationToken);
        }

        return (true, user.Id, null, null);
    }

    public async Task<(bool Ok, string? Error, Dictionary<string, string[]>? FieldErrors)> UpdateUserAsync(
        int id,
        UpdateUserAdminRequest request,
        CancellationToken cancellationToken = default)
    {
        request.CompanyId = _currentUserService.ResolveCompanyId(request.CompanyId);
        if (!await _companyRepository.ExistsAsync(request.CompanyId, cancellationToken))
            return (false, "Şirkət tapılmadı.", null);

        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null || !await CanManageUserAsync(user, cancellationToken)) return (false, "İstifadəçi tapılmadı.", null);

        // Empty full name / email keep the current values — the staff form no longer sends them,
        // and the SuperAdmin accounts edited through the same screen must not lose theirs.
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var userName = request.UserName.Trim();
        if (string.IsNullOrEmpty(userName))
            return (false, "İstifadəçi adını daxil edin.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["UserName"] = new[] { "İstifadəçi adını daxil edin." } });
        var fullName = request.FullName?.Trim();
        if (string.IsNullOrEmpty(fullName))
            fullName = user.FullName == user.UserName || string.IsNullOrEmpty(user.FullName) ? userName : user.FullName;

        if (email is not null)
        {
            var byEmail = await _userManager.FindByEmailAsync(email);
            if (byEmail is not null && byEmail.Id != id)
                return (false, "Bu e-poçtu başqa istifadəçi istifadə edir.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Email"] = new[] { "Bu e-poçt artıq istifadə olunur." } });
        }
        var byName = await _userManager.FindByNameAsync(userName);
        if (byName is not null && byName.Id != id)
            return (false, "Bu istifadəçi adını başqa istifadəçi istifadə edir.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["UserName"] = new[] { "Bu istifadəçi adı artıq istifadə olunur." } });

        var code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        if (code is not null)
        {
            var withLetters = await CodeMayHaveLettersAsync(request.CompanyId, cancellationToken);
            if (!StaffCodeRules.IsValid(code, withLetters))
            {
                var message = withLetters ? StoreStaffCodeMessage : StaffCodeLengthMessage;
                return (false, message,
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Code"] = new[] { message } });
            }

            var codeHash = await _staff.HashAsync(request.CompanyId, code, cancellationToken);
            var codeTaken = await _db.Users.AsNoTracking()
                .AnyAsync(x => x.CompanyId == request.CompanyId && x.Code == codeHash && x.Id != id, cancellationToken);
            if (codeTaken)
                return (false, "Bu kod şirkətdə artıq istifadə olunur.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Code"] = new[] { "Bu kod artıq istifadə olunur." } });
        }

        if (request.WorkplaceType == EmployeeWorkplaceType.Restaurant)
        {
            if (!request.RestaurantId.HasValue)
                return (false, "Filiala bağlı istifadəçi üçün filial seçin.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["RestaurantId"] = new[] { "Filial seçin." } });

            var restaurantExists = await _db.Restaurants.AsNoTracking()
                .AnyAsync(r => r.Id == request.RestaurantId.Value && r.CompanyId == request.CompanyId, cancellationToken);
            if (!restaurantExists)
                return (false, "Filial bu şirkətdə tapılmadı.", null);
        }

        if (request.WarehouseId is > 0)
        {
            var warehouseExists = await _db.Warehouses.AsNoTracking()
                .AnyAsync(w => w.Id == request.WarehouseId.Value && w.CompanyId == request.CompanyId, cancellationToken);
            if (!warehouseExists)
                return (false, "Anbar bu şirkətdə tapılmadı.", null);
        }

        user.FullName = fullName;
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.IsActive = request.IsActive;
        // Hashes are made with the company's key, so they mean nothing in another company.
        if (user.CompanyId != request.CompanyId)
            (user.Code, user.ProtectedCode, user.RfidCardId) = (null, null, null);
        user.CompanyId = request.CompanyId;
        // The form cannot show the stored code or card: left blank, they stay as they are.
        if (code is not null)
        {
            user.Code = await _staff.HashAsync(request.CompanyId, code, cancellationToken);
            user.ProtectedCode = await _staff.ProtectAsync(request.CompanyId, code, cancellationToken);
        }
        if (!string.IsNullOrWhiteSpace(request.RfidCardId))
            user.RfidCardId = await _staff.HashAsync(request.CompanyId, request.RfidCardId, cancellationToken);
        else if (request.RemoveRfidCard)
            user.RfidCardId = null;
        // Company staff sign in with their code; the SuperAdmin accounts keep their real password.
        var isProtectedAccount = await ProtectedUserIds.AnyAsync(x => x == user.Id, cancellationToken);
        if (!isProtectedAccount && request.CanAccessAdminPanel && request.CanAccessFrontOffice)
            return (false, "İstifadəçi ya POS-a, ya admin panelə giriş ala bilər — ikisi birlikdə yox.", null);
        if (!isProtectedAccount && user.Code is null && (request.CanAccessAdminPanel || request.CanAccessFrontOffice))
            return (false, "Kod tələb olunur.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["Code"] = new[] { "Kod tələb olunur." } });

        user.CanAccessAdminPanel = request.CanAccessAdminPanel;
        user.CanAccessFrontOffice = request.CanAccessFrontOffice;
        user.WorkplaceType = request.WorkplaceType;
        user.RestaurantId = request.WorkplaceType == EmployeeWorkplaceType.Restaurant ? request.RestaurantId : null;
        user.WarehouseId = request.WarehouseId is > 0 ? request.WarehouseId : null;

        var unRes = await _userManager.SetUserNameAsync(user, userName);
        if (!unRes.Succeeded)
            return (false, string.Join(" ", unRes.Errors.Select(x => x.Description)), null);
        if (email is not null && !string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            var emRes = await _userManager.SetEmailAsync(user, email);
            if (!emRes.Succeeded)
                return (false, string.Join(" ", emRes.Errors.Select(x => x.Description)), null);
        }

        var updateRes = await _userManager.UpdateAsync(user);
        if (!updateRes.Succeeded)
        {
            var msg = string.Join(" ", updateRes.Errors.Select(x => x.Description));
            return (false, string.IsNullOrEmpty(msg) ? "İstifadəçi yenilənmədi." : msg, null);
        }

        if (!string.IsNullOrEmpty(request.Password))
        {
            var hasPwd = await _userManager.HasPasswordAsync(user);
            if (hasPwd)
            {
                var remove = await _userManager.RemovePasswordAsync(user);
                if (!remove.Succeeded)
                {
                    var m = string.Join(" ", remove.Errors.Select(x => x.Description));
                    return (false, m, null);
                }
            }
            var addPwd = await _userManager.AddPasswordAsync(user, request.Password);
            if (!addPwd.Succeeded)
            {
                var m = string.Join(" ", addPwd.Errors.Select(x => x.Description));
                return (false, m, null);
            }
        }

        var currentEmployee = await _db.Employees.FirstOrDefaultAsync(e => e.UserId == id, cancellationToken);
        if (currentEmployee is not null && (request.EmployeeId is null or 0))
        {
            currentEmployee.UserId = null;
            _employeeRepository.Update(currentEmployee);
        }

        if (request.EmployeeId is > 0)
        {
            if (currentEmployee is not null && currentEmployee.Id != request.EmployeeId)
            {
                currentEmployee.UserId = null;
                _employeeRepository.Update(currentEmployee);
            }

            var newEmp = await _employeeRepository.GetByIdAsync(
                request.EmployeeId.Value,
                request.CompanyId,
                cancellationToken);
            if (newEmp is null)
                return (false, "İşçi seçilmiş şirkətdə tapılmadı.", null);
            if (newEmp.UserId.HasValue && newEmp.UserId != id)
                return (false, "Bu işçi artıq başqa istifadəçiyə bağlıdır.", null);
            newEmp.UserId = id;
            _employeeRepository.Update(newEmp);
        }

        await _employeeRepository.SaveChangesAsync(cancellationToken);

        if (request.RoleIds is not null)
        {
            // Diffed by RoleId (not name) — role names are only unique within a company, so a
            // name-based diff could pick up or drop another tenant's same-named role by mistake.
            // Only the user's company roles are edited here. Global roles (CompanyId = null, i.e. the
            // platform SuperAdmin) can never be in the target list, so diffing against them would
            // silently strip them on every save.
            // The platform SuperAdmin may additionally grant/revoke the company SuperAdmin role here.
            var currentRoles = await (
                    from ur in _db.UserRoles
                    join r in _db.Roles on ur.RoleId equals r.Id
                    where ur.UserId == user.Id && (r.CompanyId == user.CompanyId || r.CompanyId == null)
                    select r)
                .ToListAsync(cancellationToken);
            var currentRoleIds = currentRoles
                .Where(r => r.CompanyId == user.CompanyId || IsAssignableGlobalRole(r))
                .Select(r => r.Id)
                .ToList();
            var targetRoles = (await _roleManager.Roles
                    .Where(r => request.RoleIds.Contains(r.Id) && (r.CompanyId == user.CompanyId || r.CompanyId == null))
                    .ToListAsync(cancellationToken))
                .Where(r => r.CompanyId == user.CompanyId || IsAssignableGlobalRole(r))
                .ToList();
            var targetRoleIds = targetRoles.Select(r => r.Id).ToList();

            var toRemoveIds = currentRoleIds.Except(targetRoleIds).ToList();
            var toAddIds = targetRoleIds.Except(currentRoleIds).ToList();

            if (toRemoveIds.Count > 0)
            {
                var toRemove = await _db.UserRoles
                    .Where(ur => ur.UserId == user.Id && toRemoveIds.Contains(ur.RoleId))
                    .ToListAsync(cancellationToken);
                _db.UserRoles.RemoveRange(toRemove);
            }
            foreach (var roleId in toAddIds)
                _db.UserRoles.Add(new IdentityUserRole<int> { UserId = user.Id, RoleId = roleId });

            if (toRemoveIds.Count > 0 || toAddIds.Count > 0)
                await _db.SaveChangesAsync(cancellationToken);
        }

        return (true, null, null);
    }

    public async Task<(bool Ok, string? Error)> DeleteUserAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null || !await CanManageUserAsync(user, cancellationToken)) return (false, "İstifadəçi tapılmadı.");
        var emps = await _db.Employees.Where(e => e.UserId == id).ToListAsync(cancellationToken);
        foreach (var e in emps)
        {
            e.UserId = null;
            _employeeRepository.Update(e);
        }
        await _employeeRepository.SaveChangesAsync(cancellationToken);
        var res = await _userManager.DeleteAsync(user);
        if (!res.Succeeded)
            return (false, string.Join(" ", res.Errors.Select(x => x.Description)));
        return (true, null);
    }

    public async Task<List<RoleListItemDto>> GetRolesAsync(int? companyId = null, CancellationToken cancellationToken = default)
    {
        // Tenant-scoped: a company only ever sees its own roles. The global SuperAdmin role and
        // the CompanyId = null template roles are never listed here — they aren't editable by anyone
        // through this screen (templates are cloned per-company when a company is created).
        // A SuperAdmin managing another tenant's users/roles can target that company explicitly;
        // a tenant Admin is always confined to their own company regardless of what was requested.
        var effectiveCompanyId = _currentUserService.IsSuperAdmin && companyId is > 0
            ? companyId.Value
            : _currentUserService.CompanyId;

        // The platform SuperAdmin also sees the shared CompanySuperAdmin template, so they can set
        // its permissions (the ceiling for every company) and assign it from the Users screen.
        var includeCompanySuperAdmin = _currentUserService.IsSuperAdmin;

        return await _roleManager.Roles.AsNoTracking()
            .Where(r => r.CompanyId == effectiveCompanyId
                || (includeCompanySuperAdmin && r.CompanyId == null && r.NormalizedName == CompanySuperAdminNormalizedName))
            .OrderBy(r => r.CompanyId != null)
            .ThenBy(r => r.Id)
            .Select(r => new RoleListItemDto
            {
                Id = r.Id,
                Name = r.Name ?? "",
                NormalizedName = r.NormalizedName,
                CompanyId = r.CompanyId,
                RequiresRotatingPin = r.RequiresRotatingPin
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<AppRole?> FindOwnedRoleAsync(int id, CancellationToken cancellationToken)
    {
        // A SuperAdmin manages roles across every company, so a role lookup by id alone is enough —
        // the id itself already pins the row to its own company. A tenant Admin stays confined to
        // roles that belong to their own company.
        if (_currentUserService.IsSuperAdmin)
            return await _roleManager.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        var companyId = _currentUserService.CompanyId;
        return await _roleManager.Roles.FirstOrDefaultAsync(
            r => r.Id == id && r.CompanyId == companyId, cancellationToken);
    }

    public async Task<RoleListItemDto?> GetRoleByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var r = await FindOwnedRoleAsync(id, cancellationToken);
        if (r is null) return null;
        return new RoleListItemDto
        {
            Id = r.Id,
            Name = r.Name ?? "",
            NormalizedName = r.NormalizedName,
            CompanyId = r.CompanyId,
            RequiresRotatingPin = r.RequiresRotatingPin
        };
    }

    /// <summary>
    /// "SuperAdmin" is a reserved name — IsSuperAdmin is a plain role-NAME claim check (JWT claims
    /// can't carry CompanyId), so a tenant creating or renaming a role to this exact name would
    /// falsely grant themselves the platform-wide bypass the moment they're assigned to it.
    /// </summary>
    private static bool IsReservedRoleName(string normalizedName) =>
        normalizedName == AppRoles.SuperAdmin.ToUpperInvariant()
        || normalizedName == AppRoles.CompanySuperAdmin.ToUpperInvariant();

    public async Task<(int? PositionId, string? Error)> EnsurePositionForRoleAsync(int roleId, CancellationToken cancellationToken = default)
    {
        var role = await _db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        if (role?.CompanyId is not { } companyId)
            return (null, "Rol tapılmadı.");
        if (!IsSuperAdmin && companyId != _currentUserService.CompanyId)
            return (null, "Rol tapılmadı.");

        var position = await RolePositionSync.EnsureForRoleAsync(_db, companyId, role, cancellationToken);
        return (position.Id, null);
    }

    public Task BackfillRolePositionsAsync(int companyId, CancellationToken cancellationToken = default)
        => RolePositionSync.BackfillAsync(_db, companyId, cancellationToken);

    public async Task<(bool Ok, int? RoleId, string? Error)> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrEmpty(name)) return (false, null, "Rolun adını daxil edin.");

        // SuperAdmin may target any company via the form's Company field; a tenant Admin is
        // always confined to their own company regardless of what was submitted.
        var companyId = _currentUserService.IsSuperAdmin && request.CompanyId is > 0
            ? request.CompanyId.Value
            : _currentUserService.CompanyId;
        var normalized = name.ToUpperInvariant();
        if (IsReservedRoleName(normalized))
            return (false, null, "Bu rol adı sistem üçün ayrılıb.");

        var exists = await _roleManager.Roles.AnyAsync(
            r => r.CompanyId == companyId && r.NormalizedName == normalized, cancellationToken);
        if (exists) return (false, null, "Bu adda rol artıq mövcuddur.");

        var r = new AppRole
        {
            Name = name,
            NormalizedName = normalized,
            CompanyId = companyId,
            RequiresRotatingPin = request.RequiresRotatingPin
        };
        await CreateRoleDirectAsync(r, cancellationToken);
        await RolePositionSync.EnsureForRoleAsync(_db, companyId, r, cancellationToken);
        return (true, r.Id, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateRoleAsync(int id, UpdateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var r = await FindOwnedRoleAsync(id, cancellationToken);
        if (r is null) return (false, "Rol tapılmadı.");
        var newName = request.Name.Trim();
        var newNormalized = newName.ToUpperInvariant();
        if (r.CompanyId == null)
        {
            // Global roles keep their name — code and tokens identify them by it.
            if (newNormalized != r.NormalizedName)
                return (false, "Bu sistem rolunun adı dəyişdirilə bilməz.");
            r.RequiresRotatingPin = request.RequiresRotatingPin;
            await _db.SaveChangesAsync(cancellationToken);
            return (true, null);
        }
        if (IsReservedRoleName(newNormalized))
            return (false, "Bu rol adı sistem üçün ayrılıb.");
        var companyId = _currentUserService.CompanyId;
        var nameTaken = await _roleManager.Roles.AnyAsync(
            x => x.Id != id && x.CompanyId == companyId && x.NormalizedName == newNormalized, cancellationToken);
        if (nameTaken) return (false, "Bu adda rol artıq mövcuddur.");
        r.Name = newName;
        r.NormalizedName = newNormalized;
        r.RequiresRotatingPin = request.RequiresRotatingPin;
        var res = await _roleManager.UpdateAsync(r);
        if (!res.Succeeded) return (false, string.Join(" ", res.Errors.Select(x => x.Description)));
        await RolePositionSync.RenameForRoleAsync(_db, r.Id, r.Name!, cancellationToken);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> DeleteRoleAsync(int id, CancellationToken cancellationToken = default)
    {
        var r = await FindOwnedRoleAsync(id, cancellationToken);
        if (r is null) return (false, "Rol tapılmadı.");
        if (r.CompanyId == null)
            return (false, "Sistem rolu silinə bilməz.");
        if (string.Equals(r.Name, AppRoles.Admin, StringComparison.OrdinalIgnoreCase))
            return (false, "Sistem administratoru rolunu silmək olmaz.");
        var res = await _roleManager.DeleteAsync(r);
        if (!res.Succeeded) return (false, string.Join(" ", res.Errors.Select(x => x.Description)));
        await RolePositionSync.ReleaseForRoleAsync(_db, r.Id, cancellationToken);
        return (true, null);
    }

    public async Task<List<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        var hidden = await GetHiddenPermissionPredicateAsync(cancellationToken);

        var permissions = await _db.Permissions
            .AsNoTracking()
            .OrderBy(x => x.Module)
            .ThenBy(x => x.Action)
            .Select(x => new PermissionDto
            {
                Id = x.Id,
                Name = x.Name,
                DisplayName = x.DisplayName,
                Module = x.Module,
                Action = x.Action
            })
            .ToListAsync(cancellationToken);

        return permissions.Where(x => !hidden(x.Name)).ToList();
    }

    private static readonly HashSet<string> KnownPermissions = typeof(AppPermissions)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Which permissions the role editor must not offer: leftovers of removed modules (e.g. BscInvoice)
    /// for everyone; for a tenant also platform-only permissions and those of modules the company
    /// doesn't use — a store (Mağaza) sees no tables/kitchen/reservations, a company without the
    /// warehouse module sees no stock permissions, and so on. The SuperAdmin sees everything that exists.
    /// </summary>
    private async Task<Func<string, bool>> GetHiddenPermissionPredicateAsync(CancellationToken cancellationToken)
    {
        if (IsSuperAdmin)
            return name => !KnownPermissions.Contains(name) || name == AppPermissions.PosPrintOldReceipt;

        var s = await _db.CompanySettings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.CompanyId == _currentUserService.CompanyId, cancellationToken);

        // No settings row yet = defaults (restaurant, core modules on).
        var isStore = s?.ModuleDataSecimi == true;
        var anbar = s?.ModuleAnbar ?? true;
        var rezervasyon = s?.ModuleRezervasyon ?? true;
        var masaBolge = s?.ModuleMasaBolge ?? true;
        var filial = s?.ModuleFilial ?? true;
        var delivery = s is not null && (s.IntegrationWolt || s.IntegrationBolt || s.Integration189Delivery);

        return name =>
        {
            if (!KnownPermissions.Contains(name) || PlatformOnlyPermissions.Contains(name))
                return true;

            // Follows Receipt.View (ReceiptPermissionRules), so there is nothing to tick.
            if (name == AppPermissions.PosPrintOldReceipt)
                return true;

            // Nobody can hand out a permission they don't hold themselves. Their own permissions
            // are already capped by the CompanySuperAdmin template when the token is issued.
            if (!_currentUserService.HasPermission(name))
                return true;

            var group = name.Split('.')[0];

            if (isStore && (group is "RestaurantTable" or "RestaurantSection" or "Kitchen" or "Reservation"
                    || name is AppPermissions.OrdersServe or AppPermissions.PosMoveTable
                        or AppPermissions.PosTableServiceCharge or AppPermissions.PosRedirectUser))
                return true;

            if (!anbar && (group is "Warehouse" or "WarehouseStock" or "StockItem" or "StockCategory"
                    or "StockRequest" or "StockPurchase" || name == AppPermissions.PosWarehouseAmountChange))
                return true;

            if (!rezervasyon && group == "Reservation")
                return true;

            if (!masaBolge && group == "RestaurantSection")
                return true;

            if (!filial && name is AppPermissions.RestaurantCreate or AppPermissions.RestaurantDelete)
                return true;

            if (!delivery && group == "DeliveryIntegration")
                return true;

            return false;
        };
    }

    public async Task<List<int>> GetRolePermissionIdsAsync(int roleId, CancellationToken cancellationToken = default)
    {
        var role = await FindOwnedRoleAsync(roleId, cancellationToken);
        if (role is null) return new List<int>();

        return await _db.RolePermissions
            .AsNoTracking()
            .Where(x => x.RoleId == roleId)
            .Select(x => x.PermissionId)
            .ToListAsync(cancellationToken);
    }

    private async Task<List<int>> RolePermissionIdsOfUserAsync(User user, CancellationToken cancellationToken)
    {
        var roleIds = await _db.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r)
            .Where(r => r.CompanyId == user.CompanyId || r.CompanyId == null)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        return await _db.RolePermissions
            .AsNoTracking()
            .Where(x => roleIds.Contains(x.RoleId))
            .Select(x => x.PermissionId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<UserPermissionsDto?> GetUserPermissionsAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !await CanManageUserAsync(user, cancellationToken)) return null;

        var own = await _db.UserPermissions.AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new { x.PermissionId, x.IsGranted })
            .ToListAsync(cancellationToken);

        return new UserPermissionsDto
        {
            RolePermissionIds = await RolePermissionIdsOfUserAsync(user, cancellationToken),
            GrantedIds = own.Where(x => x.IsGranted).Select(x => x.PermissionId).ToList(),
            RevokedIds = own.Where(x => !x.IsGranted).Select(x => x.PermissionId).ToList()
        };
    }

    public async Task<(bool Ok, string? Error)> UpdateUserPermissionsAsync(
        int userId,
        UpdateUserPermissionsRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !await CanManageUserAsync(user, cancellationToken)) return (false, "İstifadəçi tapılmadı.");

        var granted = request.GrantedIds.Distinct().ToList();
        var revoked = request.RevokedIds.Distinct().ToList();
        if (granted.Intersect(revoked).Any())
            return (false, "Eyni icazə həm əlavə, həm götürülmüş ola bilməz.");

        var nameById = await _db.Permissions.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
        if (granted.Concat(revoked).Any(id => !nameById.ContainsKey(id)))
            return (false, "Seçilmiş icazələrdən bəziləri düzgün deyil.");

        // Same rule as for roles: what this page cannot offer (another module, a platform-only permission, one the caller
        // does not hold) is left exactly as it was, and nothing like it can be handed out through here.
        var hidden = await GetHiddenPermissionPredicateAsync(cancellationToken);
        var fromRoles = (await RolePermissionIdsOfUserAsync(user, cancellationToken)).ToHashSet();

        // Only the difference from the roles is kept: a grant of what a role gives, or a removal of what none gives, means nothing.
        granted = granted.Where(id => !hidden(nameById[id]) && !fromRoles.Contains(id)).ToList();
        revoked = revoked.Where(id => !hidden(nameById[id]) && fromRoles.Contains(id)).ToList();

        var existing = await _db.UserPermissions.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        var untouched = existing.Where(x => hidden(nameById.GetValueOrDefault(x.PermissionId, "")) ).ToList();
        _db.UserPermissions.RemoveRange(existing.Except(untouched));

        foreach (var id in granted)
            _db.UserPermissions.Add(new UserPermission { UserId = userId, PermissionId = id, IsGranted = true });
        foreach (var id in revoked)
            _db.UserPermissions.Add(new UserPermission { UserId = userId, PermissionId = id, IsGranted = false });

        await _db.SaveChangesAsync(cancellationToken);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateRolePermissionsAsync(
        int roleId,
        List<int> permissionIds,
        CancellationToken cancellationToken = default)
    {
        var role = await FindOwnedRoleAsync(roleId, cancellationToken);
        if (role is null) return (false, "Rol tapılmadı.");

        var distinctIds = permissionIds.Distinct().ToList();

        // Platform-only permissions (managing other companies) can never be granted to a tenant's
        // own roles, even if someone tries to force them through this endpoint directly.
        if (!IsSuperAdmin)
        {
            var blocked = await _db.Permissions
                .Where(x => distinctIds.Contains(x.Id) && PlatformOnlyPermissions.Contains(x.Name))
                .AnyAsync(cancellationToken);
            if (blocked)
                return (false, "Bu icazələri yalnız platforma administratoru idarə edə bilər.");
        }

        var validIds = await _db.Permissions
            .AsNoTracking()
            .Where(x => distinctIds.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        if (validIds.Count != distinctIds.Count)
            return (false, "Seçilmiş icazələrdən bəziləri düzgün deyil.");

        var existing = await _db.RolePermissions
            .Where(x => x.RoleId == roleId)
            .ToListAsync(cancellationToken);

        // The page only shows permissions that fit the company's business type and modules. The
        // ones it can't show are kept exactly as they were, so switching a module off and on again
        // doesn't strip roles of what they had — and nothing hidden can be granted through here.
        var hidden = await GetHiddenPermissionPredicateAsync(cancellationToken);
        var nameById = await _db.Permissions.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
        var keptHidden = existing
            .Where(x => nameById.TryGetValue(x.PermissionId, out var n) && hidden(n))
            .Select(x => x.PermissionId);
        distinctIds = distinctIds
            .Where(id => !hidden(nameById[id]))
            .Concat(keptHidden)
            .Distinct()
            .ToList();

        _db.RolePermissions.RemoveRange(existing);
        foreach (var permissionId in distinctIds)
        {
            _db.RolePermissions.Add(new RolePermission
            {
                RoleId = roleId,
                PermissionId = permissionId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        await SyncRolePermissionClaimsAsync(role, cancellationToken);
        return (true, null);
    }

    private async Task SyncRolePermissionClaimsAsync(AppRole role, CancellationToken cancellationToken)
    {
        // Written directly to AspNetRoleClaims — RoleManager.Add/RemoveClaimAsync re-validates the
        // role's name on every single call, which now legitimately fails (multiple companies share
        // role names) and silently drops the claim instead of persisting it.
        var existingClaims = await _db.RoleClaims
            .Where(x => x.RoleId == role.Id && x.ClaimType == "Permission")
            .ToListAsync(cancellationToken);
        var claimPermissions = existingClaims
            .Select(x => x.ClaimValue!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var dbPermissions = await _db.RolePermissions
            .AsNoTracking()
            .Where(x => x.RoleId == role.Id)
            .Select(x => x.Permission.Name)
            .ToListAsync(cancellationToken);

        var stale = existingClaims
            .Where(x => !dbPermissions.Contains(x.ClaimValue, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (stale.Count > 0)
            _db.RoleClaims.RemoveRange(stale);

        foreach (var missing in dbPermissions.Except(claimPermissions, StringComparer.OrdinalIgnoreCase))
        {
            _db.RoleClaims.Add(new IdentityRoleClaim<int>
            {
                RoleId = role.Id,
                ClaimType = "Permission",
                ClaimValue = missing
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<UserRoleRowDto>> GetUserRoleMappingsAsync(CancellationToken cancellationToken = default)
    {
        var companyId = _currentUserService.CompanyId;
        var query = from ur in _db.UserRoles
                     join u in _db.Users on ur.UserId equals u.Id
                     join role in _db.Roles on ur.RoleId equals role.Id
                     select new { u, role };

        if (!IsSuperAdmin)
            query = query.Where(x => x.u.CompanyId == companyId && !ProtectedUserIds.Contains(x.u.Id));

        return await query
            .OrderBy(x => x.u.Id).ThenBy(x => x.role.Name)
            .Select(x => new UserRoleRowDto
            {
                UserId = x.u.Id,
                UserFullName = x.u.FullName,
                UserName = x.u.UserName,
                Email = x.u.Email,
                RoleId = x.role.Id,
                RoleName = x.role.Name ?? ""
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<(bool Ok, string? Error)> AssignUserRoleAsync(AssignUserRoleRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(request.UserId.ToString());
        if (user is null) return (false, "İstifadəçi tapılmadı.");
        var role = await FindOwnedRoleAsync(request.RoleId, cancellationToken);
        if (role is null) return (false, "Rol tapılmadı.");
        if (user.CompanyId != _currentUserService.CompanyId || !await CanManageUserAsync(user, cancellationToken)) return (false, "İstifadəçi tapılmadı.");
        var alreadyAssigned = await _db.UserRoles.AnyAsync(
            ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken);
        if (alreadyAssigned) return (false, "İstifadəçidə bu rol artıq var.");
        await AddUserToRoleAsync(user, role, cancellationToken);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> RemoveUserRoleAsync(RemoveUserRoleRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(request.UserId.ToString());
        if (user is null) return (false, "İstifadəçi tapılmadı.");
        var role = await FindOwnedRoleAsync(request.RoleId, cancellationToken);
        if (role is null) return (false, "Rol tapılmadı.");
        if (user.CompanyId != _currentUserService.CompanyId || !await CanManageUserAsync(user, cancellationToken)) return (false, "İstifadəçi tapılmadı.");
        await RemoveUserFromRoleAsync(user, role, cancellationToken);
        return (true, null);
    }

    public async Task CloneDefaultRolesForCompanyAsync(int companyId, CancellationToken cancellationToken = default)
    {
        var alreadyProvisioned = await _roleManager.Roles.AnyAsync(r => r.CompanyId == companyId, cancellationToken);
        if (alreadyProvisioned)
            return;

        // The Admin template is cloned for every new company; a restaurant also gets its waiter and cashier.
        // Any further role the tenant creates itself on the Roles screen.
        var templates = await _roleManager.Roles
            .Where(r => r.CompanyId == null && r.NormalizedName == AppRoles.Admin.ToUpperInvariant())
            .ToListAsync(cancellationToken);

        foreach (var template in templates)
        {
            var clone = new AppRole { Name = template.Name, NormalizedName = template.NormalizedName, CompanyId = companyId };
            await CreateRoleDirectAsync(clone, cancellationToken);

            var templatePermissionIds = await _db.RolePermissions
                .AsNoTracking()
                .Where(x => x.RoleId == template.Id)
                .Select(x => x.PermissionId)
                .ToListAsync(cancellationToken);

            foreach (var permissionId in templatePermissionIds)
            {
                _db.RolePermissions.Add(new RolePermission { RoleId = clone.Id, PermissionId = permissionId });
            }
            await _db.SaveChangesAsync(cancellationToken);

            await SyncRolePermissionClaimsAsync(clone, cancellationToken);
            await RolePositionSync.EnsureForRoleAsync(_db, companyId, clone, cancellationToken);
        }

        // A company with no settings yet is a restaurant.
        var isStore = await _db.CompanySettings.AsNoTracking()
            .AnyAsync(x => x.CompanyId == companyId && x.ModuleDataSecimi, cancellationToken);
        if (!isStore)
            await CreateRestaurantStaffRolesAsync(companyId, cancellationToken);
    }

    public async Task EnsureCompanyAdminRoleAsync(int companyId, int userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(x => x.Id == userId && x.CompanyId == companyId, cancellationToken);
        var role = await _roleManager.Roles.FirstOrDefaultAsync(
            r => r.CompanyId == companyId && r.NormalizedName == AppRoles.Admin.ToUpperInvariant(), cancellationToken);
        if (user is not null && role is not null)
            await AddUserToRoleAsync(user, role, cancellationToken);
    }

    private async Task CreateRestaurantStaffRolesAsync(int companyId, CancellationToken cancellationToken)
    {
        foreach (var (name, permissions) in RestaurantStaffRoles.Permissions)
        {
            var role = new AppRole { Name = name, NormalizedName = name.ToUpperInvariant(), CompanyId = companyId };
            await CreateRoleDirectAsync(role, cancellationToken);

            var permissionIds = await _db.Permissions
                .Where(x => permissions.Contains(x.Name))
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);
            _db.RolePermissions.AddRange(permissionIds.Select(id => new RolePermission { RoleId = role.Id, PermissionId = id }));
            await _db.SaveChangesAsync(cancellationToken);

            await SyncRolePermissionClaimsAsync(role, cancellationToken);
            await RolePositionSync.EnsureForRoleAsync(_db, companyId, role, cancellationToken);
        }
    }

    public async Task<string?> ValidateCompanySuperAdminAsync(
        string userName, string email, string password, CancellationToken cancellationToken = default)
    {
        if (await _userManager.FindByEmailAsync(email.Trim()) is not null)
            return "Bu email ilə istifadəçi artıq mövcuddur.";
        if (await _userManager.FindByNameAsync(userName.Trim()) is not null)
            return "Bu istifadəçi adı artıq mövcuddur.";

        // The owner signs in with a code, like every staff member: the same code opens the admin panel and the POS.
        // A company just created has no store mode yet, so the code is digits only.
        if (!StaffCodeRules.IsValid(password.Trim(), allowLetters: false))
            return StaffCodeLengthMessage;

        return null;
    }

    public async Task<List<int>> GetUserIdsWithPermissionAsync(int companyId, string permission, CancellationToken cancellationToken = default)
    {
        var roleIds = await _db.RoleClaims
            .Where(c => c.ClaimType == "Permission" && c.ClaimValue == permission)
            .Select(c => c.RoleId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var superRoleIds = await _db.Roles
            .Where(r => r.Name == AppRoles.CompanySuperAdmin)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        var all = roleIds.Concat(superRoleIds).Distinct().ToList();
        return await (
            from ur in _db.UserRoles
            join u in _db.Users on ur.UserId equals u.Id
            where all.Contains(ur.RoleId) && u.CompanyId == companyId && u.IsActive
            select u.Id)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> UserHoldsPermissionAsync(int userId, int companyId, string permission, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || user.CompanyId != companyId || !user.IsActive)
            return false;

        var roleNames = await _userManager.GetRolesAsync(user);
        if (roleNames.Contains(AppRoles.CompanySuperAdmin) || roleNames.Contains(AppRoles.SuperAdmin))
            return true;

        var roleIds = await _db.Roles
            .Where(r => r.Name != null && roleNames.Contains(r.Name) && (r.CompanyId == companyId || r.CompanyId == null))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        return await _db.RoleClaims.AnyAsync(
            c => roleIds.Contains(c.RoleId) && c.ClaimType == "Permission" && c.ClaimValue == permission,
            cancellationToken);
    }

    public async Task<(int? UserId, string? Error)> VerifyApproverAsync(
        int companyId, string userName, string password, string requiredPermission, CancellationToken cancellationToken = default)
    {
        const string denied = "Təsdiq verən istifadəçi adı və ya şifrə yanlışdır.";
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            return (null, "Menecerin istifadəçi adı və şifrəsi yazılmalıdır.");

        var user = await _userManager.FindByNameAsync(userName.Trim());
        if (user is null || user.CompanyId != companyId || !user.IsActive)
            return (null, denied);
        if (!await _userManager.CheckPasswordAsync(user, password))
            return (null, denied);

        var roleNames = await _userManager.GetRolesAsync(user);
        if (roleNames.Contains(AppRoles.CompanySuperAdmin) || roleNames.Contains(AppRoles.SuperAdmin))
            return (user.Id, null);

        var roleIds = await _db.Roles
            .Where(r => r.Name != null && roleNames.Contains(r.Name) && (r.CompanyId == companyId || r.CompanyId == null))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        var holds = await _db.RoleClaims.AnyAsync(
            c => roleIds.Contains(c.RoleId) && c.ClaimType == "Permission" && c.ClaimValue == requiredPermission,
            cancellationToken);

        return holds ? (user.Id, null) : (null, "Bu istifadəçinin təsdiq vermək icazəsi yoxdur.");
    }

    public async Task<(bool Ok, string? Error)> CreateCompanySuperAdminAsync(
        int companyId, string fullName, string userName, string email, string password,
        CancellationToken cancellationToken = default)
    {
        var role = await _roleManager.Roles.FirstOrDefaultAsync(
            r => r.CompanyId == null && r.NormalizedName == CompanySuperAdminNormalizedName, cancellationToken);
        if (role is null)
            return (false, "CompanySuperAdmin rolu tapılmadı.");

        var user = new User
        {
            FullName = fullName.Trim(),
            UserName = userName.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            IsActive = true,
            CompanyId = companyId,
            WorkplaceType = EmployeeWorkplaceType.HeadOffice,
            Code = await _staff.HashAsync(companyId, password, cancellationToken),
            ProtectedCode = await _staff.ProtectAsync(companyId, password, cancellationToken),
            CanAccessAdminPanel = true,
            CanAccessFrontOffice = true
        };

        var res = await _userManager.CreateAsync(user);
        if (!res.Succeeded)
            return (false, string.Join(" ", res.Errors.Select(x => x.Description)));

        await AddUserToRoleAsync(user, role, cancellationToken);
        return (true, null);
    }
}