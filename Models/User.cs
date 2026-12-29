namespace Dmitry_Task5.Models;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsBlocked { get; set; }
    public bool IsConfirmed { get; set; }
    public DateTime? LastLogin { get; set; }
    public string Status => IsBlocked ? "Blocked" : IsConfirmed ? "Active" : "Unverified";

    public string? VerificationCodeHash { get; set; }
    public DateTime? VerificationExpires { get; set; }
    public int VerificationAttempts { get; set; }
    public DateTime? LastVerificationSent { get; set; }
}
