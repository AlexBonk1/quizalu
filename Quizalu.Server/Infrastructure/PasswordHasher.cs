using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

public static class PasswordHasher
{
    public static bool VerifyPassword(string password, string storedHash)
    {
        string[] parts = storedHash.Split('$');
        if (parts.Length != 6) return false;

        // parts[0] = пустая строка (так как начинается с '$')
        // parts[1] = "argon2id"
        // parts[2] = "v=19"
        // parts[3] = "m=19456,t=2,p=1"
        string saltB64 = parts[4];
        string hashB64 = parts[5];

        byte[] salt = DecodeUnpaddedBase64(saltB64);
        byte[] expectedHash = DecodeUnpaddedBase64(hashB64);

        byte[] actualHash = Argon2idHash(password,salt);

        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    public static byte[] Argon2idHash(string password, byte[]? salt = null)
    {
        if (salt == null)
        {
            salt = RandomNumberGenerator.GetBytes(16);
        }

        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            DegreeOfParallelism = 1,
            MemorySize = 19456,   // KiB = 19 MiB
            Iterations = 2
        };
        return argon2.GetBytes(32);
    }

    public static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Argon2idHash(password, salt);

        string saltB64 = Convert.ToBase64String(salt).TrimEnd('=');
        string hashB64 = Convert.ToBase64String(hash).TrimEnd('=');

        return $"$argon2id$v=19$m=19456,t=2,p=1${saltB64}${hashB64}";
    }

    static byte[] DecodeUnpaddedBase64(string b64)
    {
        string padded = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
        return Convert.FromBase64String(padded);
    }

}