using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>Checks usernames and passwords. Passwords are stored hashed, never as plain text.</summary>
public class AuthService
{
    private readonly NexusDbContext _db;
    private readonly PasswordHasher<User> _hasher = new();

    public AuthService(NexusDbContext db) => _db = db;

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    /// <summary>Returns the user when the username and password match, otherwise null.</summary>
    public async Task<User?> ValidateAsync(string username, string password)
    {
        var user = await _db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Username == username && u.IsActive == true);

        if (user is null) return null;

        var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }
}
