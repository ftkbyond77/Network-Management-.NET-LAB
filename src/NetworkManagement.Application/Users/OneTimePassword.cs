using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace NetworkManagement.Application.Users;

/// <summary>
/// The six digits of an authenticator app (RFC 6238). App and server share a
/// secret, and both calculate the code from it and the current time.
/// </summary>
public static class OneTimePassword
{
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;

    public static byte[] CreateSecret() => RandomNumberGenerator.GetBytes(20);

    public static long GetStep(DateTime utc) => new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeSeconds() / StepSeconds;

    /// <summary>Authenticator apps expect SHA-1. It is safe in this use, unlike for signatures.</summary>
    public static string GetCode(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
#pragma warning disable CA5350 // Required by the standard.
        var hash = HMACSHA1.HashData(secret, counter);
#pragma warning restore CA5350
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(hash[^1] & 0xF)) & 0x7FFFFFFF;
        return (number % 1_000_000).ToString("D6");
    }

    /// <summary>Accepts one step before and after, because clocks differ a little.</summary>
    /// <param name="lastUsedStep">Codes up to this step are refused, so nobody can use a seen code again.</param>
    /// <returns>The step of the code, or null when it is wrong.</returns>
    public static long? Verify(byte[] secret, string code, DateTime utc, long lastUsedStep)
    {
        var now = GetStep(utc);

        for (var step = Math.Max(now - 1, lastUsedStep + 1); step <= now + 1; step++)
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(GetCode(secret, step)), Encoding.UTF8.GetBytes(code)))
                return step;

        return null;
    }

    public static string ToBase32(ReadOnlySpan<byte> data)
    {
        var text = new StringBuilder();
        int buffer = 0, bits = 0;

        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            for (; bits >= 5; bits -= 5)
                text.Append(Base32[(buffer >> (bits - 5)) & 31]);
            buffer &= (1 << bits) - 1;
        }

        if (bits > 0) text.Append(Base32[(buffer << (5 - bits)) & 31]);
        return text.ToString();
    }
}
