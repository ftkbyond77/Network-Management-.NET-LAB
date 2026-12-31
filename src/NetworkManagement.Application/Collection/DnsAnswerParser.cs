using System.Buffers.Binary;
using System.Net;

namespace NetworkManagement.Application.Collection;

public record DnsAnswer(string Name, IReadOnlyList<IPAddress> Addresses);

/// <summary>
/// Reads the addresses from a DNS answer, so that connections can show a name
/// next to the address. Input is untrusted.
/// </summary>
public static class DnsAnswerParser
{
    private const int HeaderLength = 12;
    private const int MaxAnswers = 20;

    /// <returns>Null for a question, a damaged message, or an answer without addresses.</returns>
    public static DnsAnswer? Read(ReadOnlySpan<byte> message)
    {
        if (message.Length <= HeaderLength || (message[2] & 0x80) == 0 || DnsQueryParser.ReadQuestion(message) is not { } name)
            return null;

        // The question comes again before the answers: name, type and class.
        var position = SkipName(message, HeaderLength) + 4;
        var answers = Math.Min(BinaryPrimitives.ReadUInt16BigEndian(message[6..]), (ushort)MaxAnswers);
        var addresses = new List<IPAddress>();

        for (var i = 0; i < answers; i++)
        {
            position = SkipName(message, position);
            if (position + 10 > message.Length)
                break;

            var type = BinaryPrimitives.ReadUInt16BigEndian(message[position..]);
            int length = BinaryPrimitives.ReadUInt16BigEndian(message[(position + 8)..]);
            position += 10;

            if (position + length > message.Length)
                break;

            // Type 1 is an IPv4 address, type 28 an IPv6 address.
            if ((type == 1 && length == 4) || (type == 28 && length == 16))
                addresses.Add(new IPAddress(message.Slice(position, length)));

            position += length;
        }

        return addresses.Count == 0 ? null : new DnsAnswer(name, addresses);
    }

    /// <returns>The position after the name; past the end when the message is damaged.</returns>
    private static int SkipName(ReadOnlySpan<byte> message, int position)
    {
        while (position < message.Length)
        {
            int length = message[position];
            if (length == 0) return position + 1;
            if (length >= 0xC0) return position + 2;
            position += length + 1;
        }

        return message.Length;
    }
}
