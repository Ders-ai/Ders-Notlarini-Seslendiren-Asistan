using System.Text.RegularExpressions;
using FluentAssertions;
using SesliAsistan.Business.Services;

namespace SesliAsistan.Tests;

/// <summary>FG-3: Ses dosyası bağlantılarının süreli imzası.</summary>
public class AudioUrlSignerTests
{
    private static (long Expires, string Sig) Parse(string url)
    {
        var m = Regex.Match(url, @"expires=(\d+)&sig=([0-9a-f]+)$");
        m.Success.Should().BeTrue(url);
        return (long.Parse(m.Groups[1].Value), m.Groups[2].Value);
    }

    [Fact]
    public void CreateUrl_UretilenBaglanti_GecerliSayilir()
    {
        var signer = TestHelpers.AudioSigner;
        var id = Guid.NewGuid();

        var url = signer.CreateUrl(id);
        var (expires, sig) = Parse(url);

        url.Should().StartWith($"/api/v1/audio/{id}?");
        signer.IsValid(id, expires, sig).Should().BeTrue();
    }

    [Fact]
    public void IsValid_BaskaSesKimligiIleKullanilanImza_Reddedilir()
    {
        var signer = TestHelpers.AudioSigner;
        var (expires, sig) = Parse(signer.CreateUrl(Guid.NewGuid()));

        signer.IsValid(Guid.NewGuid(), expires, sig).Should().BeFalse();
    }

    [Fact]
    public void IsValid_SuresiDolmusBaglanti_Reddedilir()
    {
        var signer = TestHelpers.AudioSigner;
        var id = Guid.NewGuid();
        var (expires, sig) = Parse(signer.CreateUrl(id));

        var later = DateTimeOffset.UtcNow.Add(AudioUrlSigner.Lifetime).AddMinutes(1);
        signer.IsValid(id, expires, sig, later).Should().BeFalse();
    }

    [Fact]
    public void IsValid_DegistirilmisBitisZamaniVeyaBosImza_Reddedilir()
    {
        var signer = TestHelpers.AudioSigner;
        var id = Guid.NewGuid();
        var (expires, sig) = Parse(signer.CreateUrl(id));

        signer.IsValid(id, expires + 3600, sig).Should().BeFalse();
        signer.IsValid(id, expires, null).Should().BeFalse();
        signer.IsValid(id, expires, "abc").Should().BeFalse();
    }
}
