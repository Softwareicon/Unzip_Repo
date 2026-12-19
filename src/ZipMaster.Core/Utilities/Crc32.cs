namespace ZipMaster.Core.Utilities;

/// <summary>CRC-32 (IEEE 802.3, as used by ZIP), slice-by-8 implementation.</summary>
public sealed class Crc32
{
    private static readonly uint[] Table = BuildTable();
    private uint _crc = 0xFFFFFFFFu;

    public uint Value => ~_crc;

    public void Reset() => _crc = 0xFFFFFFFFu;

    public void Update(ReadOnlySpan<byte> data)
    {
        var crc = _crc;
        var table = Table;
        var i = 0;
        var length = data.Length;

        while (length - i >= 8)
        {
            crc ^= (uint)(data[i] | data[i + 1] << 8 | data[i + 2] << 16 | data[i + 3] << 24);
            crc = table[7 * 256 + (crc & 0xFF)] ^
                  table[6 * 256 + ((crc >> 8) & 0xFF)] ^
                  table[5 * 256 + ((crc >> 16) & 0xFF)] ^
                  table[4 * 256 + (crc >> 24)] ^
                  table[3 * 256 + data[i + 4]] ^
                  table[2 * 256 + data[i + 5]] ^
                  table[1 * 256 + data[i + 6]] ^
                  table[data[i + 7]];
            i += 8;
        }

        while (i < length)
        {
            crc = table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            i++;
        }

        _crc = crc;
    }

    public static uint Compute(ReadOnlySpan<byte> data)
    {
        var crc = new Crc32();
        crc.Update(data);
        return crc.Value;
    }

    private static uint[] BuildTable()
    {
        const uint polynomial = 0xEDB88320u;
        var table = new uint[8 * 256];
        for (uint i = 0; i < 256; i++)
        {
            var entry = i;
            for (var j = 0; j < 8; j++)
            {
                entry = (entry & 1) != 0 ? (entry >> 1) ^ polynomial : entry >> 1;
            }

            table[i] = entry;
        }

        for (var i = 0; i < 256; i++)
        {
            for (var slice = 1; slice < 8; slice++)
            {
                var previous = table[(slice - 1) * 256 + i];
                table[slice * 256 + i] = (previous >> 8) ^ table[previous & 0xFF];
            }
        }

        return table;
    }
}
