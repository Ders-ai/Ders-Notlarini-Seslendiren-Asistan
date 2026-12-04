/**
 * Cümle zamanlaması (Hafta 8 · CumleZamanlayici ile aynı biçim).
 * Sunucu her ses parçası için { sentences: [{ index, text, startMs, endMs }], durationMs, estimated } döner.
 */
export type SentenceTiming = { index: number; text: string; startMs: number; endMs: number };
export type PartTiming = { sentences: SentenceTiming[]; durationMs: number; estimated?: boolean };
/** Çalınacak tek ses parçası. uri: uzak adres ya da indirilmiş dosya (file://). */
export type AudioPart = { uri: string; durationMs: number; timing: PartTiming };
/** Bir bölümün tüm sesi: parçalar sırayla çalınır, cümleler tek zaman çizgisinde birleşir. */
export type AudioPlan = { parts: AudioPart[]; sentences: string[]; starts: number[]; partOffsets: number[]; totalMs: number };

/** Zamanlama yoksa (yedek ses) süreyi cümlelere harf sayısına göre böler. Hafta 8'deki yedekle aynı yaklaşım. */
export function estimateTiming(sentences: string[], durationMs: number): PartTiming {
  const chars = sentences.reduce((a, s) => a + Math.max(1, s.length), 0) || 1;
  let t = 0;
  return {
    durationMs,
    estimated: true,
    sentences: sentences.map((text, index) => {
      const len = (Math.max(1, text.length) / chars) * durationMs;
      const s = { index, text, startMs: Math.round(t), endMs: Math.round(t + len) };
      t += len;
      return s;
    }),
  };
}

/** Parçaları tek zaman çizgisine dizer: her cümlenin genel başlangıcı ve her parçanın başlangıç ofseti. */
export function buildPlan(parts: AudioPart[]): AudioPlan {
  const sentences: string[] = [];
  const starts: number[] = [];
  const partOffsets: number[] = [];
  let offset = 0;
  for (const p of parts) {
    partOffsets.push(offset);
    for (const s of p.timing.sentences) {
      sentences.push(s.text);
      starts.push(offset + s.startMs);
    }
    offset += p.durationMs || p.timing.durationMs;
  }
  return { parts, sentences, starts, partOffsets, totalMs: offset };
}

/** Konumda (ms) okunan cümlenin sırası. starts artan sıralı olduğu için ikili arama. */
export function sentenceAt(starts: number[], posMs: number): number {
  let lo = 0;
  let hi = starts.length - 1;
  let ans = 0;
  while (lo <= hi) {
    const mid = (lo + hi) >> 1;
    if (starts[mid]! <= posMs) {
      ans = mid;
      lo = mid + 1;
    } else hi = mid - 1;
  }
  return ans;
}

/** Genel konumun (ms) hangi parçaya düştüğü. */
export function partAt(partOffsets: number[], posMs: number): number {
  return Math.max(0, sentenceAt(partOffsets, posMs));
}
