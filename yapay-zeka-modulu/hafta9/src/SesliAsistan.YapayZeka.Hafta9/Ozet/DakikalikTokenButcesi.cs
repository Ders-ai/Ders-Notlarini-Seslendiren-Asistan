namespace SesliAsistan.YapayZeka.Hafta9.Ozet;

/// <summary>Groq'un dakikalık token sınırını aşmamak için istek öncesi bütçe ayırır.</summary>
public interface IDakikalikTokenButcesi
{
    /// <summary>
    /// Son 60 saniyede kullanılan tokenlarla birlikte sınır aşılmayacaksa bütçeyi ayırır ve true döner.
    /// Gerekirse en fazla <paramref name="enFazlaBekleme"/> kadar bekler; daha uzun beklemek gerekiyorsa
    /// hiç beklemeden false döner (çağıran yedeğe geçer).
    /// </summary>
    Task<bool> AyirAsync(int token, TimeSpan enFazlaBekleme, CancellationToken ct = default);
}

/// <summary>
/// Kayan 60 saniyelik pencerede tahmini token kullanımını tutar. Ücretsiz planda gpt-oss-120b için sınır dakikada
/// 8.000 tokendır; tahmin hatasına pay bırakmak için varsayılan 7.500 kullanılır. Sayım uygulama içidir: aynı
/// anahtarla başka yerden (ör. kart üretimi) yapılan istekleri görmez.
/// </summary>
public sealed class DakikalikTokenButcesi : IDakikalikTokenButcesi
{
    private static readonly TimeSpan Pencere = TimeSpan.FromMinutes(1);
    private readonly int _sinir;
    private readonly TimeProvider _saat;
    private readonly object _kilit = new();
    private readonly Queue<(DateTimeOffset Zaman, int Token)> _kayitlar = new();

    public DakikalikTokenButcesi(int dakikalikSinir, TimeProvider? saat = null)
    {
        _sinir = dakikalikSinir;
        _saat = saat ?? TimeProvider.System;
    }

    public async Task<bool> AyirAsync(int token, TimeSpan enFazlaBekleme, CancellationToken ct = default)
    {
        if (token > _sinir) return false;
        while (true)
        {
            TimeSpan bekle;
            lock (_kilit)
            {
                var simdi = _saat.GetUtcNow();
                while (_kayitlar.Count > 0 && simdi - _kayitlar.Peek().Zaman >= Pencere) _kayitlar.Dequeue();

                int kullanilan = _kayitlar.Sum(k => k.Token);
                if (kullanilan + token <= _sinir)
                {
                    _kayitlar.Enqueue((simdi, token));
                    return true;
                }

                // Yeterli token, en eski kayıtlar pencereden çıktıkça açılır
                int acilan = 0;
                bekle = TimeSpan.Zero;
                foreach (var k in _kayitlar)
                {
                    acilan += k.Token;
                    if (kullanilan - acilan + token <= _sinir)
                    {
                        bekle = k.Zaman + Pencere - simdi;
                        break;
                    }
                }
            }
            if (bekle > enFazlaBekleme) return false;
            await Task.Delay(bekle < TimeSpan.FromMilliseconds(50) ? TimeSpan.FromMilliseconds(50) : bekle, _saat, ct);
            enFazlaBekleme -= bekle;
        }
    }
}
