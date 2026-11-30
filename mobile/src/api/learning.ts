import { api } from './client';
import { apiConfig } from './config';
import { mockDb } from './mockDb';
import { mockSectionText } from './mockContent';
import { splitSentences } from '@/lib/sentences';
import type { SectionContentDto, SectionNodeDto } from '@/types/api';

export type SummaryLength = 'Short' | 'Medium' | 'Detailed';
export type AudioResultDto = { audioId: string; url: string; voice: string; speed: number; durationSeconds: number; fromCache: boolean };
export type SummaryDto = { id: string; documentId: string; sectionId: string | null; length: SummaryLength; content: string; createdAt: string };
export type VoiceDto = { id: string; name: string; gender: string; locale: string };

/** Azure TTS sesleri (raporlardaki Emel ve Ahmet). */
export const VOICES: VoiceDto[] = [
  { id: 'tr-TR-EmelNeural', name: 'Emel', gender: 'Kadın', locale: 'tr-TR' },
  { id: 'tr-TR-AhmetNeural', name: 'Ahmet', gender: 'Erkek', locale: 'tr-TR' },
];
export const SPEEDS = [0.5, 0.75, 1, 1.25, 1.5, 2];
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
  async saveProgress(_docId: string, _sectionId: string, _seconds: number) {},
  async updatePreferences(_voice: string, _speed: number) {
    await wait(300);
  },
};

// Gerçek uç noktalar: DocumentsController, SummariesController, UsersController.
const real = {
  section: async (docId: string, sectionId: string) => (await api.get<SectionContentDto>(`/documents/${docId}/sections/${sectionId}`)).data,
  summary: async (docId: string, sectionId: string, length: SummaryLength) =>
    (await api.post<SummaryDto>(`/documents/${docId}/sections/${sectionId}/summary`, { length })).data,
  audio: async (docId: string, sectionId: string, voice: string, speed: number) =>
    (await api.get<AudioResultDto>(`/documents/${docId}/sections/${sectionId}/audio`, { params: { voice, speed } })).data,
  saveProgress: async (docId: string, sectionId: string, seconds: number) => {
    await api.put(`/documents/${docId}/progress`, { sectionId, positionSeconds: Math.round(seconds) });
  },
  updatePreferences: async (voice: string, speed: number) => {
    const me = await api.get<{ fullName: string }>('/users/me');
    await api.put('/users/me', { fullName: me.data.fullName, preferredVoice: voice, playbackSpeed: speed });
  },
};

export const learningApi = apiConfig.useMock ? mock : { ...mock, ...real };
