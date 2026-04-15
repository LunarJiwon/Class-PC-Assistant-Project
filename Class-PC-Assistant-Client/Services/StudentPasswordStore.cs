using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ClassroomControl.Student.Wpf.Services
{
    public static class StudentPasswordStore
    {
        private const string PasswordFileName = "shutdown-password.sha256";

        public static string PasswordFilePath
        {
            get
            {
                var root = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "ClassroomControl",
                    "Student");
                return Path.Combine(root, PasswordFileName);
            }
        }

        public static bool IsConfigured => File.Exists(PasswordFilePath);

        public static void SetPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new ArgumentException("Password cannot be empty.", nameof(password));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(PasswordFilePath));
            File.WriteAllText(PasswordFilePath, ComputeHash(password), Encoding.UTF8);
        }

        public static bool VerifyPassword(string password)
        {
            if (!File.Exists(PasswordFilePath))
            {
                return false;
            }

            var expectedHash = File.ReadAllText(PasswordFilePath, Encoding.UTF8).Trim();
            var actualHash = ComputeHash(password ?? string.Empty);
            return string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase);
        }

        private static string ComputeHash(string value)
        {
            using (var sha256 = SHA256.Create())
            {
                var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
                var builder = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes)
                {
                    builder.Append(b.ToString("x2"));
                }

                return builder.ToString();
            }
        }
    }
}
