namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>Bir yapay zekâ sağlayıcısı kullanılamadığında atılır; yedeğe geçiş bu hatayı yakalar.</summary>
public class SaglayiciKullanilamazException : Exception
{
    public string Saglayici { get; }
    public bool KotaDoldu { get; }

    public SaglayiciKullanilamazException(string saglayici, string mesaj, bool kotaDoldu = false, Exception? ic = null)
        : base($"{saglayici}: {mesaj}", ic)
    {
        Saglayici = saglayici;
        KotaDoldu = kotaDoldu;
    }
}
