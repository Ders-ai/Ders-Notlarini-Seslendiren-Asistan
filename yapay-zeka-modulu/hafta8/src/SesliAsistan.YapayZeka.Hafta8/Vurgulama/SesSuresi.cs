namespace SesliAsistan.YapayZeka.Hafta8.Vurgulama;

/// <summary>MP3 (Azure) ve WAV (Piper) dosyalarının süresini başlıklardan hesaplar; harici kütüphane gerekmez.</summary>
public static class SesSuresi
{
    public static int Milisaniye(byte[] ses)
    {
        if (ses is null || ses.Length < 12) return 0;
        if (ses[0] == 'R' && ses[1] == 'I' && ses[2] == 'F' && ses[3] == 'F') return Wav(ses);
        return Mp3(ses);
    }

    private static int Wav(byte[] b)
    {
        int byteRate = 0, i = 12;
        while (i + 8 <= b.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(b, i, 4);
            var boyut = BitConverter.ToInt32(b, i + 4);
            if (id == "fmt " && i + 20 <= b.Length) byteRate = BitConverter.ToInt32(b, i + 16);
            if (id == "data")
            {
                var veri = Math.Min(boyut < 0 ? int.MaxValue : boyut, b.Length - i - 8);
                return byteRate > 0 ? (int)Math.Round(veri * 1000.0 / byteRate) : 0;
            }
            i += 8 + Math.Max(0, boyut) + (boyut % 2);
        }
        return 0;
    }

    private static readonly int[,] BitHizlari =
    {
        // MPEG-1 Layer III
        { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0 },
        // MPEG-2/2.5 Layer III
        { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0 }
    };

    private static readonly int[,] Ornekleme =
    {
        { 11025, 12000, 8000 },   // MPEG-2.5
        { 0, 0, 0 },              // ayrılmış
        { 22050, 24000, 16000 },  // MPEG-2
        { 44100, 48000, 32000 }   // MPEG-1
    };

    private static int Mp3(byte[] b)
    {
        int i = 0;
        // ID3v2 etiketi varsa atla
        if (b.Length > 10 && b[0] == 'I' && b[1] == 'D' && b[2] == '3')
            i = 10 + ((b[6] & 0x7F) << 21 | (b[7] & 0x7F) << 14 | (b[8] & 0x7F) << 7 | (b[9] & 0x7F));

        double sureSn = 0;
        while (i + 4 <= b.Length)
        {
            if (b[i] != 0xFF || (b[i + 1] & 0xE0) != 0xE0) { i++; continue; }
            int surum = (b[i + 1] >> 3) & 0x03;       // 3: MPEG1, 2: MPEG2, 0: MPEG2.5
            int katman = (b[i + 1] >> 1) & 0x03;      // 1: Layer III
            int bitIdx = (b[i + 2] >> 4) & 0x0F;
            int ornIdx = (b[i + 2] >> 2) & 0x03;
            int dolgu = (b[i + 2] >> 1) & 0x01;
            if (surum == 1 || katman != 1 || bitIdx is 0 or 15 || ornIdx == 3) { i++; continue; }

            int bitHizi = BitHizlari[surum == 3 ? 0 : 1, bitIdx] * 1000;
            int orneklemeHizi = Ornekleme[surum, ornIdx];
            int ornekSayisi = surum == 3 ? 1152 : 576;
            int cerceve = (ornekSayisi / 8 * bitHizi / orneklemeHizi) + dolgu;
            if (cerceve <= 4) { i++; continue; }

            sureSn += (double)ornekSayisi / orneklemeHizi;
            i += cerceve;
        }
        return (int)Math.Round(sureSn * 1000);
    }
}
