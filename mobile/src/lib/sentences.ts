/**
 * Bir "cümle" en fazla bu kadar karakter olur. Slayt ve tablo metinlerinde nokta olmadığı için bütün bölüm tek cümle
 * sayılabiliyordu; Android'in sesi 4000 karakterden uzun metni okumaz (expo-speech hata verir).
 */
export const MAX_SENTENCE = 400;
/** Uzun metin satırlarından bölünürken çok kısa parçalar (ör. tek kelimelik satır) bir sonrakiyle birleştirilir. */
const MIN_LINE_PIECE = 80;

/** Metni cümlelere böler (Türkçe kısaltmalar ve ondalık sayılar korunur). Noktasız uzun metin satır ve kelime sınırından bölünür. */
export function splitSentences(text: string): string[] {
  const guarded = text
    .replace(/[^\S\n]+/g, ' ')
    .replace(/\s*\n\s*/g, '\n')
    .replace(/\b(vb|vs|örn|bkz|Prof|Dr|Doç)\./gi, '$1§')
    .replace(/(\d)\.(\d)/g, '$1§$2');
  return guarded
    .split(/(?<=[.!?…])\s+(?=[A-ZÇĞİÖŞÜ0-9"“(])/)
    .flatMap(splitLong)
    .map((s) => s.replace(/§/g, '.').trim())
    .filter(Boolean);
}

function splitLong(sentence: string): string[] {
  const flat = sentence.replace(/\n/g, ' ');
  if (flat.length <= MAX_SENTENCE) return [flat];
  // Önce satır başları (büyük harf, rakam ya da madde işaretiyle başlayan satır yeni madde sayılır)
  const pieces: string[] = [];
  let cur = '';
  for (const line of sentence.split(/\n(?=[•\-–*"“(\s]*[A-ZÇĞİÖŞÜ0-9])/)) {
    cur = cur ? `${cur} ${line}` : line;
    if (cur.length >= MIN_LINE_PIECE) {
      pieces.push(cur);
      cur = '';
    }
  }
  if (cur) pieces.push(cur);
  return pieces.flatMap((p) => splitByWords(p.replace(/\n/g, ' ')));
}

/** Sınırı aşan parçayı virgül/noktalı virgülden, yoksa kelime arasından böler. */
function splitByWords(text: string): string[] {
  const out: string[] = [];
  let rest = text.trim();
  while (rest.length > MAX_SENTENCE) {
    const head = rest.slice(0, MAX_SENTENCE);
    const comma = Math.max(head.lastIndexOf(', '), head.lastIndexOf('; '));
    const space = head.lastIndexOf(' ');
    const cut = comma >= MAX_SENTENCE / 2 ? comma + 1 : space > 0 ? space : MAX_SENTENCE;
    out.push(rest.slice(0, cut).trim());
    rest = rest.slice(cut).trim();
  }
  if (rest) out.push(rest);
  return out;
}

/** Konuşma hızı 1× iken saniyede okunan karakter (yaklaşık). Süre tahmini için. */
export const CHARS_PER_SECOND = 15;

export const estimateSeconds = (text: string, rate = 1) => Math.max(1, Math.round(text.length / CHARS_PER_SECOND / rate));

export const mmss = (s: number) => `${String(Math.floor(s / 60)).padStart(2, '0')}:${String(Math.floor(s % 60)).padStart(2, '0')}`;
