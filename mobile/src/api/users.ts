import { useQuery } from '@tanstack/react-query';

import type { UserDto } from '@/types/api';
import { api } from './client';
import { apiConfig } from './config';
import type { PrivacyLevel, SharedContentType } from './social';

/**
 * FG-1 Profil (UsersController: GET/PUT /users/me, PUT /users/me/password, DELETE /users/me) ve
 * "Paylaşımlarım" (PUT /shares/{id}). Üniversite, profil istatistikleri ve paylaşımlarım listesi
 * backend'de henüz yok; mock'ta tutulur.
 */
export type MyShare = { shareId: string; contentType: SharedContentType; title: string; privacy: PrivacyLevel; groupName?: string; createdAt: string };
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
  async addDownload(title: string, subject: string) {
    await wait(300);
    if (downloads.some((d) => d.title === title)) throw new Error('Bu bölüm zaten indirildi.');
    downloads = [...downloads, { id: Math.random().toString(36).slice(2, 10), title, subject, minutes: 6, sizeMb: 7, progress: 0 }];
  },
  async removeAllDownloads() {
    await wait(300);
    downloads = downloads.filter((d) => d.progress != null);
  },
};

const real = {
  ...mock,
  updateProfile: async (user: UserDto, fullName: string, university: string) => {
    extra = { university: university.trim() };
    return (await api.put<UserDto>('/users/me', { fullName: fullName.trim(), preferredVoice: user.preferredVoice, playbackSpeed: user.playbackSpeed })).data;
  },
  changePassword: async (currentPassword: string, newPassword: string) => void (await api.put('/users/me/password', { currentPassword, newPassword })),
  // Backend şu an şifre istemiyor; şifre doğrulaması eklendiğinde gövdeye eklenecek.
  deleteAccount: async (_password: string) => void (await api.delete('/users/me')),
  updateShare: async (shareId: string, privacy: PrivacyLevel) => void (await api.put(`/shares/${shareId}`, { privacy, groupId: null })),
};

export const usersApi = apiConfig.useMock ? mock : real;

export const useProfileStats = () => useQuery({ queryKey: ['profileStats'], queryFn: usersApi.stats });
export const useProfileExtra = () => useQuery({ queryKey: ['profileExtra'], queryFn: usersApi.extra });
export const useMyShares = () => useQuery({ queryKey: ['myShares'], queryFn: usersApi.myShares });
export const useDownloads = () =>
  useQuery({ queryKey: ['downloads'], queryFn: usersApi.downloads, refetchInterval: (q) => (q.state.data?.some((d) => d.progress != null) ? 1500 : false) });
