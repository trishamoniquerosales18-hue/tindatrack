using System;
using System.Security.Cryptography;

namespace TindaTrack
{
    /// <summary>
    /// Raised when the BCrypt library is missing, damaged or cannot be loaded.
    /// Screens catch this and show <see cref="PasswordHelper.UnavailableMessage"/>
    /// instead of letting an assembly-load failure escape.
    /// </summary>
    public sealed class PasswordHashingException : Exception
    {
        public PasswordHashingException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }

    /// <summary>
    /// Password hashing. New passwords use BCrypt (from the BCrypt.Net-Next
    /// NuGet package); the PBKDF2 verifier is kept so accounts created by older
    /// TindaTrack builds can still sign in once and are silently upgraded to
    /// BCrypt afterwards.
    /// </summary>
    public static class PasswordHelper
    {
        private const int WorkFactor = 12;

        private const int SaltSize = 16;
        private const int HashSize = 32;

        internal const string UnavailableMessage =
            "Password security is unavailable because the BCrypt library could not be loaded. " +
            "Repair or reinstall TindaTrack, then try again.";

        public static string HashPassword(string password)
        {
            try
            {
                return BcryptHash(password ?? string.Empty);
            }
            catch (Exception ex)
            {
                throw new PasswordHashingException(UnavailableMessage, ex);
            }
        }

        /// <summary>
        /// Verifies a BCrypt hash or a legacy PBKDF2 hash. Throws
        /// <see cref="PasswordHashingException"/> only when BCrypt itself cannot
        /// run; a plain wrong password returns false.
        /// </summary>
        public static bool VerifyPassword(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
            {
                return false;
            }

            if (IsBCryptHash(storedHash))
            {
                try
                {
                    return BcryptVerify(password ?? string.Empty, storedHash);
                }
                catch (Exception ex)
                {
                    throw new PasswordHashingException(UnavailableMessage, ex);
                }
            }

            try
            {
                return VerifyLegacy(password, storedHash);
            }
            catch
            {
                // A malformed legacy hash is simply not a match.
                return false;
            }
        }

        /// <summary>True for a PBKDF2 hash from a pre-BCrypt build.</summary>
        public static bool IsLegacyHash(string storedHash)
        {
            return !string.IsNullOrEmpty(storedHash) && !IsBCryptHash(storedHash);
        }

        private static bool IsBCryptHash(string storedHash)
        {
            return storedHash.StartsWith("$2a$", StringComparison.Ordinal)
                || storedHash.StartsWith("$2b$", StringComparison.Ordinal)
                || storedHash.StartsWith("$2y$", StringComparison.Ordinal);
        }

        // Every BCrypt.Net call lives in one of these two methods. If the
        // assembly is missing or fails strong-name validation, the failure is
        // raised at the call site inside the try block above instead of during
        // JIT of HashPassword/VerifyPassword (where it could not be caught).
        private static string BcryptHash(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
        }

        private static bool BcryptVerify(string password, string storedHash)
        {
            return BCrypt.Net.BCrypt.Verify(password, storedHash);
        }

        private static bool VerifyLegacy(string password, string storedHash)
        {
            string[] parts = storedHash.Split('.');

            if (parts.Length != 3)
            {
                return false;
            }

            int iterations = int.Parse(parts[0]);
            byte[] salt = Convert.FromBase64String(parts[1]);
            byte[] expectedHash = Convert.FromBase64String(parts[2]);

            if (iterations <= 0 || salt.Length != SaltSize ||
                expectedHash.Length != HashSize)
            {
                return false;
            }

            using (var pbkdf2 = new Rfc2898DeriveBytes(
                password ?? string.Empty, salt, iterations))
            {
                byte[] actualHash = pbkdf2.GetBytes(HashSize);

                int difference = 0;

                for (int i = 0; i < HashSize; i++)
                {
                    difference |= actualHash[i] ^ expectedHash[i];
                }

                return difference == 0;
            }
        }
    }
}
