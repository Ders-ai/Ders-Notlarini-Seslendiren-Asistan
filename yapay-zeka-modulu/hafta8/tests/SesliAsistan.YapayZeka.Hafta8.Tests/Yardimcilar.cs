using System.Collections.Concurrent;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.YapayZeka.Hafta8.Tests;

internal sealed class BellekDepo : IFileStorage
{
    public ConcurrentDictionary<string, byte[]> Dosyalar { get; } = new();
    public async Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var k = $"{folder}/{Guid.NewGuid():N}{extension}";
        Dosyalar[k] = ms.ToArray();
        return k;
    }
    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default) => Task.FromResult<Stream>(new MemoryStream(Dosyalar[storageKey]));
    public Task DeleteAsync(string storageKey, CancellationToken ct = default) { Dosyalar.TryRemove(storageKey, out _); return Task.CompletedTask; }
}

internal static class SesOrnekleri
{
    /// <summary>Verilen sürede 16 kHz, 16 bit mono WAV (sessiz).</summary>
    public static byte[] Wav(int ms)
    {
        int byteRate = 16000 * 2, veri = byteRate * ms / 1000;
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write("RIFF"u8); w.Write(36 + veri); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(byteRate); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(veri); w.Write(new byte[veri]);
        return s.ToArray();
    }

    /// <summary>
    /// Azure çıktısıyla aynı biçimde (MPEG-2 Layer III, 24 kHz, 48 kbit/s) sahte MP3 çerçeveleri.
    /// Her çerçeve 576 örnek = 24 ms; çerçeve boyu 576/8*48000/24000 = 144 bayt.
    /// </summary>
    public static byte[] Mp3(int cerceve, bool id3 = false)
    {
        var liste = new List<byte>();
        if (id3) liste.AddRange(new byte[] { (byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0, 0, 0, 10 }.Concat(new byte[10]));
        for (int i = 0; i < cerceve; i++)
        {
            var c = new byte[144];
            c[0] = 0xFF; c[1] = 0xF3; // MPEG-2, Layer III, CRC yok
            c[2] = (6 << 4) | (1 << 2); // bit hızı indeksi 6 (48 kbit/s), örnekleme indeksi 1 (24 kHz)
            c[3] = 0xC4;
            liste.AddRange(c);
        }
        return liste.ToArray();
    }
}
