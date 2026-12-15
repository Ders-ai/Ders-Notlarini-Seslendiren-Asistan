import { useQuery } from '@tanstack/react-query';

import { api } from './client';
import { apiConfig } from './config';
import { socialApi, type SharedContentType } from './social';

/**
 * FG-8 Yönetim paneli (AdminController, yalnızca "AdminOnly" politikası).
 * GET admin/stats, GET admin/reports, PUT admin/reports/{id}, GET admin/users, GET admin/users/{id},
 * PUT admin/users/{id}/status, GET admin/audit. Dış servis kotaları (TTS, Groq) yalnızca örnek veride var.
 * ReportStatus: 0 Open, 1 UnderReview, 2 Reviewed, 3 ContentRemoved, 4 Dismissed.
 */
export const ReportStatus = { Open: 0, UnderReview: 1, Reviewed: 2, ContentRemoved: 3, Dismissed: 4 } as const;
export type AdminStatsDto = {
  totalUsers: number;
  activeUsers7Days: number;
  totalDocuments: number;
  totalSharedContents: number;
  openReportsCount: number;
  totalTtsGenerated: number;
  totalQuizzesGenerated: number;
  ttsQuotaUsed?: number;
  groqDailyUsed?: number;
};
export type ContentReportDto = {
  id: string;
  sharedContentId: string;
  contentTitle: string;
  contentType: SharedContentType;
  reporterId: string;
  reporterName: string;
  reason: string;
  status: number;
  reportCount: number;
  createdAt: string;
  ownerId?: string;
  ownerName?: string;
  visibility?: number;
};
/** Aynı içeriğe gelen şikâyetler tek kartta toplanır (7.2). */
export type ReportGroup = {
  sharedContentId: string;
  title: string;
  contentType: SharedContentType;
  ownerId: string;
  ownerName: string;
  visibility: number;
  status: number;
  count: number;
  reasons: { reason: string; count: number }[];
  notes: string[];
  autoHidden: boolean;
  reportIds: string[];
  priorViolations: number;
};
export type AdminUser = { id: string; fullName: string; email?: string; role: 'Student' | 'Admin'; suspended: boolean; suspendedUntil?: string | null; reports: number; documents: number; shares: number; removedContents: number; createdAt: string; note?: string };
export type AuditEntry = { id: string; action: 1 | 2 | 3 | 4; title: string; detail: string; admin: string; createdAt: string; reason?: string | null };
export type AdminTab = 'open' | 'review' | 'closed';

/** Bir içerik bu kadar şikâyet alınca karar beklemeden otomatik gizlenir. */
export const AUTO_HIDE_AT = 3;
export const SUSPEND_OPTIONS = [
  { days: 1, label: '1 gün' },
  { days: 7, label: '7 gün' },
  { days: 30, label: '30 gün' },
  { days: null, label: 'Süresiz' },
] as const;

const wait = (ms = 400) => new Promise((r) => setTimeout(r, ms));
const ago = (h: number) => new Date(Date.now() - h * 3_600_000).toISOString();
const uid = () => Math.random().toString(36).slice(2, 10);

let reports: ContentReportDto[] = [
  ...['Yanlış bilgi', 'Yanlış bilgi: 3. kartta 2NF ile 3NF karıştırılmış.', 'Spam'].map((reason, i) => ({
    id: `r1${i}`, sharedContentId: 's1', contentTitle: 'Normalizasyon – 3. Bölüm', contentType: 2 as const, reporterId: `u${i}`, reporterName: `Kullanıcı ${300 + i}`, reason, status: 0, reportCount: 3, createdAt: ago(3 + i), ownerId: 'u-yunus', ownerName: 'Yunus Dik', visibility: 1,
  })),
  ...['Telif hakkı ihlali', 'Telif hakkı ihlali: kitaptan birebir kopya.'].map((reason, i) => ({
    id: `r2${i}`, sharedContentId: 's-odev', contentTitle: 'Ödev cevapları', contentType: 1 as const, reporterId: `v${i}`, reporterName: `Kullanıcı ${500 + i}`, reason, status: 0, reportCount: 2, createdAt: ago(8 + i), ownerId: 'u4821', ownerName: 'Kullanıcı 4821', visibility: 3,
  })),
  { id: 'r30', sharedContentId: 's-den', contentTitle: 'Deneme', contentType: 3, reporterId: 'w0', reporterName: 'Kullanıcı 700', reason: 'Spam', status: 0, reportCount: 1, createdAt: ago(20), ownerId: 'u1907', ownerName: 'Kullanıcı 1907', visibility: 3 },
  { id: 'r40', sharedContentId: 's-yk', contentTitle: 'Yığın ve Kuyruk', contentType: 1, reporterId: 'w1', reporterName: 'Kullanıcı 701', reason: 'Diğer', status: 4, reportCount: 1, createdAt: ago(40), ownerId: 'me', ownerName: 'Dilara Ertuğrul', visibility: 1 },
];

let users: AdminUser[] = [
  { id: 'u4821', fullName: 'Kullanıcı 4821', role: 'Student', suspended: true, suspendedUntil: ago(-24 * 6), reports: 5, documents: 4, shares: 6, removedContents: 2, createdAt: ago(24 * 60) },
  { id: 'u-yunus', fullName: 'Yunus Dik', role: 'Student', suspended: false, reports: 3, documents: 23, shares: 8, removedContents: 0, createdAt: ago(24 * 50) },
  { id: 'u-kerim', fullName: 'Abdulkerim Yılmaz', role: 'Admin', suspended: false, reports: 0, documents: 11, shares: 5, removedContents: 0, createdAt: ago(24 * 50) },
  { id: 'u1907', fullName: 'Kullanıcı 1907', role: 'Student', suspended: false, reports: 1, documents: 2, shares: 1, removedContents: 0, createdAt: ago(24 * 30), note: 'Askı kaldırıldı' },
  { id: 'u-zeynep', fullName: 'Zeynep Aydın', role: 'Student', suspended: false, reports: 0, documents: 9, shares: 2, removedContents: 0, createdAt: ago(24 * 20) },
  { id: 'u-elif', fullName: 'Elif Kaya', role: 'Student', suspended: false, reports: 0, documents: 5, shares: 3, removedContents: 0, createdAt: ago(24 * 12) },
];

let audit: AuditEntry[] = [
  { id: 'a1', action: 1, title: 'İçerik kaldırıldı', detail: '“Ödev cevapları” · Telif hakkı', admin: 'Admin', createdAt: ago(1) },
  { id: 'a2', action: 3, title: 'Kullanıcı askıya alındı', detail: 'Kullanıcı 4821 · 7 gün', admin: 'Admin', createdAt: ago(0.9) },
  { id: 'a3', action: 2, title: 'Şikâyet reddedildi', detail: '“Yığın ve Kuyruk” yeniden yayında', admin: 'Admin', createdAt: ago(16) },
  { id: 'a4', action: 4, title: 'Askı kaldırıldı', detail: 'Kullanıcı 1907', admin: 'Admin', createdAt: ago(24 * 34) },
];

/** Tek tek şikâyetleri içerik bazında toplar. Gerçek API de aynı biçimde liste döndüğü için iki tarafta kullanılır. */
export function groupReports(list: ContentReportDto[]): ReportGroup[] {
  const map = new Map<string, ReportGroup>();
  for (const r of list) {
    const g =
      map.get(r.sharedContentId) ??
      ({
        sharedContentId: r.sharedContentId,
        title: r.contentTitle,
        contentType: r.contentType,
        ownerId: r.ownerId ?? '',
        ownerName: r.ownerName ?? 'Bilinmeyen kullanıcı',
        visibility: r.visibility ?? 3,
        status: r.status,
        count: 0,
        reasons: [],
        notes: [],
        autoHidden: false,
        reportIds: [],
        priorViolations: 0,
      } as ReportGroup);
    g.count++;
    g.reportIds.push(r.id);
    const [head, ...rest] = r.reason.split(':');
    const key = head!.trim();
    const ex = g.reasons.find((x) => x.reason === key);
    if (ex) ex.count++;
    else g.reasons.push({ reason: key, count: 1 });
    if (rest.length) g.notes.push(rest.join(':').trim());
    g.status = Math.min(g.status, r.status);
    map.set(r.sharedContentId, g);
  }
  return [...map.values()]
    .map((g) => ({ ...g, reasons: g.reasons.sort((a, b) => b.count - a.count), autoHidden: g.status <= 1 && g.count >= AUTO_HIDE_AT, priorViolations: users.find((u) => u.id === g.ownerId)?.removedContents ?? 0 }))
    .sort((a, b) => b.count - a.count);
}

const log = (e: Omit<AuditEntry, 'id' | 'createdAt' | 'admin'>) => audit.unshift({ ...e, id: uid(), admin: 'Admin', createdAt: new Date().toISOString() });

const mock = {
  async stats(): Promise<AdminStatsDto> {
    await wait(300);
    return {
      totalUsers: 1180,
      activeUsers7Days: 342,
      totalDocuments: 518,
      totalSharedContents: 640,
      openReportsCount: groupReports(reports).filter((g) => g.status <= 1).reduce((a, g) => a + g.count, 0),
      totalTtsGenerated: 860,
      totalQuizzesGenerated: 346,
      ttsQuotaUsed: 0.61,
      groqDailyUsed: 0.34,
    };
  },
  async reports(): Promise<ContentReportDto[]> {
    await wait(300);
    return reports;
  },
  async startReview(group: ReportGroup) {
    reports = reports.map((r) => (group.reportIds.includes(r.id) && r.status === 0 ? { ...r, status: 1 } : r));
  },
  async decide(group: ReportGroup, decision: 3 | 4, note: string) {
    await wait(600);
    // Sunucu tarafında karar sonrası bildirimler: sahibine (kaldırılırsa gerekçeyle) ve şikâyet edenlere (yalnızca sonuç).
    if (group.ownerId === 'me' && decision === 3) await socialApi.pushMock(`“${group.title}” içeriğin kaldırıldı. Gerekçe: ${note}`);
    reports = reports.map((r) => (group.reportIds.includes(r.id) ? { ...r, status: decision } : r));
    if (decision === 3) {
      users = users.map((u) => (u.id === group.ownerId ? { ...u, removedContents: u.removedContents + 1 } : u));
      log({ action: 1, title: 'İçerik kaldırıldı', detail: `“${group.title}” · ${group.reasons[0]?.reason ?? ''}`, reason: note });
    } else log({ action: 2, title: 'Şikâyet reddedildi', detail: `“${group.title}” yeniden yayında`, reason: note });
  },
  async users(): Promise<AdminUser[]> {
    await wait(300);
    return users;
  },
  async user(id: string): Promise<AdminUser> {
    await wait(150);
    const u = users.find((x) => x.id === id);
    if (!u) throw new Error('Kullanıcı bulunamadı.');
    return u;
  },
  async setStatus(userId: string, suspended: boolean, days: number | null, reason: string) {
    await wait(600);
    const until = suspended && days ? new Date(Date.now() + days * 86_400_000).toISOString() : null;
    users = users.map((u) => (u.id === userId ? { ...u, suspended, suspendedUntil: until, note: suspended ? undefined : 'Askı kaldırıldı' } : u));
    const name = users.find((u) => u.id === userId)?.fullName ?? '';
    if (suspended) log({ action: 3, title: 'Kullanıcı askıya alındı', detail: `${name} · ${days ? `${days} gün` : 'süresiz'}`, reason });
    else log({ action: 4, title: 'Askı kaldırıldı', detail: name, reason });
  },
  async audit(): Promise<AuditEntry[]> {
    await wait(300);
    return audit;
  },
};

/** Backend AdminUserDto: role metin döner ("Student" / "Admin"); eski sürümlerin sayı biçimi de kabul edilir. */
type AdminUserDto = Omit<AdminUser, 'role' | 'note'> & { role: number | 'Student' | 'Admin'; lastLoginAt?: string | null };
type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number };
const toUser = (u: AdminUserDto): AdminUser => ({ ...u, role: u.role === 2 || u.role === 'Admin' ? 'Admin' : 'Student' });

const real = {
  ...mock,
  // Liste sayfalı gelir; panel tüm kullanıcıları sayfa sayfa toplar (en fazla 500).
  async users(): Promise<AdminUser[]> {
    const out: AdminUser[] = [];
    for (let page = 1; page <= 5; page++) {
      const { data } = await api.get<Paged<AdminUserDto>>('/admin/users', { params: { page, pageSize: 100 } });
      out.push(...data.items.map(toUser));
      if (out.length >= data.totalCount || data.items.length === 0) break;
    }
    return out;
  },
  user: async (id: string) => toUser((await api.get<AdminUserDto>(`/admin/users/${id}`)).data),
  audit: async () => (await api.get<AuditEntry[]>('/admin/audit', { params: { limit: 200 } })).data,
  stats: async () => (await api.get<AdminStatsDto>('/admin/stats')).data,
  reports: async () => (await api.get<ContentReportDto[]>('/admin/reports')).data,
  startReview: async (g: ReportGroup) => {
    await Promise.all(g.reportIds.map((id) => api.put(`/admin/reports/${id}`, { decision: ReportStatus.UnderReview, note: null })));
  },
  decide: async (g: ReportGroup, decision: 3 | 4, note: string) => {
    await Promise.all(g.reportIds.map((id) => api.put(`/admin/reports/${id}`, { decision, note })));
  },
  setStatus: async (userId: string, isSuspended: boolean, suspendDays: number | null, reason: string) => {
    await api.put(`/admin/users/${userId}/status`, { isSuspended, suspendDays, reason });
  },
};

export const adminApi = apiConfig.useMock ? mock : real;

export const useAdminStats = () => useQuery({ queryKey: ['admin', 'stats'], queryFn: adminApi.stats });
export const useReportGroups = () => useQuery({ queryKey: ['admin', 'reports'], queryFn: adminApi.reports, select: groupReports });
export const useAdminUsers = () => useQuery({ queryKey: ['admin', 'users'], queryFn: adminApi.users });
export const useAdminUser = (id: string) => useQuery({ queryKey: ['admin', 'user', id], queryFn: () => adminApi.user(id) });
export const useAudit = () => useQuery({ queryKey: ['admin', 'audit'], queryFn: adminApi.audit });
