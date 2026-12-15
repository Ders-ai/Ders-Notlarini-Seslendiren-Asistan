import { useQuery } from '@tanstack/react-query';
import * as SecureStore from 'expo-secure-store';

import { offlineStore, type OfflineManifest } from '@/lib/offline';
import { usePlayerStore } from '@/store/player';
import type { NotificationPrefs } from '@/store/settings';
import type { UserDto } from '@/types/api';
import { api } from './client';
import { apiConfig } from './config';
import type { PrivacyLevel, SharedContentType } from './social';

/**
 * FG-1 Profil (UsersController: GET/PUT /users/me, PUT /users/me/password, DELETE /users/me,
 * GET /users/me/stats, GET /users/me/shares) ve paylaşımlar (PUT/DELETE /shares/{id}).
 * Üniversite alanı backend'de yok; cihazda saklanır.
 */
export type MyShare = {
  shareId: string;
  contentType: SharedContentType;
  contentId?: string;
  title: string;
  privacy: PrivacyLevel;
  groupId?: string | null;
  groupName?: string | null;
  underReview?: boolean;
  removed?: boolean;
  createdAt: string;
};
export type ProfileStats = { shares: number; friends: number; groups: number };
export type ProfileExtra = { university: string };
export type DownloadItem = { id: string; title: string; subject: string; minutes: number; sizeMb: number; progress?: number };

const wait = (ms = 400) => new Promise((r) => setTimeout(r, ms));
const ago = (h: number) => new Date(Date.now() - h * 3_600_000).toISOString();

let extra: ProfileExtra = { university: 'Fırat Üniversitesi' };
let shares: MyShare[] = [
  { shareId: 'ms1', contentType: 2, title: 'İkili Arama Ağaçları', privacy: 2, groupName: 'VY Çalışma Grubu', createdAt: ago(2) },
  { shareId: 'ms2', contentType: 1, title: 'Yığın ve Kuyruk', privacy: 1, createdAt: ago(30) },
  { shareId: 'ms3', contentType: 3, title: 'Veri Yapıları – Hafta 5', privacy: 3, createdAt: ago(80) },
];
let downloads: DownloadItem[] = [
  { id: 'dl1', title: 'İkili Arama Ağaçları', subject: 'Veri Yapıları', minutes: 11, sizeMb: 12 },
  { id: 'dl2', title: 'AVL Ağaçları', subject: 'Veri Yapıları', minutes: 9, sizeMb: 10 },
  { id: 'dl3', title: 'Yığın ve Kuyruk', subject: 'Veri Yapıları', minutes: 18, sizeMb: 20 },
  { id: 'dl4', title: 'Süreç Senkronizasyonu', subject: 'İşletim Sistemleri', minutes: 7, sizeMb: 8, progress: 0.45 },
];
export const DOWNLOAD_QUOTA_MB = 500;

const mock = {
  async stats(): Promise<ProfileStats> {
    await wait(250);
    return { shares: 8, friends: 12, groups: 3 };
  },
  async extra(): Promise<ProfileExtra> {
    await wait(150);
    return extra;
  },
  async updateProfile(user: UserDto, fullName: string, university: string): Promise<UserDto> {
    await wait(600);
    extra = { university: university.trim() };
    return { ...user, fullName: fullName.trim() };
  },
  async changePassword(current: string, next: string) {
    await wait(600);
    if (current.toLocaleLowerCase('tr-TR').includes('yanlis')) throw new Error('Mevcut şifre hatalı.');
    if (current === next) throw new Error('Yeni şifre eskisiyle aynı olamaz.');
  },
  async deleteAccount(password: string) {
    await wait(900);
    if (password.toLocaleLowerCase('tr-TR').includes('yanlis')) throw new Error('Şifre hatalı.');
  },
  async myShares(): Promise<MyShare[]> {
    await wait(300);
    return shares;
  },
  async updateShare(shareId: string, privacy: PrivacyLevel) {
    await wait(400);
    shares = shares.map((s) => (s.shareId === shareId ? { ...s, privacy, groupName: privacy === 2 ? s.groupName : undefined } : s));
  },
  async unshare(shareId: string) {
    await wait(400);
    shares = shares.filter((s) => s.shareId !== shareId);
  },
  async downloads(): Promise<DownloadItem[]> {
    await wait(250);
    downloads = downloads.map((d) => (d.progress != null && d.progress < 1 ? { ...d, progress: Math.min(1, d.progress + 0.15) } : d)).map((d) => (d.progress === 1 ? { ...d, progress: undefined } : d));
    return downloads;
  },
  async removeDownload(id: string) {
    await wait(200);
    downloads = downloads.filter((d) => d.id !== id);
  },
  async addDownload({ title, subject }: { docId: string; sectionId: string; title: string; subject: string }) {
    await wait(300);
    if (downloads.some((d) => d.title === title)) throw new Error('Bu bölüm zaten indirildi.');
    downloads = [...downloads, { id: Math.random().toString(36).slice(2, 10), title, subject, minutes: 6, sizeMb: 7, progress: 0 }];
  },
  async removeAllDownloads() {
    await wait(300);
    downloads = downloads.filter((d) => d.progress != null);
  },
};

const EXTRA_KEY = 'dersai.profileExtra';
let lastShares: MyShare[] = [];

const real = {
  ...mock,
  stats: async () => (await api.get<ProfileStats>('/users/me/stats')).data,
  async extra(): Promise<ProfileExtra> {
    const raw = await SecureStore.getItemAsync(EXTRA_KEY);
    return raw ? (JSON.parse(raw) as ProfileExtra) : { university: '' };
  },
  myShares: async () => (lastShares = (await api.get<MyShare[]>('/users/me/shares')).data),
  unshare: async (shareId: string) => void (await api.delete(`/shares/${shareId}`)),
  updateProfile: async (user: UserDto, fullName: string, university: string) => {
    extra = { university: university.trim() };
    await SecureStore.setItemAsync(EXTRA_KEY, JSON.stringify(extra));
    return (await api.put<UserDto>('/users/me', { fullName: fullName.trim(), preferredVoice: user.preferredVoice, playbackSpeed: user.playbackSpeed })).data;
  },
  changePassword: async (currentPassword: string, newPassword: string) => void (await api.put('/users/me/password', { currentPassword, newPassword })),
  // Backend şu an şifre istemiyor; şifre doğrulaması eklendiğinde gövdeye eklenecek.
  deleteAccount: async (_password: string) => void (await api.delete('/users/me')),
  // Grup paylaşımında grup korunur; diğer gizlilik düzeylerinde grup bilgisi gönderilmez.
  updateShare: async (shareId: string, privacy: PrivacyLevel) => {
    const groupId = privacy === 2 ? (lastShares.find((s) => s.shareId === shareId)?.groupId ?? null) : null;
    await api.put(`/shares/${shareId}`, { privacy, groupId });
  },

  // ---- Çevrimdışı dinleme: gerçek dosyalar (expo-file-system), indirme paketi sunucudan.
  async downloads(): Promise<DownloadItem[]> {
    const done = (await offlineStore.list()).map((e) => ({ id: e.sectionId, title: e.title, subject: e.subject, minutes: e.minutes, sizeMb: Math.round(e.sizeBytes / 1_048_576) }));
    const busy = [...inProgress.values()].filter((d) => !done.some((x) => x.id === d.id));
    return [...done, ...busy];
  },
  /**
   * GET .../audio/download: paket hazırsa 200 + manifest; parçalar hâlâ üretiliyorsa 202 + { readyParts, totalParts }
   * ve Retry-After başlığı döner. Liste satırı hemen görünür; üretim ilerlemesi ilk %30, dosya indirme kalan %70'tir.
   */
  async addDownload({ docId, sectionId, title, subject }: { docId: string; sectionId: string; title: string; subject: string }) {
    if (inProgress.has(sectionId) || (await offlineStore.list()).some((e) => e.sectionId === sectionId)) throw new Error('Bu bölüm zaten indirildi.');
    const voice = usePlayerStore.getState().voiceId;
    const set = (patch: Partial<DownloadItem>) => {
      const cur = inProgress.get(sectionId);
      if (cur) inProgress.set(sectionId, { ...cur, ...patch });
    };
    inProgress.set(sectionId, { id: sectionId, title, subject, minutes: 0, sizeMb: 0, progress: 0 });
    void (async () => {
      let manifest: OfflineManifest | null = null;
      for (let attempt = 0; attempt < DOWNLOAD_MAX_TRIES && !manifest; attempt++) {
        const res = await api.get<OfflineManifest | OfflinePending>(`/documents/${docId}/sections/${sectionId}/audio/download`, { params: { voice }, timeout: 40_000 });
        if (res.status === 202) {
          const p = res.data as OfflinePending;
          set({ progress: p.totalParts ? (0.3 * p.readyParts) / p.totalParts : 0 });
          const after = Number(res.headers['retry-after']);
          await new Promise((r) => setTimeout(r, (Number.isFinite(after) && after > 0 ? after : 3) * 1000));
        } else manifest = res.data as OfflineManifest;
      }
      if (!manifest) throw new Error('Ses dosyaları hazırlanamadı, biraz sonra yeniden dene.');
      const toAbs = (u: string) => (/^https?:/.test(u) ? u : `${apiConfig.baseUrl}${u.startsWith('/') ? '' : '/'}${u}`);
      manifest.parts = manifest.parts.map((p) => ({ ...p, url: toAbs(p.url) }));
      set({ minutes: manifest.minutes, sizeMb: Math.round(manifest.sizeMb), progress: 0.3 });
      await offlineStore.download({ docId, sectionId, title, subject }, manifest, (p) => set({ progress: 0.3 + 0.7 * p }));
    })()
      .catch((e) => (lastDownloadError = e instanceof Error ? e.message : 'İndirme başarısız.'))
      .finally(() => inProgress.delete(sectionId));
  },
  removeDownload: async (id: string) => offlineStore.remove(id),
  removeAllDownloads: async () => offlineStore.removeAll(),
};

type OfflinePending = { status: string; readyParts: number; totalParts: number; message: string };
/** 202 yanıtında en fazla bu kadar tekrar sorulur (sunucu her istekte ~25 sn bekler). */
const DOWNLOAD_MAX_TRIES = 12;
const inProgress = new Map<string, DownloadItem>();
let lastDownloadError: string | null = null;
/** Arka planda biten indirmenin hatası (ekran bir kez gösterir). */
export const takeDownloadError = () => {
  const e = lastDownloadError;
  lastDownloadError = null;
  return e;
};

export const usersApi = apiConfig.useMock ? mock : real;

// ------------------------------------------------------------------ telefon bildirimi tercihleri
/** Backend NotificationSettingsDto. Arkadaşlık isteği ve kabulü aynı ayara (friendRequests) bağlıdır. */
type NotificationSettingsDto = { friendRequests: boolean; groupShares: boolean; quizReady: boolean; reportResults: boolean; reviewReminders: boolean };
const fromDto = (d: NotificationSettingsDto): NotificationPrefs => ({
  friendRequests: d.friendRequests,
  groupShares: d.groupShares,
  quizReady: d.quizReady,
  reportResults: d.reportResults,
  reviewReminder: d.reviewReminders,
});
const toDto = (p: NotificationPrefs): NotificationSettingsDto => ({
  friendRequests: p.friendRequests,
  groupShares: p.groupShares,
  quizReady: p.quizReady,
  reportResults: p.reportResults,
  reviewReminders: p.reviewReminder,
});

/** GET/PUT users/me/notification-settings. Örnek veri modunda tercihler yalnızca cihazda tutulur. */
export const notificationSettingsApi = {
  async get(): Promise<NotificationPrefs | null> {
    if (apiConfig.useMock) return null;
    return fromDto((await api.get<NotificationSettingsDto>('/users/me/notification-settings')).data);
  },
  async save(prefs: NotificationPrefs): Promise<NotificationPrefs> {
    if (apiConfig.useMock) {
      await wait(200);
      return prefs;
    }
    return fromDto((await api.put<NotificationSettingsDto>('/users/me/notification-settings', toDto(prefs))).data);
  },
};

export const useProfileStats = () => useQuery({ queryKey: ['profileStats'], queryFn: usersApi.stats });
export const useProfileExtra = () => useQuery({ queryKey: ['profileExtra'], queryFn: usersApi.extra });
export const useMyShares = () => useQuery({ queryKey: ['myShares'], queryFn: usersApi.myShares });
export const useDownloads = () =>
  useQuery({ queryKey: ['downloads'], queryFn: usersApi.downloads, refetchInterval: (q) => (q.state.data?.some((d) => d.progress != null) ? 1500 : false) });
