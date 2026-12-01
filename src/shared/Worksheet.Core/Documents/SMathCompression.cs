namespace Worksheet.Core;

// SMath Studio's SMZ stream packs two 12-bit LZW codes into three bytes,
// most significant nibble first. The dictionary starts with literal bytes.
internal static class SMathCompression
{
    internal static MemoryStream Decode(Stream input, int limit)
    {
        var output = new MemoryStream();
        var prefix = new int[4096];
        var suffix = new byte[4096];
        var scratch = new byte[4097];
        int bits = 0, buffer = 0, next = 256, previous = -1;
        int Code()
        {
            while (bits < 12)
            {
                int b = input.ReadByte();
                if (b < 0)
                {
                    if (bits > 4 || buffer != 0) throw new InvalidDataException("Truncated SMZ code.");
                    return -1;
                }
                buffer = (buffer << 8) | b; bits += 8;
            }
            bits -= 12;
            int code = buffer >> bits;
            buffer &= (1 << bits) - 1;
            return code;
        }
        for (int code = Code(); code >= 0; code = Code())
        {
            bool repeated = code == next;
            if (code > next || (repeated && previous < 0)) throw new InvalidDataException("Invalid SMZ dictionary code.");
            int entry = repeated ? previous : code, pos = scratch.Length;
            while (entry >= 256) { scratch[--pos] = suffix[entry]; entry = prefix[entry]; }
            byte first = (byte)entry;
            scratch[--pos] = first;
            if (output.Length + scratch.Length - pos + (repeated ? 1 : 0) > limit) throw new InvalidDataException("Expanded SMZ exceeds the supported file size.");
            output.Write(scratch, pos, scratch.Length - pos);
            if (repeated) output.WriteByte(first);
            if (previous >= 0 && next < 4096)
            {
                prefix[next] = previous; suffix[next] = first; next++;
            }
            previous = code;
        }
        output.Position = 0;
        return output;
    }
}
