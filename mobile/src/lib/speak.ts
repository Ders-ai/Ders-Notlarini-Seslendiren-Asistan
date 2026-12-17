import * as Speech from 'expo-speech';

import { splitSentences } from './sentences';

/** Android tek seferde en fazla 4000 karakter okur; pay bırakılır. */
const MAX_CHUNK = 3500;

/** Metni cihaz sesinin sınırını aşmayan parçalara ayırır (cümle sınırlarından). */
export function speechChunks(text: string): string[] {
  const out: string[] = [];
  let cur = '';
  for (const s of splitSentences(text)) {
    if (cur && cur.length + 1 + s.length > MAX_CHUNK) {
      out.push(cur);
      cur = '';
    }
    cur = cur ? `${cur} ${s}` : s;
  }
  if (cur) out.push(cur);
  return out;
}

/** Cihaz sesiyle uzun metni de güvenle okur: parçalar sıraya eklenir, onDone yalnızca son parçada çağrılır. */
export function speakText(text: string, options: Speech.SpeechOptions = {}) {
  const chunks = speechChunks(text);
  if (!chunks.length) {
    (options.onDone as (() => void) | undefined)?.();
    return;
  }
  chunks.forEach((c, i) => Speech.speak(c, i === chunks.length - 1 ? options : { ...options, onDone: undefined }));
}
