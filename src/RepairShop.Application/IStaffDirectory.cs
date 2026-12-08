namespace RepairShop.Application;

public interface IStaffDirectory
{
    Task<IReadOnlyList<StaffMember>> ListAsync();
    Task<StaffRegistration> CreateAsync(string fullName, string email, string password, CancellationToken ct);
}

public sealed record StaffMember(string FullName, string Email, bool IsManager);

public sealed record StaffRegistration(bool Succeeded, bool DuplicateEmail, IReadOnlyList<string> Errors);
