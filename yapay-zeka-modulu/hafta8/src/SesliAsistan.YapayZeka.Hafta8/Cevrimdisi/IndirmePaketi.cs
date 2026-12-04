using System.Security.Cryptography;
using System.Text.Json.Serialization;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Hafta8.Vurgulama;

namespace SesliAsistan.YapayZeka.Hafta8.Cevrimdisi;

/// <summary>İndirme paketindeki bir ses parçası. JSON adları mobil uygulamanın kullanımına göredir.</summary>
public record IndirmeParcasi(
    [property: JsonPropertyName("index")] int Sira,
    [property: JsonPropertyName("storageKey")] string DepoAnahtari,
    [property: JsonPropertyName("fileName")] string DosyaAdi,
    [property: JsonPropertyName("contentType")] string IcerikTuru,
    [property: JsonPropertyName("sizeBytes")] long Boyut,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("durationMs")] int SureMs,
    [property: JsonPropertyName("timing")] SesZamanlamasi? Zamanlama);

/// <summary>Bir bölümün çevrimdışı dinlenmesi için gereken her şey (manifest).</summary>
public record IndirmePaketi(
    [property: JsonPropertyName("version")] int Surum,
    [property: JsonPropertyName("key")] string Anahtar,
    [property: JsonPropertyName("title")] string Baslik,
    [property: JsonPropertyName("parts")] IReadOnlyList<IndirmeParcasi> Parcalar)
{
    [JsonPropertyName("sizeBytes")] public long ToplamBoyut => Parcalar.Sum(p => p.Boyut);
    [JsonPropertyName("sizeMb")] public double BoyutMb => Math.Round(ToplamBoyut / 1024.0 / 1024.0, 1);
    [JsonPropertyName("durationMs")] public int ToplamSureMs => Parcalar.Sum(p => p.SureMs);
    [JsonPropertyName("minutes")] public int Dakika => (int)Math.Ceiling(ToplamSureMs / 60000.0);
}

public enum PaketDurumu { Hazir, UretimSuruyor, BolumBulunamadi, ParcaHatali }

public record IndirmePaketiSonucu(PaketDurumu Durum, IndirmePaketi? Paket, string? Mesaj);

public interface IIndirmePaketiServisi
{
    /// <summary>
    /// Bölümün tüm ses parçaları hazırsa indirme paketini döndürür. Parçalar henüz üretiliyorsa
    /// UretimSuruyor döner; istemci biraz sonra tekrar sorar.
    /// </summary>
    Task<IndirmePaketiSonucu> OlusturAsync(string anahtar, string baslik, CancellationToken ct = default);
}

public class IndirmePaketiServisi : IIndirmePaketiServisi
{
    public const int Surum = 1;
    private readonly IParcaliSesServisi _parcali;
    private readonly ICumleZamanlamaDeposu? _zamanlamalar;
    private readonly IFileStorage _depo;

    public IndirmePaketiServisi(IParcaliSesServisi parcali, IFileStorage depo, ICumleZamanlamaDeposu? zamanlamalar = null)
    {
        _parcali = parcali;
        _depo = depo;
        _zamanlamalar = zamanlamalar ?? parcali as ICumleZamanlamaDeposu;
    }

    public async Task<IndirmePaketiSonucu> OlusturAsync(string anahtar, string baslik, CancellationToken ct = default)
    {
        var durum = _parcali.Durum(anahtar);
        if (durum is null) return new(PaketDurumu.BolumBulunamadi, null, "Bu bölüm için ses henüz üretilmedi.");
        if (durum.HataVar) return new(PaketDurumu.ParcaHatali, null, "Bazı ses parçaları üretilemedi; önce yeniden deneyin.");
        if (!durum.TumuHazir) return new(PaketDurumu.UretimSuruyor, null, "Ses parçaları hâlâ üretiliyor.");

        var parcalar = new List<IndirmeParcasi>();
        foreach (var p in durum.Parcalar)
        {
            await using var akis = await _depo.OpenReadAsync(p.DepoAnahtari!, ct);
            using var ms = new MemoryStream();
            await akis.CopyToAsync(ms, ct);
            var veri = ms.ToArray();
            var uzanti = ParcaliSesServisi.SesUzantisi(veri);
            var zamanlama = _zamanlamalar?.Zamanlama(anahtar, p.Sira);
            var sure = zamanlama?.SureMs ?? SesSuresi.Milisaniye(veri);
            parcalar.Add(new IndirmeParcasi(p.Sira, p.DepoAnahtari!, $"{anahtar}_{p.Sira:D3}{uzanti}",
                uzanti == ".wav" ? "audio/wav" : "audio/mpeg", veri.LongLength,
                Convert.ToHexString(SHA256.HashData(veri)).ToLowerInvariant(), sure, zamanlama));
        }
        return new(PaketDurumu.Hazir, new IndirmePaketi(Surum, anahtar, baslik, parcalar), null);
    }

    /// <summary>
    /// İndirilen dosyaların paketle uyuştuğunu doğrular (telefondaki kontrolün aynısı).
    /// Bozuk ya da eksik parçaların sıra numaralarını döndürür.
    /// </summary>
    public static IReadOnlyList<int> Dogrula(IndirmePaketi paket, Func<int, byte[]?> dosyaOku)
    {
        var hatali = new List<int>();
        foreach (var p in paket.Parcalar)
        {
            var veri = dosyaOku(p.Sira);
            if (veri is null || veri.LongLength != p.Boyut ||
                !string.Equals(Convert.ToHexString(SHA256.HashData(veri)), p.Sha256, StringComparison.OrdinalIgnoreCase))
                hatali.Add(p.Sira);
        }
        return hatali;
    }
}
