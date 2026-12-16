import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import type { DocumentDetailDto, DocumentListItemDto, PagedResult } from '@/types/api';
import { api } from './client';
import { apiConfig } from './config';
import { mockDb } from './mockDb';

/** Yüklenebilecek en büyük dosya (FG-2). */
export const MAX_UPLOAD_BYTES = 20 * 1024 * 1024;
export const ALLOWED_TYPES = ['pdf', 'docx'];

export type PickedFile = { uri: string; name: string; size: number; mimeType?: string | null };

const wait = (ms = 400) => new Promise((r) => setTimeout(r, ms));

/** Dosya adından okunur başlık: uzantı atılır, alt çizgiler boşluk olur ("Vize_Notu.pdf" → "Vize Notu"). */
export const niceTitle = (t: string) =>
  t
    .replace(/\.(pdf|docx?)$/i, '')
    .replace(/[_]+/g, ' ')
    .replace(/\s{2,}/g, ' ')
    .trim() || t;
const withTitle = <T extends { title: string }>(d: T): T => ({ ...d, title: niceTitle(d.title) });

// --- İstekler: src/SesliAsistan.API/Controllers/DocumentsController.cs ---
const real = {
  async list(search?: string) {
    const res = await api.get<PagedResult<DocumentListItemDto>>('/documents', { params: { page: 1, pageSize: 50, search } });
    return res.data.items.map(withTitle);
  },
  async get(id: string) {
    return withTitle((await api.get<DocumentDetailDto>(`/documents/${id}`)).data);
  },
  async upload(file: PickedFile, onProgress: (p: number) => void) {
    const form = new FormData();
    form.append('file', { uri: file.uri, name: file.name, type: file.mimeType ?? 'application/octet-stream' } as unknown as Blob);
    const res = await api.post<DocumentListItemDto>('/documents', form, {
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 120_000,
      onUploadProgress: (e) => e.total && onProgress(e.loaded / e.total),
    });
    return withTitle(res.data);
  },
  async remove(id: string) {
    await api.delete(`/documents/${id}`);
  },
  async reprocess(id: string) {
    await api.post(`/documents/${id}/reprocess`);
  },
};

const mock = {
  async list(search?: string) {
    await wait();
    const q = search?.trim().toLocaleLowerCase('tr');
    return mockDb.list().filter((d) => !q || d.title.toLocaleLowerCase('tr').includes(q));
  },
  async get(id: string) {
    await wait(250);
    const d = mockDb.get(id);
    if (!d) throw new Error('Belge bulunamadı.');
    return d;
  },
  async upload(file: PickedFile, onProgress: (p: number) => void) {
    for (let p = 0; p <= 1; p += 0.1) {
      onProgress(p);
      await wait(180);
    }
    const d = mockDb.add(file.name, file.size);
    return { id: d.id, title: d.title, fileType: d.fileType, fileSizeBytes: d.fileSizeBytes, status: d.status, createdAt: d.createdAt };
  },
  async remove(id: string) {
    await wait();
    mockDb.remove(id);
  },
  async reprocess(id: string) {
    await wait();
    mockDb.reprocess(id);
  },
};

export const documentsApi = apiConfig.useMock ? mock : real;

// --- React Query kancaları ---
const isBusy = (s?: string) => s === 'Uploaded' || s === 'Processing';

export function useDocuments(search?: string) {
  return useQuery({
    queryKey: ['documents', search ?? ''],
    queryFn: () => documentsApi.list(search),
    // İşlenen belge varsa listeyi 3 sn'de bir yenile.
    refetchInterval: (q) => (q.state.data?.some((d) => isBusy(d.status)) ? 3000 : false),
  });
}

export function useDocument(id: string) {
  return useQuery({
    queryKey: ['document', id],
    queryFn: () => documentsApi.get(id),
    refetchInterval: (q) => (isBusy(q.state.data?.status) ? 3000 : false),
  });
}

export function useDeleteDocument() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => documentsApi.remove(id),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['documents'] }),
  });
}

export function useReprocessDocument() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => documentsApi.reprocess(id),
    onSuccess: (_d, id) => {
      qc.invalidateQueries({ queryKey: ['documents'] });
      qc.invalidateQueries({ queryKey: ['document', id] });
    },
  });
}

export const formatSize = (b: number) => (b >= 1024 * 1024 ? `${(b / 1024 / 1024).toFixed(1).replace('.', ',')} MB` : `${Math.max(1, Math.round(b / 1024))} KB`);
