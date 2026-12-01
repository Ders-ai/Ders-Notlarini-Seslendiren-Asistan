using System.Text.RegularExpressions;

namespace SesliAsistan.YapayZeka.Hafta7.Kartlar;

public enum TanimKaynagi
{
    /// <summary>Tanım gerçek bir tanım kalıbından geldi ("X: ...", "... denir", "... adlandırılır", "-dır/-dir").</summary>
    Kalip,
    /// <summary>Kalıp tutmadı; DefinitionMatcher terimin geçtiği en uzun cümleyi döndürdü.</summary>
    TerimCumlesi,
    /// <summary>Hiç cümle bulunamadı; FlashcardService'in sabit yedek cümlesi kullanıldı.</summary>
    SabitYedek
}

/// <param name="NeedsReview">true ise mobil uygulama kartı "Düzenlemeniz önerilir" etiketiyle gösterir.</param>
public record KartGuvenSonucu(TanimKaynagi Kaynak, bool NeedsReview, string Gerekce);

public interface IKartGuvenDegerlendirici
{
    KartGuvenSonucu Degerlendir(string terim, string? tanim, string bolumMetni);
}

/// <summary>
/// Bir bilgi kartının tanımına ne kadar güvenilebileceğine karar verir.
/// Hafta 6 ölçümünde kalıptan gelen tanımlar ile terim cümlesine düşen tanımlar arasında belirgin
/// doğruluk farkı görüldüğü için kalıp dışındaki her kart kullanıcıya düzenleme için önerilir.
/// </summary>
public class KartGuvenDegerlendirici : IKartGuvenDegerlendirici
{
    private static readonly Regex KalipliCumle = new(
        @"\bdenir\b|\bdenilir\b|\badlandırılır\b|\bdenmektedir\b|(?:dır|dir|dur|dür|tır|tir|tur|tür)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public KartGuvenSonucu Degerlendir(string terim, string? tanim, string bolumMetni)
    {
        if (string.IsNullOrWhiteSpace(tanim))
            return new(TanimKaynagi.SabitYedek, true, "Metinde terimle ilgili cümle bulunamadı.");

        var t = tanim.Trim();
        if (!string.IsNullOrWhiteSpace(terim) && !string.IsNullOrEmpty(bolumMetni) &&
            Regex.IsMatch(bolumMetni, $@"^\s*{Regex.Escape(terim.Trim())}\s*:\s*{Regex.Escape(t.TrimEnd('.'))}",
                RegexOptions.IgnoreCase | RegexOptions.Multiline))
            return new(TanimKaynagi.Kalip, false, "\"Terim: tanım\" kalıbı.");

        if (KalipliCumle.IsMatch(t))
            return new(TanimKaynagi.Kalip, false, "Tanım cümlesi kalıbı (denir / adlandırılır / -dır).");

        return new(TanimKaynagi.TerimCumlesi, true, "Tanım kalıbı bulunamadı; terimin geçtiği cümle kullanıldı.");
    }
}
