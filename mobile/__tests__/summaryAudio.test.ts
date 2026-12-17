import { resolveSummaryPlayback, summarySentenceAt } from '@/lib/summaryAudio';

describe('özet sesi', () => {
  it('sunucu sesi gelirse onu çalar', async () => {
    const p = await resolveSummaryPlayback(async () => ({
      audioId: 'a',
      url: 'http://api/audio/a.wav',
      voice: 'tr',
      speed: 1,
      durationSeconds: 12.5,
      fromCache: false,
    }));
    expect(p).toEqual({ mode: 'audio', uri: 'http://api/audio/a.wav', durationMs: 12500 });
  });

  it('ses alınamazsa telefonun sesine döner', async () => {
    expect((await resolveSummaryPlayback(async () => Promise.reject(new Error('timeout of 60000ms exceeded')))).mode).toBe('speech');
    expect((await resolveSummaryPlayback(async () => null)).mode).toBe('speech');
  });

  it('okunan cümleyi cümle uzunluğuna göre tahmin eder', () => {
    const cumleler = ['Kısa.', 'Bu cümle öncekinden çok daha uzundur.'];
    expect(summarySentenceAt(cumleler, 10_000, 0)).toBe(0);
    expect(summarySentenceAt(cumleler, 10_000, 9_000)).toBe(1);
    expect(summarySentenceAt([], 10_000, 0)).toBe(-1);
  });
});
