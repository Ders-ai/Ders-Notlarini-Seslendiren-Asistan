import * as Speech from 'expo-speech';
import { create } from 'zustand';

import { learningApi, VOICES } from '@/api/learning';
import { estimateSeconds, splitSentences } from '@/lib/sentences';

/**
 * Ses oynatıcı durumu (3.1). Backend bağlanana kadar cümleleri cihazın Türkçe sesiyle okur (expo-speech);
 * gerçek sürümde Azure TTS dosyası expo-audio ile çalınacak, cümle vurgusu aynı kalacak.
 */
type PlayerState = {
  docId: string | null;
  sectionId: string | null;
  title: string;
  sentences: string[];
  index: number;
  playing: boolean;
  preparing: boolean;
  rate: number;
  voiceId: string;
  highlight: boolean;
  elapsed: number;
  load: (docId: string, sectionId: string, title: string, text: string) => void;
  play: () => void;
  pause: () => void;
  toggle: () => void;
  seekSentence: (delta: number) => void;
  setRate: (r: number) => void;
  setVoice: (id: string) => void;
  setHighlight: (v: boolean) => void;
  stop: () => void;
};

let tick: ReturnType<typeof setInterval> | null = null;
let sinceSave = 0;

export const usePlayerStore = create<PlayerState>((set, get) => {
  const pitch = () => (get().voiceId === VOICES[1].id ? 0.85 : 1.05);

  const speakCurrent = () => {
    const { sentences, index, rate } = get();
    const s = sentences[index];
    if (!s) return set({ playing: false });
    Speech.stop();
    Speech.speak(s, {
      language: 'tr-TR',
      rate,
      pitch: pitch(),
      onDone: () => {
        const st = get();
        if (!st.playing) return;
        if (st.index < st.sentences.length - 1) {
          set({ index: st.index + 1 });
          speakCurrent();
        } else {
          set({ playing: false, elapsed: total(st.sentences, st.rate) });
          stopTick();
        }
      },
    });
  };

  const total = (sentences: string[], rate: number) => sentences.reduce((a, s) => a + estimateSeconds(s, rate), 0);
  const elapsedAt = (i: number) => get().sentences.slice(0, i).reduce((a, s) => a + estimateSeconds(s, get().rate), 0);

  const startTick = () => {
    stopTick();
    tick = setInterval(() => {
      const st = get();
      const cap = elapsedAt(st.index + 1);
      set({ elapsed: Math.min(cap, st.elapsed + 1) });
      // Dinleme konumu her 10 sn'de kaydedilir (FG-3).
      if (++sinceSave >= 10 && st.docId && st.sectionId) {
        sinceSave = 0;
        learningApi.saveProgress(st.docId, st.sectionId, st.elapsed);
      }
    }, 1000);
  };
  const stopTick = () => {
    if (tick) clearInterval(tick);
    tick = null;
  };

  return {
    docId: null,
    sectionId: null,
    title: '',
    sentences: [],
    index: 0,
    playing: false,
    preparing: false,
    rate: 1.25,
    voiceId: VOICES[0].id,
    highlight: true,
    elapsed: 0,

    load(docId, sectionId, title, text) {
      Speech.stop();
      stopTick();
      set({ docId, sectionId, title, sentences: splitSentences(text), index: 0, elapsed: 0, playing: false, preparing: true });
      // 3.2 · İlk ses parçası hazırlanıyor (gerçekte ~3 sn).
      setTimeout(() => {
        set({ preparing: false });
        get().play();
      }, 1800);
    },
    play() {
      if (get().preparing || get().sentences.length === 0) return;
      if (get().index >= get().sentences.length - 1 && get().elapsed >= total(get().sentences, get().rate)) set({ index: 0, elapsed: 0 });
      set({ playing: true });
      speakCurrent();
      startTick();
    },
    pause() {
      Speech.stop();
      stopTick();
      set({ playing: false });
      const st = get();
      if (st.docId && st.sectionId) learningApi.saveProgress(st.docId, st.sectionId, st.elapsed);
    },
    toggle() {
      if (get().playing) {
        get().pause();
      } else {
        get().play();
      }
    },
    seekSentence(delta) {
      const st = get();
      const i = Math.max(0, Math.min(st.sentences.length - 1, st.index + delta));
      set({ index: i, elapsed: elapsedAt(i) });
      if (st.playing) speakCurrent();
    },
    setRate(rate) {
      set({ rate, elapsed: elapsedAt(get().index) });
      if (get().playing) speakCurrent();
    },
    setVoice(voiceId) {
      set({ voiceId });
      if (get().playing) speakCurrent();
    },
    setHighlight: (highlight) => set({ highlight }),
    stop() {
      Speech.stop();
      stopTick();
      set({ playing: false });
    },
  };
});

export const playerTotal = (s: PlayerState) => s.sentences.reduce((a, x) => a + estimateSeconds(x, s.rate), 0);
