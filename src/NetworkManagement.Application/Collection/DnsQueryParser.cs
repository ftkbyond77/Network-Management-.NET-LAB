using System.Text;

namespace NetworkManagement.Application.Collection;

/// <summary>Reads the queried name from a DNS message (RFC 1035). Input is untrusted.</summary>
public static class DnsQueryParser
{
    private const int HeaderLength = 12;

    /// <returns>The name in lower case, or null for a response or a malformed message.</returns>
    public static string? ReadName(ReadOnlySpan<byte> message) =>
        message.Length <= HeaderLength || (message[2] & 0x80) != 0 ? null : ReadQuestion(message);

    /// <summary>The name in the question part, which answers repeat.</summary>
    internal static string? ReadQuestion(ReadOnlySpan<byte> message)
    {
        var questions = (message[4] << 8) | message[5];
        if (questions == 0)
            return null;

        var name = new StringBuilder();
        var position = HeaderLength;

        while (position < message.Length)
        {
            int length = message[position++];

            if (length == 0)
                return name.Length == 0 ? null : name.ToString();

            // 63 is the longest label. Larger values are compression pointers,
            // which a question never needs.
            if (length > 63 || position + length > message.Length || name.Length + length > 253)
                return null;

            if (name.Length > 0)
                name.Append('.');

            foreach (var value in message.Slice(position, length))
            {
                if (value is <= 32 or >= 127)
                    return null;

                name.Append(char.ToLowerInvariant((char)value));
            }

            position += length;
        }

        return null;
    }
}
