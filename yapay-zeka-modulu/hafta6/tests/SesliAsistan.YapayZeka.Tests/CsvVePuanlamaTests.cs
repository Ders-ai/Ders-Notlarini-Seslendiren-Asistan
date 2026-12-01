using FluentAssertions;
using SesliAsistan.YapayZeka.Olcum;

namespace SesliAsistan.YapayZeka.Tests;

public class CsvVePuanlamaTests
{
    [Fact]
    public void YazilanCsv_AyniDegerlerleOkunur()
    {
        var yol = Path.Combine(Path.GetTempPath(), $"csv_{Guid.NewGuid():N}.csv");
        try
        {
            Csv.Yaz(yol, new[] { "terim", "tanim", "dogru" }, new[]
            {
                new[] { "Hücre", "Canlıların \"en küçük\" birimi; yapı taşı", "E" },
                new[] { "Zar", "çok\nsatırlı", "h" }
            });
            var satirlar = Csv.Oku(yol);
            satirlar.Should().HaveCount(2);
            satirlar[0]["tanim"].Should().Be("Canlıların \"en küçük\" birimi; yapı taşı");
            satirlar[1]["tanim"].Should().Be("çok\nsatırlı");
        }
        finally { File.Delete(yol); }
    }

    [Fact]
    public void Puanlama_EtiketsizSatirlariSaymaz()
    {
        var satirlar = new[]
        {
            new Dictionary<string, string> { ["dogru"] = "E" },
            new Dictionary<string, string> { ["dogru"] = "evet" },
            new Dictionary<string, string> { ["dogru"] = "H" },
            new Dictionary<string, string> { ["dogru"] = "" }
        };
        var o = Puanlama.Hesapla(satirlar, "dogru");
        o.Toplam.Should().Be(4);
        o.Etiketli.Should().Be(3);
        o.Oran.Should().BeApproximately(2.0 / 3, 1e-9);
    }

    [Fact]
    public void Puanlama_HicEtiketYoksa_OranUretmez()
    {
        Puanlama.Hesapla(new[] { new Dictionary<string, string>() }, "dogru").Oran.Should().BeNull();
    }
}
