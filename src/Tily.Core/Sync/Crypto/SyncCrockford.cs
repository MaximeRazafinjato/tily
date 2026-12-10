using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncCrockford
{
    public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int BitsPerCharacter = 5;
    public const int GroupLength = 4;

    public static string Encode(ReadOnlySpan<byte> data, int characters)
    {
        var builder = new StringBuilder(characters);
        for (var index = 0; index < characters; index++)
        {
            builder.Append(Alphabet[BitsAt(data, index * BitsPerCharacter)]);
        }

        return builder.ToString();
    }

    public static byte[]? Decode(string characters, int byteCount)
    {
        var bits = characters.Length * BitsPerCharacter;
        if (bits < byteCount * 8)
        {
            return null;
        }

        var buffer = new byte[(bits + 7) / 8];
        for (var index = 0; index < characters.Length; index++)
        {
            var value = Alphabet.IndexOf(characters[index]);
            if (value < 0)
            {
                return null;
            }

            WriteBits(buffer, index * BitsPerCharacter, value);
        }

        return buffer.AsSpan(byteCount).IndexOfAnyExcept((byte)0) < 0
            ? buffer[..byteCount]
            : null;
    }

    public static string Normalize(string input)
    {
        var builder = new StringBuilder(input.Length);
        foreach (var character in input.ToUpperInvariant())
        {
            if (character == '-' || char.IsWhiteSpace(character))
            {
                continue;
            }

            builder.Append(character switch
            {
                'O' => '0',
                'I' or 'L' => '1',
                _ => character
            });
        }

        return builder.ToString();
    }

    public static string Group(string characters) =>
        string.Join('-', characters.Chunk(GroupLength).Select(group => new string(group)));

    private static int BitsAt(ReadOnlySpan<byte> data, int bitOffset)
    {
        var value = 0;
        for (var bit = 0; bit < BitsPerCharacter; bit++)
        {
            var position = bitOffset + bit;
            var byteIndex = position / 8;
            var set = byteIndex < data.Length && (data[byteIndex] & (0x80 >> (position % 8))) != 0;
            value = (value << 1) | (set ? 1 : 0);
        }

        return value;
    }

    private static void WriteBits(byte[] buffer, int bitOffset, int value)
    {
        for (var bit = 0; bit < BitsPerCharacter; bit++)
        {
            if ((value & (1 << (BitsPerCharacter - 1 - bit))) != 0)
            {
                var position = bitOffset + bit;
                buffer[position / 8] |= (byte)(0x80 >> (position % 8));
            }
        }
    }
}
