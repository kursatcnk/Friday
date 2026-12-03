using System.Text;

namespace Friday.Core;

/// <summary>
/// Küçük bir QR kod üreticisi (ISO/IEC 18004): bayt kipi, M hata düzeltme seviyesi, sürüm 1–10 (en çok 213 bayt).
/// "Telefona gönder" bağlantısı için yeterli; dışarıdan paket gerekmez. Modüller [satır, sütun] olarak verilir, true koyu.
/// </summary>
public sealed class QrCode
{
    /// <summary>Sürüm başına blok başına hata düzeltme baytı (M seviyesi, sürüm 1–10).</summary>
    private static readonly int[] EccPerBlock = [-1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26];

    /// <summary>Sürüm başına blok sayısı (M seviyesi).</summary>
    private static readonly int[] Blocks = [-1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5];

    public const int MaxVersion = 10;

    private readonly bool[,] _modules;
    private readonly bool[,] _function;

    public int Version { get; }

    public int Size { get; }

    public int Mask { get; private set; }

    private QrCode(int version)
    {
        Version = version;
        Size = (version * 4) + 17;
        _modules = new bool[Size, Size];
        _function = new bool[Size, Size];
    }

    /// <summary>Koyu mu? (satır, sütun)</summary>
    public bool this[int row, int column] => _modules[row, column];

    /// <summary>Metni (UTF-8) en küçük uygun sürümle kodlar; sığmazsa ArgumentException.</summary>
    public static QrCode Encode(string text) => Encode(Encoding.UTF8.GetBytes(text));

    public static QrCode Encode(byte[] data)
    {
        for (var version = 1; version <= MaxVersion; version++)
        {
            var countBits = version < 10 ? 8 : 16;
            if (4 + countBits + (data.Length * 8) <= DataCodewords(version) * 8)
            {
                var code = new QrCode(version);
                code.Build(data, countBits);
                return code;
            }
        }

        throw new ArgumentException("Metin QR koda sığmayacak kadar uzun.", nameof(data));
    }

    private void Build(byte[] data, int countBits)
    {
        var capacity = DataCodewords(Version) * 8;
        var bits = new List<bool>(capacity);
        void Append(int value, int length)
        {
            for (var index = length - 1; index >= 0; index--)
            {
                bits.Add(((value >> index) & 1) != 0);
            }
        }

        Append(0b0100, 4);
        Append(data.Length, countBits);
        foreach (var value in data)
        {
            Append(value, 8);
        }

        Append(0, Math.Min(4, capacity - bits.Count));
        Append(0, (8 - (bits.Count % 8)) % 8);
        for (var pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11)
        {
            Append(pad, 8);
        }

        var codewords = new byte[bits.Count / 8];
        for (var index = 0; index < bits.Count; index++)
        {
            if (bits[index])
            {
                codewords[index >> 3] |= (byte)(1 << (7 - (index & 7)));
            }
        }

        DrawFunctionPatterns(this);
        DrawCodewords(Interleave(Version, codewords));

        var best = 0;
        var lowest = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            ApplyMask(mask);
            DrawFormatBits(mask);
            var penalty = Penalty();
            if (penalty < lowest)
            {
                (best, lowest) = (mask, penalty);
            }

            ApplyMask(mask);
        }

        Mask = best;
        ApplyMask(best);
        DrawFormatBits(best);
    }

    // ---------- Yapı ----------

    /// <summary>Sürümdeki ham veri modülü sayısı (işlev desenleri dışında kalan).</summary>
    internal static int RawDataModules(int version)
    {
        var result = ((16 * version) + 128) * version + 64;
        if (version >= 2)
        {
            var aligns = (version / 7) + 2;
            result -= ((25 * aligns) - 10) * aligns - 55;
            if (version >= 7)
            {
                result -= 36;
            }
        }

        return result;
    }

    internal static int DataCodewords(int version) => (RawDataModules(version) / 8) - (EccPerBlock[version] * Blocks[version]);

    internal static int EccLength(int version) => EccPerBlock[version];

    internal static int BlockCount(int version) => Blocks[version];

    /// <summary>Hizalama desenlerinin merkezleri.</summary>
    internal static int[] AlignmentPositions(int version)
    {
        if (version == 1)
        {
            return [];
        }

        var count = (version / 7) + 2;
        var step = ((version * 8) + (count * 3) + 5) / ((count * 4) - 4) * 2;
        var result = new int[count];
        result[0] = 6;
        for (int index = count - 1, position = (version * 4) + 17 - 7; index >= 1; index--, position -= step)
        {
            result[index] = position;
        }

        return result;
    }

    /// <summary>Bulucu, zamanlama, hizalama, biçim (geçici) ve sürüm desenlerini çizer, bu modülleri işlev olarak işaretler.</summary>
    internal static void DrawFunctionPatterns(QrCode code)
    {
        var size = code.Size;
        for (var index = 0; index < size; index++)
        {
            code.SetFunction(index, 6, index % 2 == 0);
            code.SetFunction(6, index, index % 2 == 0);
        }

        code.DrawFinder(3, 3);
        code.DrawFinder(size - 4, 3);
        code.DrawFinder(3, size - 4);

        var positions = AlignmentPositions(code.Version);
        var last = positions.Length - 1;
        for (var i = 0; i < positions.Length; i++)
        {
            for (var j = 0; j < positions.Length; j++)
            {
                if (!((i == 0 && j == 0) || (i == 0 && j == last) || (i == last && j == 0)))
                {
                    code.DrawAlignment(positions[i], positions[j]);
                }
            }
        }

        code.DrawFormatBits(0);
        code.DrawVersion();
    }

    /// <summary>Modül (sütun x, satır y).</summary>
    private void SetFunction(int x, int y, bool dark)
    {
        _modules[y, x] = dark;
        _function[y, x] = true;
    }

    internal bool IsFunction(int row, int column) => _function[row, column];

    private void DrawFinder(int x, int y)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && xx < Size && yy >= 0 && yy < Size)
                {
                    SetFunction(xx, yy, distance != 2 && distance != 4);
                }
            }
        }
    }

    private void DrawAlignment(int x, int y)
    {
        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                SetFunction(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
        }
    }

    /// <summary>M seviyesi ve maskenin 15 bitlik biçim bilgisi (BCH ve 0x5412 karıştırması dahil).</summary>
    internal static int FormatBits(int mask)
    {
        var data = mask; // M seviyesinin kodu 00.
        var remainder = data;
        for (var index = 0; index < 10; index++)
        {
            remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
        }

        return ((data << 10) | remainder) ^ 0x5412;
    }

    private void DrawFormatBits(int mask)
    {
        var bits = FormatBits(mask);
        bool Bit(int index) => ((bits >> index) & 1) != 0;
        for (var index = 0; index <= 5; index++)
        {
            SetFunction(8, index, Bit(index));
        }

        SetFunction(8, 7, Bit(6));
        SetFunction(8, 8, Bit(7));
        SetFunction(7, 8, Bit(8));
        for (var index = 9; index < 15; index++)
        {
            SetFunction(14 - index, 8, Bit(index));
        }

        for (var index = 0; index < 8; index++)
        {
            SetFunction(Size - 1 - index, 8, Bit(index));
        }

        for (var index = 8; index < 15; index++)
        {
            SetFunction(8, Size - 15 + index, Bit(index));
        }

        SetFunction(8, Size - 8, true);
    }

    /// <summary>Sürüm 7 ve üstünde 18 bitlik sürüm bilgisi.</summary>
    internal static int VersionBits(int version)
    {
        var remainder = version;
        for (var index = 0; index < 12; index++)
        {
            remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
        }

        return (version << 12) | remainder;
    }

    private void DrawVersion()
    {
        if (Version < 7)
        {
            return;
        }

        var bits = VersionBits(Version);
        for (var index = 0; index < 18; index++)
        {
            var dark = ((bits >> index) & 1) != 0;
            int a = Size - 11 + (index % 3), b = index / 3;
            SetFunction(a, b, dark);
            SetFunction(b, a, dark);
        }
    }

    // ---------- Veri ----------

    /// <summary>Veri baytlarını bloklara böler, her bloğa Reed–Solomon baytlarını ekler ve sırayla iç içe dizer.</summary>
    internal static byte[] Interleave(int version, byte[] data)
    {
        var blockCount = Blocks[version];
        var eccLength = EccPerBlock[version];
        var raw = RawDataModules(version) / 8;
        var shortBlocks = blockCount - (raw % blockCount);
        var shortLength = raw / blockCount;
        var divisor = ReedSolomonDivisor(eccLength);
        var blocks = new List<byte[]>();
        for (int index = 0, offset = 0; index < blockCount; index++)
        {
            var length = shortLength - eccLength + (index < shortBlocks ? 0 : 1);
            var chunk = data[offset..(offset + length)];
            offset += length;
            var ecc = ReedSolomonRemainder(chunk, divisor);
            var block = new byte[shortLength + 1];
            chunk.CopyTo(block, 0);
            ecc.CopyTo(block, block.Length - eccLength);
            blocks.Add(block);
        }

        var result = new List<byte>(raw);
        for (var i = 0; i < blocks[0].Length; i++)
        {
            for (var j = 0; j < blocks.Count; j++)
            {
                // Kısa bloklarda veri sonundaki boşluk atlanır.
                if (i != shortLength - eccLength || j >= shortBlocks)
                {
                    result.Add(blocks[j][i]);
                }
            }
        }

        return [.. result];
    }

    internal static byte[] ReedSolomonDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        byte root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = Multiply(result[j], root);
                if (j + 1 < degree)
                {
                    result[j] ^= result[j + 1];
                }
            }

            root = Multiply(root, 0x02);
        }

        return result;
    }

    internal static byte[] ReedSolomonRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var value in data)
        {
            var factor = (byte)(value ^ result[0]);
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (var index = 0; index < result.Length; index++)
            {
                result[index] ^= Multiply(divisor[index], factor);
            }
        }

        return result;
    }

    /// <summary>GF(2^8) çarpımı (x^8 + x^4 + x^3 + x^2 + 1).</summary>
    internal static byte Multiply(byte x, byte y)
    {
        var z = 0;
        for (var index = 7; index >= 0; index--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> index) & 1) * x;
        }

        return (byte)z;
    }

    /// <summary>Veri bitlerini sağ alttan başlayıp iki sütunluk zikzakla, işlev modüllerini atlayarak yerleştirir.</summary>
    private void DrawCodewords(byte[] data)
    {
        var bit = 0;
        for (var right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var vertical = 0; vertical < Size; vertical++)
            {
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    var upward = ((right + 1) & 2) == 0;
                    var y = upward ? Size - 1 - vertical : vertical;
                    if (!_function[y, x] && bit < data.Length * 8)
                    {
                        _modules[y, x] = ((data[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                        bit++;
                    }
                }
            }
        }
    }

    internal static bool MaskBit(int mask, int x, int y) => mask switch
    {
        0 => (x + y) % 2 == 0,
        1 => y % 2 == 0,
        2 => x % 3 == 0,
        3 => (x + y) % 3 == 0,
        4 => ((x / 3) + (y / 2)) % 2 == 0,
        5 => ((x * y) % 2) + ((x * y) % 3) == 0,
        6 => (((x * y) % 2) + ((x * y) % 3)) % 2 == 0,
        _ => (((x + y) % 2) + ((x * y) % 3)) % 2 == 0
    };

    private void ApplyMask(int mask)
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (!_function[y, x] && MaskBit(mask, x, y))
                {
                    _modules[y, x] = !_modules[y, x];
                }
            }
        }
    }

    /// <summary>Okunabilirlik cezası: uzun aynı renk dizileri, 2x2 bloklar, bulucuya benzeyen desenler ve renk dengesi.</summary>
    private int Penalty()
    {
        var penalty = 0;
        for (var pass = 0; pass < 2; pass++)
        {
            for (var a = 0; a < Size; a++)
            {
                var run = 1;
                for (var b = 1; b < Size; b++)
                {
                    bool Cell(int i) => pass == 0 ? _modules[a, i] : _modules[i, a];
                    if (Cell(b) == Cell(b - 1))
                    {
                        run++;
                        if (b == Size - 1 && run >= 5)
                        {
                            penalty += run - 2;
                        }
                    }
                    else
                    {
                        if (run >= 5)
                        {
                            penalty += run - 2;
                        }

                        run = 1;
                    }
                }

                // 1:1:3:1:1 bulucu benzeri desen (önünde ya da arkasında dört açık modül).
                for (var b = 0; b + 10 < Size; b++)
                {
                    bool At(int i) => pass == 0 ? _modules[a, b + i] : _modules[b + i, a];
                    var core = At(0) && !At(1) && At(2) && At(3) && At(4) && !At(5) && At(6);
                    var core2 = At(4) && !At(5) && At(6) && At(7) && At(8) && !At(9) && At(10);
                    if ((core && !At(7) && !At(8) && !At(9) && !At(10)) || (core2 && !At(0) && !At(1) && !At(2) && !At(3)))
                    {
                        penalty += 40;
                    }
                }
            }
        }

        var dark = 0;
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (_modules[y, x])
                {
                    dark++;
                }

                if (x + 1 < Size && y + 1 < Size && _modules[y, x] == _modules[y, x + 1] && _modules[y, x] == _modules[y + 1, x] && _modules[y, x] == _modules[y + 1, x + 1])
                {
                    penalty += 3;
                }
            }
        }

        var total = Size * Size;
        var deviation = Math.Abs((dark * 20) - (total * 10));
        penalty += ((deviation + total - 1) / total - 1) * 10;
        return Math.Max(0, penalty);
    }
}
