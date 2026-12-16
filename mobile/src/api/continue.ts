import { useQuery } from '@tanstack/react-query';

import { flatten } from '@/features/documents/flatten';
import type { DocumentListItemDto } from '@/types/api';
import { api } from './client';
import { apiConfig } from './config';
import { documentsApi } from './documents';

/** Bugün ekranındaki "Devam et" kartı: en son dinlenen belge ve bölüm (GET documents/{id}/progress). */
export type ContinueInfo = {
  docId: string;
  docTitle: string;
  sectionId: string;
  sectionTitle: string;
  position: number;
  count: number;
  progress: number;
  minutesLeft: number | null;
  /** false: bu belgede henüz dinleme yok; kart "Dinlemeye başla" olarak gösterilir. */
  started: boolean;
};
type ProgressDto = { documentId: string; sectionId: string | null; positionSeconds: number; updatedAt: string };

async function build(docId: string, sectionMatch: (title: string, id: string) => boolean, progress?: number, minutesLeft?: number | null, started = true): Promise<ContinueInfo | null> {
  const doc = await documentsApi.get(docId);
  const flat = flatten(doc.sections);
  if (!flat.length) return null;
  const i = Math.max(0, flat.findIndex((f) => sectionMatch(f.node.title, f.node.id)));
  const f = flat[i]!;
  return {
    docId: doc.id,
    docTitle: doc.title,
    sectionId: f.node.id,
    sectionTitle: f.node.title.replace(/^[\d.]+\s*/, ''),
    position: i + 1,
    count: flat.length,
    progress: progress ?? (i + 0.5) / flat.length,
    minutesLeft: minutesLeft ?? null,
    started,
  };
}

async function load(docs: DocumentListItemDto[]): Promise<ContinueInfo | null> {
  const ready = docs.filter((d) => d.status === 'Ready');
  if (!ready.length) return null;
  if (apiConfig.useMock) {
    const d = ready.find((x) => x.id === 'vy5') ?? ready[0]!;
    return build(d.id, (t) => t.includes('İkili Arama Ağaçları'), 0.62, 7);
  }
  // En son dinlenen: ilk 5 hazır belgenin dinleme konumlarından en yenisi.
  const res = await Promise.allSettled(ready.slice(0, 5).map((d) => api.get<ProgressDto | null>(`/documents/${d.id}/progress`)));
  const latest = res
    .map((r) => (r.status === 'fulfilled' ? r.value.data : null))
    .filter((p): p is ProgressDto => !!p && !!p.sectionId)
    .sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))[0];
  // Henüz dinleme yoksa en son yüklenen hazır belgenin ilk bölümü önerilir.
  if (!latest) {
    const newest = [...ready].sort((a, b) => b.createdAt.localeCompare(a.createdAt))[0]!;
    return build(newest.id, () => true, 0, null, false);
  }
  return build(latest.documentId, (_t, id) => id === latest.sectionId);
}

export const useContinueListening = (docs: DocumentListItemDto[] | undefined) =>
  useQuery({ queryKey: ['continue', docs?.map((d) => d.id).join(',')], queryFn: () => load(docs ?? []), enabled: !!docs });
