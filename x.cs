//changes for testing
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace PreMergeDemo
{
    public record UserHashRecord(
        string Username,
        string Role,
        string Sha256IdHash,
        string SaltBase64,
        string PasswordHashBase64
    );

    public static class UserHasher
    {
        public static string ComputeSha256(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                throw new ArgumentException("Input cannot be empty", nameof(input));

            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input.Trim().ToLowerInvariant()));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        public static (string SaltBase64, string HashBase64) HashPassword(string password, int iterations = 100_000)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Password cannot be empty", nameof(password));

            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                32
            );
            return (Convert.ToBase64String(salt), Convert.ToBase64String(hash));
        }

        public static bool VerifyPassword(string password, string saltBase64, string expectedHashBase64, int iterations = 100_000)
        {
            byte[] salt = Convert.FromBase64String(saltBase64);
            byte[] expected = Convert.FromBase64String(expectedHashBase64);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                32
            );
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }

        public static UserHashRecord BuildUserRecord(string username, string role, string password)
        {
            var idHash = ComputeSha256($"{username}:{role}");
            var (salt, pwdHash) = HashPassword(password);
            return new UserHashRecord(username, role, idHash, salt, pwdHash);
        }
    }

    public class UserHashProgram
    {
        public static void Main()
        {
            var inputs = new List<(string Username, string Role, string Password)>
            {
                ("alice", "admin", "Alice#Strong2026!"),
                ("bob", "developer", "Bob#DevPass2026!"),
                ("charlie", "reviewer", "Charlie#Safe2026!")
            };

            Console.WriteLine("=== USER HASH REPORT ===");
            foreach (var (username, role, password) in inputs)
            {
                var record = UserHasher.BuildUserRecord(username, role, password);
                bool verified = UserHasher.VerifyPassword(password, record.SaltBase64, record.PasswordHashBase64);
                Console.WriteLine($"User: {record.Username} ({record.Role})");
                Console.WriteLine($"  SHA-256 ID : {record.Sha256IdHash}");
                Console.WriteLine($"  Salt       : {record.SaltBase64}");
                Console.WriteLine($"  PBKDF2 Hash: {record.PasswordHashBase64}");
                Console.WriteLine($"  Verified   : {(verified ? "PASS" : "FAIL")}\n");
            }
        }
    }
}