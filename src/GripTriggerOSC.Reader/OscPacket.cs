using System.Buffers.Binary;
using System.Text;

namespace GripTriggerOSC;

static class OscPacket
{
    /// <summary>An OSC boolean is expressed only by its type tag, T or F, with no argument data after it.</summary>
    public static byte[] EncodeBool(string address, bool value)
    {
        int addressLength = PaddedLength(address.Length);
        var packet = new byte[addressLength + 4];
        Encoding.ASCII.GetBytes(address, packet);
        packet[addressLength] = (byte)',';
        packet[addressLength + 1] = (byte)(value ? 'T' : 'F');
        return packet;
    }

    /// <summary>
    /// Reads the address of every message in a packet, including bundles, and the first argument if it is a string.
    /// Malformed parts are skipped.
    /// </summary>
    public static List<(string Address, string? Text)> Decode(ReadOnlySpan<byte> packet)
    {
        var messages = new List<(string, string?)>();
        Decode(packet, messages, depth: 0);
        return messages;
    }

    static void Decode(ReadOnlySpan<byte> data, List<(string, string?)> messages, int depth)
    {
        if (!TryReadString(ref data, out var address))
            return;

        if (address == "#bundle")
        {
            if (data.Length < 8 || depth > 8)
                return;
            data = data[8..]; // The time tag is not needed; messages are handled on arrival.
            while (data.Length >= 4)
            {
                int size = BinaryPrimitives.ReadInt32BigEndian(data);
                data = data[4..];
                if (size < 0 || size > data.Length)
                    return;
                Decode(data[..size], messages, depth + 1);
                data = data[size..];
            }
            return;
        }

        if (!address.StartsWith('/'))
            return;

        string? text = null;
        if (TryReadString(ref data, out var tags) && tags.StartsWith(",s") && TryReadString(ref data, out var value))
            text = value;
        messages.Add((address, text));
    }

    static bool TryReadString(ref ReadOnlySpan<byte> data, out string value)
    {
        value = "";
        int end = data.IndexOf((byte)0);
        if (end < 0 || PaddedLength(end) > data.Length)
            return false;
        value = Encoding.UTF8.GetString(data[..end]);
        data = data[PaddedLength(end)..];
        return true;
    }

    /// <summary>An OSC string ends with at least one 0 and is padded to a multiple of 4.</summary>
    static int PaddedLength(int length) => (length / 4 + 1) * 4;
}
