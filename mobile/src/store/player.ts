import { createAudioPlayer, setAudioModeAsync, type AudioPlayer, type AudioStatus } from 'expo-audio';
import * as Speech from 'expo-speech';
import { create } from 'zustand';

import { learningApi, VOICES } from '@/api/learning';
import { estimateSeconds, splitSentences } from '@/lib/sentences';
import { recordActivity } from '@/lib/streak';
import { buildPlan, estimateTiming, partAt, sentenceAt, type AudioPlan } from '@/lib/timing';

/**
 * Ses oynatıcı durumu (3.1). İki çalma yolu var:
 * - "audio": sunucudaki ya da indirilmiş Azure TTS sesi expo-audio ile çalınır; okunan cümle
 *   Hafta 8 cümle zamanlamasından (startMs) bulunur. Ses parçalıysa parçalar art arda çalınır.
 * - "speech": ses dosyası yoksa (örnek veri) cümleler cihazın Türkçe sesiyle okunur (expo-speech).
 * Ekranlar iki yolda da aynı alanları (sentences, index, elapsed) kullanır.
 */
type Mode = 'audio' | 'speech';
type PlayerState = {
  docId: string | null;
  sectionId: string | null;
  title: string;
  sentences: string[];
  index: number;
  playing: boolean;
  preparing: boolean;
  /** Sıradaki ses parçası sunucuda hazırlanıyor; hazır olunca çalma kendiliğinden sürer. */
  buffering: boolean;
  rate: number;
  voiceId: string;
  highlight: boolean;
  elapsed: number;
  mode: Mode;
  totalSec: number;
  error: string | null;
  /** startSec: kaldığın yerden devam için başlangıç saniyesi. */
  load: (docId: string, sectionId: string, title: string, text: string, startSec?: number) => void;
  play: () => void;
  pause: () => void;
  toggle: () => void;
  /** Verilen saniye kadar ileri (+) ya da geri (-) sarar. */
  skip: (delta: number) => void;
  /** Bölüm içinde verilen saniyeye gider. */
  seekSeconds: (sec: number) => void;
  setRate: (r: number) => void;
  setVoice: (id: string) => void;
  setHighlight: (v: boolean) => void;
  stop: () => void;
};

let tick: ReturnType<typeof setInterval> | null = null;
let sinceSave = 0;
let loadSeq = 0;
let lastText = '';

// expo-audio durumu (tek oynatıcı yeniden kullanılır)
let audio: AudioPlayer | null = null;
let plan: AudioPlan | null = null;
let partIdx = 0;
let pendingSeekSec: number | null = null;
let modeSet = false;
/** Henüz hazır olmayan ve beklenen parça. */
let waiting: { part: number; sec: number } | null = null;
/** Kalan parçaların takibi sonuçsuz bitti; oynata basılınca yeniden istenir. */
let partsFailed = false;

export const usePlayerStore = create<PlayerState>((set, get) => {
  const pitch = () => (get().voiceId === VOICES[1].id ? 0.85 : 1.05);

  // ---------------------------------------------------------------- speech yolu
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
        if (!st.playing || st.mode !== 'speech') return;
        if (st.index < st.sentences.length - 1) {
          set({ index: st.index + 1 });
          speakCurrent();
        } else {
          set({ playing: false, elapsed: estTotal(st.sentences, st.rate) });
          stopTick();
        }
      },
      onError: () => {
        if (get().mode !== 'speech') return;
        set({ playing: false });
        stopTick();
      },
    });
  };
  const estTotal = (sentences: string[], rate: number) => sentences.reduce((a, s) => a + estimateSeconds(s, rate), 0);
  const estAt = (i: number) => get().sentences.slice(0, i).reduce((a, s) => a + estimateSeconds(s, get().rate), 0);

  // ---------------------------------------------------------------- audio yolu
  const onStatus = (st: AudioStatus) => {
    if (!plan || waiting) return;
    if (st.isLoaded && pendingSeekSec != null) {
      const sec = pendingSeekSec;
      pendingSeekSec = null;
      if (sec > 0) void audio?.seekTo(sec).catch(() => undefined);
      if (get().playing) audio?.play();
      return;
    }
    const globalMs = (plan.partOffsets[partIdx] ?? 0) + st.currentTime * 1000;
    const i = sentenceAt(plan.starts, globalMs);
    if (i !== get().index || Math.abs(get().elapsed - globalMs / 1000) > 0.4) set({ index: i, elapsed: globalMs / 1000 });
    if (st.didJustFinish) {
      if (partIdx < plan.parts.length - 1) loadPart(partIdx + 1, 0);
      else {
        set({ playing: false, elapsed: plan.totalMs / 1000 });
        stopTick();
      }
    }
  };

  const loadPart = (i: number, startSec: number) => {
    if (!plan) return;
    const uri = plan.parts[i]!.uri;
    if (!uri) {
      // Parça sunucuda hazırlanıyor: hazır olunca applyPlan kaldığı yerden başlatır.
      waiting = { part: i, sec: startSec };
      audio?.pause();
      set({ buffering: true });
      return;
    }
    waiting = null;
    if (get().buffering) set({ buffering: false });
    partIdx = i;
    const source = { uri };
    if (!audio) {
      audio = createAudioPlayer(source, { updateInterval: 200 });
      audio.addListener('playbackStatusUpdate', onStatus);
    } else audio.replace(source);
    audio.setPlaybackRate(get().rate);
    pendingSeekSec = startSec;
    // Baştan başlıyorsa yüklenme olayını beklemeden çal; oynatıcı yükleme bitince kendisi başlar.
    if (startSec === 0 && get().playing) audio.play();
  };

  /** Arka planda yeni parça hazır olunca güncel plan (null: kalan parçalar üretilemedi). */
  const applyPlan = (p: AudioPlan | null) => {
    if (!p) {
      partsFailed = true;
      if (waiting) {
        stopTick();
        set({ playing: false, buffering: false });
      }
      return;
    }
    plan = p;
    set({ sentences: p.sentences, totalSec: p.totalMs / 1000 });
    if (waiting && p.parts[waiting.part]?.uri) loadPart(waiting.part, waiting.sec);
  };

  const seekMs = (ms: number) => {
    if (!plan) return;
    const p = partAt(plan.partOffsets, ms);
    const local = Math.max(0, ms - (plan.partOffsets[p] ?? 0)) / 1000;
    if (p !== partIdx || waiting) loadPart(p, local);
    // Parça henüz yükleniyorsa konum yüklenince uygulanır (yoksa yükleme anındaki 0'a geri sarar).
    else if (pendingSeekSec != null) pendingSeekSec = local;
    else void audio?.seekTo(local).catch(() => undefined);
    set({ index: sentenceAt(plan.starts, ms), elapsed: ms / 1000 });
  };

  // ---------------------------------------------------------------- ortak
  const startTick = () => {
    stopTick();
    tick = setInterval(() => {
      const st = get();
      // Ses dosyasında konum oynatıcıdan gelir; cihaz sesinde saniye saniye ilerletilir.
      if (st.mode === 'speech') set({ elapsed: Math.min(estAt(st.index + 1), st.elapsed + 1) });
      // Dinleme konumu her 10 sn'de kaydedilir (FG-3).
      if (++sinceSave >= 10 && st.docId && st.sectionId) {
        sinceSave = 0;
        saveNow();
      }
    }, 1000);
  };
  // Dinleme konumu sunucuya kaydedilir; bağlantı yoksa sessizce atlanır, sonraki kayıtta tekrar denenir.
  const saveNow = () => {
    const st = get();
    if (st.docId && st.sectionId) void Promise.resolve(learningApi.saveProgress(st.docId, st.sectionId, st.elapsed)).catch(() => undefined);
  };
  const stopTick = () => {
    if (tick) clearInterval(tick);
    tick = null;
  };
  const silence = () => {
    Speech.stop();
    audio?.pause();
  };

  return {
    docId: null,
    sectionId: null,
    title: '',
    sentences: [],
    index: 0,
    playing: false,
    preparing: false,
    buffering: false,
    rate: 1.25,
    voiceId: VOICES[0].id,
    highlight: true,
    elapsed: 0,
    mode: 'speech',
    totalSec: 0,
    error: null,

    load(docId, sectionId, title, text, startSec = 0) {
      silence();
      stopTick();
      const seq = ++loadSeq;
      lastText = text;
      plan = null;
      waiting = null;
      pendingSeekSec = null;
      partsFailed = false;
      set({ docId, sectionId, title, sentences: splitSentences(text), index: 0, elapsed: 0, playing: false, preparing: true, buffering: false, error: null });
      // Kendi metni olmayan başlık (içerik alt başlıklarda): sessiz kalmak yerine açıkça söylenir.
      if (get().sentences.length === 0) {
        set({ preparing: false, totalSec: 0, error: 'Bu başlığın kendi metni yok. İçerik alt başlıklarda olabilir; konu akışından bir alt başlık ya da sıradaki bölümü seç.' });
        return;
      }
      if (!modeSet) {
        modeSet = true;
        void setAudioModeAsync({ playsInSilentMode: true }).catch(() => undefined);
      }
      // 3.2 · İlk ses parçası hazırlanıyor.
      (async () => {
        const started = Date.now();
        let p: AudioPlan | null = null;
        let early: AudioPlan | null = null;
        try {
          p = await learningApi.audioPlan(docId, sectionId, get().voiceId, get().rate, {
            active: () => seq === loadSeq,
            onUpdate: (next) => {
              // İlk plan henüz uygulanmadıysa güncel olanı ona bırak.
              if (plan) applyPlan(next);
              else early = next ?? early;
            },
          });
        } catch {
          p = null; // Ses alınamazsa cihaz sesine düş; dinleme kesilmesin.
        }
        if (seq !== loadSeq) return;
        // Zamanlamasız ses geldiyse cümleleri süreye göre tahmini dağıt.
        if (p && p.sentences.length === 0) {
          p = buildPlan(p.parts.map((x, k) => (k === 0 ? { ...x, timing: estimateTiming(splitSentences(text), x.durationMs) } : x)));
        }
        await new Promise((r) => setTimeout(r, Math.max(0, 900 - (Date.now() - started))));
        if (seq !== loadSeq) return;
        p = early ?? p;
        plan = p;
        if (p) {
          set({ mode: 'audio', sentences: p.sentences, totalSec: p.totalMs / 1000, preparing: false });
          loadPart(0, 0);
        } else {
          set({ mode: 'speech', totalSec: estTotal(get().sentences, get().rate), preparing: false });
        }
        // Kaldığın yerden devam.
        if (startSec > 0) get().seekSeconds(startSec);
        get().play();
      })();
    },
    play() {
      const st = get();
      if (st.preparing || st.sentences.length === 0) return;
      // Beklenen parça üretilemeden kalmıştı: aynı yerden yeniden iste.
      if (waiting && partsFailed && st.docId && st.sectionId) return get().load(st.docId, st.sectionId, st.title, lastText, st.elapsed);
      const total = st.mode === 'audio' ? st.totalSec : estTotal(st.sentences, st.rate);
      if (st.index >= st.sentences.length - 1 && st.elapsed >= total - 0.3) {
        set({ index: 0, elapsed: 0 });
        if (st.mode === 'audio') seekMs(0);
      }
      set({ playing: true });
      void recordActivity();
      if (get().mode === 'audio') {
        if (!pendingSeekSec && !waiting) audio?.play();
      } else speakCurrent();
      startTick();
    },
    pause() {
      silence();
      stopTick();
      set({ playing: false });
      saveNow();
    },
    toggle() {
      if (get().playing) get().pause();
      else get().play();
    },
    skip(delta) {
      const st = get();
      if (st.preparing || st.sentences.length === 0) return;
      if (st.mode === 'audio') return st.seekSeconds(st.elapsed + delta);
      // Cihaz sesi cümle ortasından başlayamaz: hedefe en yakın cümle başına gidilir, ileri tuşu yerinde saymaz.
      let i = 0;
      while (i < st.sentences.length - 1 && estAt(i + 1) <= st.elapsed + delta) i++;
      if (delta > 0) i = Math.min(st.sentences.length - 1, Math.max(i, st.index + 1));
      set({ index: i, elapsed: estAt(i) });
      if (st.playing) speakCurrent();
    },
    seekSeconds(sec) {
      const st = get();
      if (st.mode === 'audio' && plan) return seekMs(Math.max(0, Math.min(sec * 1000, plan.totalMs - 500)));
      // Cihaz sesinde saniyeye karşılık gelen cümleden başlanır.
      let i = 0;
      while (i < st.sentences.length - 1 && estAt(i + 1) <= sec) i++;
      set({ index: i, elapsed: estAt(i) });
      if (st.playing) speakCurrent();
    },
    setRate(rate) {
      set({ rate });
      if (get().mode === 'audio') audio?.setPlaybackRate(rate);
      else {
        set({ elapsed: estAt(get().index) });
        if (get().playing) speakCurrent();
      }
    },
    setVoice(voiceId) {
      const st = get();
      set({ voiceId });
      if (st.mode === 'speech') {
        if (st.playing) speakCurrent();
        return;
      }
      // Farklı ses = farklı ses dosyası: aynı cümleden devam etmek için yeniden yükle.
      if (st.docId && st.sectionId) {
        const keep = st.index;
        get().load(st.docId, st.sectionId, st.title, lastText);
        const wait = setInterval(() => {
          if (!get().preparing) {
            clearInterval(wait);
            if (get().mode === 'audio' && plan) seekMs(plan.starts[keep] ?? 0);
          }
        }, 200);
      }
    },
    setHighlight: (highlight) => set({ highlight }),
    stop() {
      silence();
      stopTick();
      set({ playing: false });
    },
  };
});

/** Toplam süre (sn): ses dosyasında gerçek süre, cihaz sesinde tahmin. */
export const playerTotal = (s: PlayerState) => (s.mode === 'audio' ? s.totalSec : s.sentences.reduce((a, x) => a + estimateSeconds(x, s.rate), 0));
