/** Metni cümlelere böler (Türkçe kısaltmalar ve ondalık sayılar korunur). */
export function splitSentences(text: string): string[] {
  const guarded = text
    .replace(/\s+/g, ' ')
    .replace(/\b(vb|vs|örn|bkz|Prof|Dr|Doç)\./gi, '$1§')
    .replace(/(\d)\.(\d)/g, '$1§$2');
  return guarded
    .split(/(?<=[.!?…])\s+(?=[A-ZÇĞİÖŞÜ0-9"“(])/)
    .map((s) => s.replace(/§/g, '.').trim())
    .filter(Boolean);
}

/** Konuşma hızı 1× iken saniyede okunan karakter (yaklaşık). Süre tahmini için. */
export const CHARS_PER_SECOND = 15;

export const estimateSeconds = (text: string, rate = 1) => Math.max(1, Math.round(text.length / CHARS_PER_SECOND / rate));

export const mmss = (s: number) => `${String(Math.floor(s / 60)).padStart(2, '0')}:${String(Math.floor(s % 60)).padStart(2, '0')}`;
