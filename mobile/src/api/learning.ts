import { api } from './client';
import { apiConfig } from './config';
import { mockDb } from './mockDb';
import { mockSectionText } from './mockContent';
import { splitSentences } from '@/lib/sentences';
import { buildPlan, estimateTiming, type AudioPart, type AudioPlan, type PartTiming } from '@/lib/timing';
import { offlineStore } from '@/lib/offline';
import type { SectionContentDto, SectionNodeDto } from '@/types/api';

export type SummaryLength = 'Short' | 'Medium' | 'Detailed';
export type AudioResultDto = { audioId: string; url: string; voice: string; speed: number; durationSeconds: number; fromCache: boolean };
/** Hafta 7–8 parçalı ses: her parça kendi zamanlamasıyla gelir. Eski tek dosyalı yanıt da desteklenir. */
export type AudioPartDto = { index: number; url: string; durationMs: number; timing?: PartTiming | null };
export type SectionAudioDto = AudioResultDto & { parts?: AudioPartDto[] | null; timing?: PartTiming | null };
export type SummaryDto = { id: string; documentId: string; sectionId: string | null; length: SummaryLength; content: string; createdAt: string };
export type VoiceDto = { id: string; name: string; gender: string; locale: string };

/** Azure TTS sesleri (raporlardaki Emel ve Ahmet). */
export const VOICES: VoiceDto[] = [
  { id: 'tr-TR-EmelNeural', name: 'Emel', gender: 'Kadın', locale: 'tr-TR' },
  { id: 'tr-TR-AhmetNeural', name: 'Ahmet', gender: 'Erkek', locale: 'tr-TR' },
];
export const SPEEDS = [0.5, 0.75, 1, 1.25, 1.5, 2];
const LENGTH_CODE: Record<SummaryLength, number> = { Short: 1, Medium: 2, Detailed: 3 };
/** TextRank özet oranları (FG-4): kısa %10, orta %20, detaylı %35. */
export const SUMMARY_RATIO: Record<SummaryLength, number> = { Short: 0.1, Medium: 0.2, Detailed: 0.35 };

const wait = (ms = 500) => new Promise((r) => setTimeout(r, ms));

function findNode(nodes: SectionNodeDto[], id: string): SectionNodeDto | null {
  for (const n of nodes) {
    if (n.id === id) return n;
    const c = findNode(n.children, id);
    if (c) return c;
  }
  return null;
}

const mock = {
  async section(docId: string, sectionId: string): Promise<SectionContentDto> {
    await wait(300);
    const node = findNode(mockDb.get(docId)?.sections ?? [], sectionId);
    const title = node?.title ?? 'Bölüm';
    return { id: sectionId, title, level: node?.level ?? 2, content: mockSectionText(title) };
  },
  async summary(docId: string, sectionId: string, length: SummaryLength): Promise<SummaryDto> {
    await wait(700);
    const { content } = await mock.section(docId, sectionId);
    const s = splitSentences(content);
    const n = Math.max(1, Math.min(s.length, Math.round(s.length * SUMMARY_RATIO[length] * 2.5)));
    return { id: `${sectionId}-${length}`, documentId: docId, sectionId, length, content: s.slice(0, n).join(' '), createdAt: new Date().toISOString() };
  },
  /**
   * Bölümün çalınacak sesi. Örnek veride sunucu sesi yok: indirilmiş bir kopya da yoksa null döner,
   * oynatıcı da cihazın Türkçe sesine (expo-speech) düşer.
   */
  async audioPlan(_docId: string, sectionId: string, _voice: string, _speed: number): Promise<AudioPlan | null> {
    return offlineStore.planFor(sectionId);
  },
  async saveProgress(_docId: string, _sectionId: string, _seconds: number) {},
  async updatePreferences(_voice: string, _speed: number) {
    await wait(300);
  },
};

// Gerçek uç noktalar: DocumentsController, SummariesController, UsersController.
const real = {
  section: async (docId: string, sectionId: string) => (await api.get<SectionContentDto>(`/documents/${docId}/sections/${sectionId}`)).data,
  // Backend enum'ları sayı bekler/döner: Short = 1, Medium = 2, Detailed = 3.
  summary: async (docId: string, sectionId: string, length: SummaryLength) => {
    const { data } = await api.post<Omit<SummaryDto, 'length'> & { length: number | SummaryLength }>(`/documents/${docId}/sections/${sectionId}/summary`, {
      length: LENGTH_CODE[length],
    });
    const back = (Object.keys(LENGTH_CODE) as SummaryLength[]).find((k) => LENGTH_CODE[k] === data.length) ?? length;
    return { ...data, length: typeof data.length === 'string' ? data.length : back } as SummaryDto;
  },
  audio: async (docId: string, sectionId: string, voice: string, speed: number) =>
    (await api.get<SectionAudioDto>(`/documents/${docId}/sections/${sectionId}/audio`, { params: { voice, speed } })).data,
  /** Önce indirilmiş kopya (çevrimdışı), yoksa sunucudaki ses. Hız oynatıcıda uygulanır, ses 1.0 hızında istenir. */
  async audioPlan(docId: string, sectionId: string, voice: string, _speed: number): Promise<AudioPlan | null> {
    const local = await offlineStore.planFor(sectionId);
    if (local) return local;
    const a = (await api.get<SectionAudioDto>(`/documents/${docId}/sections/${sectionId}/audio`, { params: { voice, speed: 1 } })).data;
    const toAbs = (u: string) => (/^https?:|^file:/.test(u) ? u : `${apiConfig.baseUrl}${u.startsWith('/') ? '' : '/'}${u}`);
    let parts: AudioPart[];
    if (a.parts?.length) {
      parts = a.parts
        .sort((x, y) => x.index - y.index)
        .map((p) => ({ uri: toAbs(p.url), durationMs: p.durationMs, timing: p.timing ?? estimateTiming([], p.durationMs) }));
    } else {
      const durationMs = Math.round(a.durationSeconds * 1000);
      const { content } = (await api.get<SectionContentDto>(`/documents/${docId}/sections/${sectionId}`)).data;
      parts = [{ uri: toAbs(a.url), durationMs, timing: a.timing ?? estimateTiming(splitSentences(content), durationMs) }];
    }
    return buildPlan(parts);
  },
  saveProgress: async (docId: string, sectionId: string, seconds: number) => {
    await api.put(`/documents/${docId}/progress`, { sectionId, positionSeconds: Math.round(seconds) });
  },
  updatePreferences: async (voice: string, speed: number) => {
    const me = await api.get<{ fullName: string }>('/users/me');
    await api.put('/users/me', { fullName: me.data.fullName, preferredVoice: voice, playbackSpeed: speed });
  },
};

export const learningApi = apiConfig.useMock ? mock : { ...mock, ...real };
