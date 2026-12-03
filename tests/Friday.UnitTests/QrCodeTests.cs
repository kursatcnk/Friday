using System.Text;
using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// QR kodlayıcı: standarttaki bilinen değerler (Reed–Solomon örneği, biçim ve sürüm bitleri) ve üretilen kodun bağımsız
/// bir çözücüyle geri okunması (biçim bitleri, maske, zikzak, blok ayrıştırma, hata düzeltme sendromları, bayt kipi).
/// </summary>
public class QrCodeTests
{
    [Fact]
    public void ReedSolomonMatchesStandardExample()
    {
        // "HELLO WORLD", sürüm 1-M (Thonky QR öğreticisindeki örnek).
        byte[] data = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17];
        var ecc = QrCode.ReedSolomonRemainder(data, QrCode.ReedSolomonDivisor(10));
        Assert.Equal([196, 35, 39, 119, 235, 215, 231, 226, 93, 23], ecc);
    }

    [Theory]
    [InlineData(0, 0b101010000010010)]
    [InlineData(1, 0b101000100100101)]
    [InlineData(5, 0b100000011001110)]
    [InlineData(7, 0b100101010100000)]
    public void FormatBitsMatchStandard(int mask, int bits) => Assert.Equal(bits, QrCode.FormatBits(mask));

    [Theory]
    [InlineData(7, 0x07C94)]
    [InlineData(8, 0x085BC)]
    [InlineData(10, 0x0A4D3)]
    public void VersionBitsMatchStandard(int version, int bits) => Assert.Equal(bits, QrCode.VersionBits(version));

    [Theory]
    [InlineData(1, 14)]
    [InlineData(2, 26)]
    [InlineData(3, 42)]
    [InlineData(4, 62)]
    [InlineData(5, 84)]
    [InlineData(6, 106)]
    [InlineData(7, 122)]
    [InlineData(8, 152)]
    [InlineData(9, 180)]
    [InlineData(10, 213)]
    public void CapacityMatchesStandard(int version, int bytes)
    {
        Assert.Equal(version, QrCode.Encode(new byte[bytes]).Version);
        if (version < QrCode.MaxVersion)
        {
            Assert.Equal(version + 1, QrCode.Encode(new byte[bytes + 1]).Version);
        }
    }

    [Fact]
    public void TooLongThrows() => Assert.Throws<ArgumentException>(() => QrCode.Encode(new string('a', 214)));

    [Fact]
    public void AlignmentPositionsMatchStandard()
    {
        Assert.Empty(QrCode.AlignmentPositions(1));
        Assert.Equal([6, 18], QrCode.AlignmentPositions(2));
        Assert.Equal([6, 22, 38], QrCode.AlignmentPositions(7));
        Assert.Equal([6, 28, 50], QrCode.AlignmentPositions(10));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("http://192.168.1.20:8766/al/3f9a")]
    [InlineData("http://192.168.1.20:8766/al/3f9a0c55e1d24b7f8a6c0d1e2f304152")]
    [InlineData("Toplantı notu: perşembe 14.00, ödev teslimi cuma. Çiğdem'e haber ver; ışıkları kapat. 😊")]
    [InlineData("https://www.example.com/arama?q=friday+asistan&kaynak=telefon&dil=tr&sayfa=1&sirala=yeni&filtre=hepsi&x=1234567890")]
    [InlineData(150)]
    [InlineData(200)]
    [InlineData(213)]
    public void RoundTripsThroughIndependentDecoder(object input)
    {
        var text = input is int length ? string.Concat(Enumerable.Range(0, length).Select(index => (char)('a' + (index % 26)))) : (string)input;
        var code = QrCode.Encode(text);
        Assert.Equal(text, Decode(code));
    }

    [Fact]
    public void DrawsFindersTimingAndDarkModule()
    {
        var code = QrCode.Encode("http://192.168.1.20:8766/al/abc");
        var size = code.Size;
        foreach (var (top, left) in new[] { (0, 0), (0, size - 7), (size - 7, 0) })
        {
            for (var row = 0; row < 7; row++)
            {
                for (var column = 0; column < 7; column++)
                {
                    var ring = Math.Max(Math.Abs(row - 3), Math.Abs(column - 3));
                    Assert.Equal(ring != 2, code[top + row, left + column]);
                }
            }
        }

        for (var index = 8; index < size - 8; index++)
        {
            Assert.Equal(index % 2 == 0, code[6, index]);
            Assert.Equal(index % 2 == 0, code[index, 6]);
        }

        Assert.True(code[size - 8, 8]);
    }

    /// <summary>Kodlayıcıdan bağımsız okuma: yalnızca standardın yerleşim kurallarını kullanır.</summary>
    private static string Decode(QrCode code)
    {
        var size = code.Size;
        var version = (size - 17) / 4;

        // Biçim bitleri (sol üst kopya) ve sağ üst/sol alt kopyası aynı olmalı.
        var first = 0;
        var second = 0;
        for (var index = 0; index < 15; index++)
        {
            var (x, y) = index <= 5 ? (8, index) : index == 6 ? (8, 7) : index == 7 ? (8, 8) : index == 8 ? (7, 8) : (14 - index, 8);
            first |= (code[y, x] ? 1 : 0) << index;
            var (x2, y2) = index < 8 ? (size - 1 - index, 8) : (8, size - 15 + index);
            second |= (code[y2, x2] ? 1 : 0) << index;
        }

        Assert.Equal(first, second);
        var format = first ^ 0x5412;
        Assert.Equal(0, format >> 13); // M seviyesi
        var mask = (format >> 10) & 7;
        Assert.Equal(code.Mask, mask);
        Assert.Equal(first, QrCode.FormatBits(mask));

        if (version >= 7)
        {
            var bits = 0;
            for (var index = 0; index < 18; index++)
            {
                bits |= (code[index / 3, size - 11 + (index % 3)] ? 1 : 0) << index;
            }

            Assert.Equal(QrCode.VersionBits(version), bits);
        }

        // Zikzak okuma ve maskeyi kaldırma.
        var raw = QrCode.RawDataModules(version) / 8;
        var codewords = new byte[raw];
        var bit = 0;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var vertical = 0; vertical < size; vertical++)
            {
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    var y = ((right + 1) & 2) == 0 ? size - 1 - vertical : vertical;
                    if (!code.IsFunction(y, x) && bit < raw * 8)
                    {
                        if (code[y, x] ^ QrCode.MaskBit(mask, x, y))
                        {
                            codewords[bit >> 3] |= (byte)(1 << (7 - (bit & 7)));
                        }

                        bit++;
                    }
                }
            }
        }

        Assert.Equal(raw * 8, bit);

        // Blokları ayır: önce veri baytları sırayla, sonra hata düzeltme baytları.
        var blockCount = QrCode.BlockCount(version);
        var ecc = QrCode.EccLength(version);
        var shortBlocks = blockCount - (raw % blockCount);
        var shortLength = raw / blockCount;
        var blocks = Enumerable.Range(0, blockCount).Select(index => new List<byte>()).ToList();
        var position = 0;
        var longestData = shortLength - ecc + 1;
        for (var i = 0; i < longestData; i++)
        {
            for (var j = 0; j < blockCount; j++)
            {
                if (i < shortLength - ecc || j >= shortBlocks)
                {
                    blocks[j].Add(codewords[position++]);
                }
            }
        }

        var data = blocks.SelectMany(block => block).ToList();
        for (var i = 0; i < ecc; i++)
        {
            for (var j = 0; j < blockCount; j++)
            {
                blocks[j].Add(codewords[position++]);
            }
        }

        Assert.Equal(raw, position);

        // Her blokta sendromlar sıfır: polinom α^0 … α^(ecc-1) noktalarında sıfırlanır.
        foreach (var block in blocks)
        {
            byte alpha = 1;
            for (var i = 0; i < ecc; i++)
            {
                byte value = 0;
                foreach (var coefficient in block)
                {
                    value = (byte)(QrCode.Multiply(value, alpha) ^ coefficient);
                }

                Assert.Equal(0, value);
                alpha = QrCode.Multiply(alpha, 2);
            }
        }

        // Bayt kipi: 0100, uzunluk, baytlar.
        var stream = data.SelectMany(value => Enumerable.Range(0, 8).Select(index => ((value >> (7 - index)) & 1) != 0)).ToList();
        var cursor = 0;
        int Read(int length)
        {
            var result = 0;
            for (var index = 0; index < length; index++)
            {
                result = (result << 1) | (stream[cursor++] ? 1 : 0);
            }

            return result;
        }

        Assert.Equal(0b0100, Read(4));
        var count = Read(version < 10 ? 8 : 16);
        var bytes = Enumerable.Range(0, count).Select(_ => (byte)Read(8)).ToArray();
        return Encoding.UTF8.GetString(bytes);
    }
}
