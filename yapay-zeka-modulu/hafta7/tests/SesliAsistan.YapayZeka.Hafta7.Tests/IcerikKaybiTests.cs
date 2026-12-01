using System.IO.Compression;
using FluentAssertions;
using SesliAsistan.YapayZeka.Hafta7.Olcum;

namespace SesliAsistan.YapayZeka.Hafta7.Tests;

public class IcerikKaybiTests
{
    [Fact]
    public void AyniMetin_KayipSifir()
        => IcerikKaybi.Hesapla("Veri yapıları bellekte tutulur.", "Veri yapıları bellekte tutulur.").KayipOrani.Should().Be(0);

    [Fact]
    public void EksikKelimeler_OranOlarakVerilir()
    {
        // 10 kelimenin 1'i eksik => %10
        var r = IcerikKaybi.Hesapla("a b c d e f g h i j", "a b c d e f g h i");
        r.KayipOrani.Should().BeApproximately(0.10, 1e-9);
        r.EnCokKaybolan.Should().ContainSingle().Which.Kelime.Should().Be("j");
    }

    [Fact]
    public void SiraDegismesi_KayipSayilmaz_FazlaKelimeCezalandirilmaz()
        => IcerikKaybi.Hesapla("bir iki üç", "üç iki bir dört beş").KayipOrani.Should().Be(0);

    [Fact]
    public void TekrarlananKelime_KirpilarakSayilir()
        => IcerikKaybi.Hesapla("tablo tablo tablo hücre", "tablo hücre").KayipOrani.Should().BeApproximately(0.5, 1e-9);

    [Fact]
    public void DocxReferansi_TabloDahilTumMetniOkur()
    {
        var yol = Path.Combine(Path.GetTempPath(), $"ref_{Guid.NewGuid():N}.docx");
        try
        {
            using (var zip = ZipFile.Open(yol, ZipArchiveMode.Create))
            {
                var e = zip.CreateEntry("word/document.xml");
                using var w = new StreamWriter(e.Open());
                w.Write("""
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>
                <w:p><w:r><w:t>Başlık</w:t></w:r></w:p>
                <w:tbl><w:tr><w:tc><w:p><w:r><w:t>Hücre</w:t><w:tab/><w:t>içi</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
                </w:body></w:document>
                """);
            }
            var metin = IcerikKaybi.ReferansOku(yol);
            metin.Should().Contain("Başlık").And.Contain("Hücre içi");
        }
        finally { File.Delete(yol); }
    }
}
