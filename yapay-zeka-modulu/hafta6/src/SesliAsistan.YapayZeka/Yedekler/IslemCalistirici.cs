using System.Diagnostics;

namespace SesliAsistan.YapayZeka.Yedekler;

public record IslemSonucu(int CikisKodu, string HataCiktisi);

/// <summary>Harici program (piper, ffmpeg) çalıştırma soyutlaması; testlerde sahte sürümü kullanılır.</summary>
public interface IIslemCalistirici
{
    Task<IslemSonucu> CalistirAsync(string program, IReadOnlyList<string> argumanlar, string? standartGirdi,
        TimeSpan zamanAsimi, CancellationToken ct);
}

public class IslemCalistirici : IIslemCalistirici
{
    public async Task<IslemSonucu> CalistirAsync(string program, IReadOnlyList<string> argumanlar, string? standartGirdi,
        TimeSpan zamanAsimi, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(program)
        {
            RedirectStandardInput = standartGirdi is not null,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var a in argumanlar) psi.ArgumentList.Add(a);

        using var p = new Process { StartInfo = psi };
        p.Start();
        var hataGorevi = p.StandardError.ReadToEndAsync(ct);
        var ciktiGorevi = p.StandardOutput.ReadToEndAsync(ct);

        if (standartGirdi is not null)
        {
            await p.StandardInput.WriteAsync(standartGirdi.AsMemory(), ct);
            p.StandardInput.Close();
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(zamanAsimi);
        try
        {
            await p.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            try { p.Kill(entireProcessTree: true); } catch { /* zaten kapanmış olabilir */ }
            // İstek iptal edildiyse bu bir Piper arızası değildir; yedek (sahte) sese düşülmemeli
            ct.ThrowIfCancellationRequested();
            throw new TimeoutException($"{program} {zamanAsimi.TotalSeconds:0} saniyede bitmedi.");
        }

        await ciktiGorevi;
        return new IslemSonucu(p.ExitCode, await hataGorevi);
    }
}
