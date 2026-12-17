import type { AudioResultDto } from '@/api/learning';
import { estimateTiming, sentenceAt } from '@/lib/timing';

/** Özet nasıl çalınacak: sunucudaki ses dosyası (Piper/Azure) ya da cihazın Türkçe sesi (expo-speech). */
export type SummaryPlayback = { mode: 'audio'; uri: string; durationMs: number } | { mode: 'speech'; reason: string };

/**
 * Sunucudaki özet sesini ister. Ses alınamazsa (ağ hatası, zaman aşımı, sunucu TTS hatası, örnek veri)
 * hata fırlatmaz, telefon sesine dönülmesi için "speech" döner.
 */
export async function resolveSummaryPlayback(fetchAudio: () => Promise<AudioResultDto | null>): Promise<SummaryPlayback> {
  try {
    const a = await fetchAudio();
    if (!a?.url) return { mode: 'speech', reason: 'Sunucu sesi yok.' };
    return { mode: 'audio', uri: a.url, durationMs: Math.max(0, Math.round((a.durationSeconds ?? 0) * 1000)) };
  } catch (e) {
    return { mode: 'speech', reason: e instanceof Error ? e.message : 'Sunucu sesi alınamadı.' };
  }
}

/** Sunucu sesinde okunan cümle: cümle uzunluklarına göre tahmini zamanlama (sunucu cümle zamanı vermiyor). */
export function summarySentenceAt(sentences: string[], durationMs: number, positionMs: number): number {
  if (!sentences.length || durationMs <= 0) return -1;
  const starts = estimateTiming(sentences, durationMs).sentences.map((s) => s.startMs);
  return sentenceAt(starts, positionMs);
}
