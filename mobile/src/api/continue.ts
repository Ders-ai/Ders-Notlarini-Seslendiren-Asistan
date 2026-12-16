import { useQuery } from '@tanstack/react-query';

import { flatten } from '@/features/documents/flatten';
import { estimateSeconds, splitSentences } from '@/lib/sentences';
import type { DocumentListItemDto } from '@/types/api';
import { api } from './client';
import { apiConfig } from './config';
import { documentsApi } from './documents';
import { learningApi } from './learning';

/**
 * Bugün ekranındaki "Devam et" kartı. Kart her zaman bir şey gösterir:
 * - en son dinlenen bölüm ve bölüm içinde kalınan yer (GET documents/{id}/progress),
 * - bölüm bitmişse sıradaki bölüm,
 * - hiç dinleme yoksa en son yüklenen belgenin ilk bölümü ("Dinlemeye başla"),
 * - belge henüz işleniyorsa "Hazırlanıyor".
 */
export type ContinueInfo = {
  docId: string;
  docTitle: string;
  sectionId: string;
  sectionTitle: string;
  /** Bölümün belgedeki sırası (1'den başlar) ve toplam bölüm sayısı. */
  position: number;
  count: number;
  /** Bölüm içindeki ilerleme (0–1). */
  progress: number;
  minutesLeft: number | null;
  /** Oynatıcının başlayacağı saniye (kalınan yer). */
  startSec: number;
  /** "continue": yarıda kalmış · "next": önceki bölüm bitti · "start": hiç dinlenmedi · "processing": belge hazırlanıyor. */
  state: 'continue' | 'next' | 'start' | 'processing';
};
type ProgressDto = { documentId: string; sectionId: string | null; positionSeconds: number; updatedAt: string };

/** Bölüm sesinin tahmini süresi (sn), 1,0 hızda. Sunucu sesi de bu hızda üretilir. */
async function sectionSeconds(docId: string, sectionId: string) {
  const s = await learningApi.section(docId, sectionId);
  return splitSentences(s.content ?? '').reduce((a, x) => a + estimateSeconds(x, 1), 0);
}

async function build(docId: string, pick: (flat: ReturnType<typeof flatten>) => number, positionSec: number, state: ContinueInfo['state']): Promise<ContinueInfo | null> {
  const doc = await documentsApi.get(docId);
  const flat = flatten(doc.sections);
  if (!flat.length) return null;
  const i = Math.min(flat.length - 1, Math.max(0, pick(flat)));
  const f = flat[i]!;
  const total = await sectionSeconds(doc.id, f.node.id).catch(() => 0);
  const pos = Math.min(positionSec, total);
  return {
    docId: doc.id,
    docTitle: doc.title,
    sectionId: f.node.id,
    sectionTitle: f.node.title.replace(/^[\d.]+\s*/, ''),
    position: i + 1,
    count: flat.length,
    progress: total ? pos / total : 0,
    minutesLeft: total ? Math.max(1, Math.ceil((total - pos) / 60)) : null,
    startSec: pos,
    state,
  };
}

const newestFirst = (a: DocumentListItemDto, b: DocumentListItemDto) => b.createdAt.localeCompare(a.createdAt);

async function load(docs: DocumentListItemDto[]): Promise<ContinueInfo | null> {
  const ready = docs.filter((d) => d.status === 'Ready').sort(newestFirst);
  if (!ready.length) {
    // Belge yüklenmiş ama henüz hazır değil: kart "Hazırlanıyor" olarak görünür.
    const busy = docs.filter((d) => d.status === 'Uploaded' || d.status === 'Processing').sort(newestFirst)[0];
    return busy
      ? { docId: busy.id, docTitle: busy.title, sectionId: '', sectionTitle: busy.title, position: 0, count: 0, progress: 0, minutesLeft: null, startSec: 0, state: 'processing' }
      : null;
  }
  if (apiConfig.useMock) {
    const d = ready.find((x) => x.id === 'vy5') ?? ready[0]!;
    const info = await build(d.id, (flat) => flat.findIndex((f) => f.node.title.includes('İkili Arama Ağaçları')), 0, 'continue');
    return info && { ...info, progress: 0.62, minutesLeft: 7 };
  }
  // En son dinlenen: hazır belgelerin (en yeni 8) dinleme konumlarından en yenisi.
  const res = await Promise.allSettled(ready.slice(0, 8).map((d) => api.get<ProgressDto | null>(`/documents/${d.id}/progress`)));
  const latest = res
    .map((r) => (r.status === 'fulfilled' ? r.value.data : null))
    .filter((p): p is ProgressDto => !!p && !!p.sectionId)
    .sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))[0];
  if (!latest) return build(ready[0]!.id, () => 0, 0, 'start');

  const info = await build(latest.documentId, (flat) => flat.findIndex((f) => f.node.id === latest.sectionId), latest.positionSeconds, 'continue');
  // Bölüm bitmişse (son 5 sn) sıradaki bölüm önerilir.
  if (info && info.progress >= 0.97 && info.position < info.count) {
    return build(latest.documentId, () => info.position, 0, 'next');
  }
  return info;
}

/** Belge listesi ya da durumları değişince ve ekrana her dönüldüğünde yeniden hesaplanır. */
export const useContinueListening = (docs: DocumentListItemDto[] | undefined) =>
  useQuery({
    queryKey: ['continue', docs?.map((d) => `${d.id}:${d.status}`).join(',')],
    queryFn: () => load(docs ?? []),
    enabled: !!docs,
    staleTime: 0,
  });
