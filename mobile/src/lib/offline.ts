import { Directory, File, Paths } from 'expo-file-system';

import { buildPlan, type AudioPlan, type PartTiming } from './timing';

/**
 * Çevrimdışı dinleme (FG-9, Hafta 8 · IndirmePaketiServisi).
 * Sunucu bölüm sesi için bir indirme paketi (manifest) verir; telefon her parçayı indirir,
 * boyutunu ve SHA-256 değerini paketle karşılaştırır. Bozuk/eksik parça varsa indirme tamamlanmış sayılmaz.
 * Dosyalar uygulamanın belge klasöründe tutulur (sistem kendiliğinden silmez).
 */
export type OfflinePart = {
  index: number;
  url: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  sha256: string;
  durationMs: number;
  timing?: PartTiming | null;
};
export type OfflineManifest = { version: number; key: string; title: string; sizeBytes: number; sizeMb: number; durationMs: number; minutes: number; parts: OfflinePart[] };
export type OfflineEntry = { sectionId: string; docId: string; title: string; subject: string; sizeBytes: number; minutes: number; savedAt: string };

const root = () => new Directory(Paths.document, 'offline');
const dirFor = (sectionId: string) => new Directory(root(), sectionId.replace(/[^a-zA-Z0-9_-]/g, '_'));
const indexFile = () => new File(root(), 'index.json');

function ensure(dir: Directory) {
  if (!dir.exists) dir.create({ intermediates: true, idempotent: true });
}

async function readIndex(): Promise<OfflineEntry[]> {
  try {
    const f = indexFile();
    return f.exists ? (JSON.parse(await f.text()) as OfflineEntry[]) : [];
  } catch {
    return [];
  }
}

async function writeIndex(list: OfflineEntry[]) {
  ensure(root());
  const f = indexFile();
  if (!f.exists) f.create();
  await f.write(JSON.stringify(list));
}

/** İndirilen parçayı pakete göre doğrular: boyut ve SHA-256 tutmalı. */
export async function verifyPart(file: File, part: OfflinePart): Promise<boolean> {
  if (!file.exists) return false;
  if (part.sizeBytes && file.size !== part.sizeBytes) return false;
  if (!part.sha256) return true;
  return (await file.digest('SHA-256')).toLowerCase() === part.sha256.toLowerCase();
}

export const offlineStore = {
  list: readIndex,

  async usedBytes() {
    return (await readIndex()).reduce((a, e) => a + e.sizeBytes, 0);
  },

  /**
   * Paketteki parçaları indirir ve doğrular. Her parça en fazla iki kez denenir.
   * onProgress: 0–1 arası ilerleme (indirilen bayt / toplam).
   */
  async download(meta: Omit<OfflineEntry, 'sizeBytes' | 'minutes' | 'savedAt'>, manifest: OfflineManifest, onProgress?: (p: number) => void) {
    ensure(root());
    const dir = dirFor(meta.sectionId);
    if (dir.exists) dir.delete();
    dir.create({ intermediates: true });
    let done = 0;
    const total = manifest.sizeBytes || manifest.parts.reduce((a, p) => a + p.sizeBytes, 0) || 1;
    for (const part of [...manifest.parts].sort((a, b) => a.index - b.index)) {
      let ok = false;
      for (let attempt = 0; attempt < 2 && !ok; attempt++) {
        const target = new File(dir, part.fileName);
        if (target.exists) target.delete();
        const f = await File.downloadFileAsync(part.url, target);
        ok = await verifyPart(f, part);
        if (!ok && f.exists) f.delete();
      }
      if (!ok) {
        dir.delete();
        throw new Error(`Ses parçası ${part.index + 1} bozuk indi. İnternet bağlantını kontrol edip tekrar dene.`);
      }
      done += part.sizeBytes;
      onProgress?.(Math.min(1, done / total));
    }
    const m = new File(dir, 'manifest.json');
    m.create();
    await m.write(JSON.stringify(manifest));
    const list = (await readIndex()).filter((e) => e.sectionId !== meta.sectionId);
    list.push({ ...meta, sizeBytes: total, minutes: manifest.minutes, savedAt: new Date().toISOString() });
    await writeIndex(list);
  },

  /** İndirilmiş ve sağlam bir kopya varsa oynatıcı planını döndürür; yoksa null. */
  async planFor(sectionId: string): Promise<AudioPlan | null> {
    try {
      const dir = dirFor(sectionId);
      const m = new File(dir, 'manifest.json');
      if (!dir.exists || !m.exists) return null;
      const manifest = JSON.parse(await m.text()) as OfflineManifest;
      const parts = manifest.parts.sort((a, b) => a.index - b.index).map((p) => ({ p, file: new File(dir, p.fileName) }));
      if (parts.some(({ file }) => !file.exists)) return null;
      return buildPlan(
        parts.map(({ p, file }) => ({
          uri: file.uri,
          durationMs: p.durationMs,
          timing: p.timing ?? { sentences: [], durationMs: p.durationMs, estimated: true },
        })),
      );
    } catch {
      return null;
    }
  },

  async remove(sectionId: string) {
    const dir = dirFor(sectionId);
    if (dir.exists) dir.delete();
    await writeIndex((await readIndex()).filter((e) => e.sectionId !== sectionId));
  },

  async removeAll() {
    const r = root();
    if (r.exists) r.delete();
  },
};
