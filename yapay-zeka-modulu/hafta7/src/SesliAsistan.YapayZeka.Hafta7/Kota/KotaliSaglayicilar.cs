using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta7.Kota;

/// <summary>
/// Azure'u kota sayacıyla sarar. Kota bitmek üzereyse Azure'u çağırmadan
/// <see cref="SaglayiciKullanilamazException"/> atar; YedekliTtsProvider da Piper'a geçer.
/// </summary>
public class KotaliTtsProvider : ITtsProvider
{
    private readonly ITtsProvider _ic;
    private readonly IKotaSayaci _kota;

    public KotaliTtsProvider(ITtsProvider ic, IKotaSayaci kota)
    {
        _ic = ic;
        _kota = kota;
    }

    public async Task<byte[]> SynthesizeAsync(string ssml, string voice, decimal speed, CancellationToken ct = default)
    {
        var karakter = SsmlMetin.DuzMetin(ssml).Length;
        if (!_kota.YeterliMi(KotaSayaci.Azure, karakter))
            throw new SaglayiciKullanilamazException("Azure", "Aylık karakter kotası dolmak üzere.", kotaDoldu: true);

        try
        {
            var ses = await _ic.SynthesizeAsync(ssml, voice, speed, ct);
            _kota.Ekle(KotaSayaci.Azure, karakter);
            return ses;
        }
        catch (SesliAsistan.Business.Exceptions.BusinessValidationException ex)
            when (ex.Errors.Values.SelectMany(v => v).Any(m => m.Contains("TooManyRequests") || m.Contains("429")))
        {
            _kota.DoluIsaretle(KotaSayaci.Azure);
            throw;
        }
    }
}

/// <summary>Groq zincir halkasını kota sayacıyla sarar.</summary>
public class KotaliSoruUretici : IHaricTutabilenSoruUretici
{
    private readonly IHaricTutabilenSoruUretici _ic;
    private readonly IKotaSayaci _kota;
    private readonly string _kotaAdi;

    public KotaliSoruUretici(IHaricTutabilenSoruUretici ic, IKotaSayaci kota, string kotaAdi = KotaSayaci.Groq)
    {
        _ic = ic;
        _kota = kota;
        _kotaAdi = kotaAdi;
    }

    public string Ad => _ic.Ad;

    public async Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string metin, int adet,
        IReadOnlyCollection<string>? haricTut, CancellationToken ct)
    {
        if (!_kota.YeterliMi(_kotaAdi, 1))
            throw new SaglayiciKullanilamazException(Ad, "Günlük istek kotası dolmak üzere.", kotaDoldu: true);
        try
        {
            var sonuc = await _ic.UretAsync(metin, adet, haricTut, ct);
            _kota.Ekle(_kotaAdi, 1);
            return sonuc;
        }
        catch (SaglayiciKullanilamazException ex) when (ex.KotaDoldu)
        {
            _kota.DoluIsaretle(_kotaAdi);
            throw;
        }
    }
}
