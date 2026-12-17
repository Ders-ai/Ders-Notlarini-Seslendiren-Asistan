import { useInfiniteQuery, useQuery, type InfiniteData } from '@tanstack/react-query';

import { useAuthStore } from '@/store/auth';

import { api } from './client';
import { apiConfig } from './config';
import { mockSectionText } from './mockContent';

/**
 * FG-7 Sosyal: paylaşım, akış, arkadaşlar, gruplar, bildirimler + FG-8 şikâyet.
 * Tipler backend'deki SocialDtos.cs ile aynıdır; enum'lar sayı olarak gelir.
 * "?" ile işaretli alanlar ekranın ihtiyacı olan ama backend'de henüz olmayan alanlardır (mock doldurur).
 */
export const Privacy = { Private: 0, Friends: 1, Group: 2, Public: 3 } as const;
export type PrivacyLevel = (typeof Privacy)[keyof typeof Privacy];
export const ContentType = { Summary: 1, FlashcardDeck: 2, Quiz: 3 } as const;
export type SharedContentType = (typeof ContentType)[keyof typeof ContentType];
export const FriendshipStatus = { Pending: 0, Accepted: 1, Rejected: 2, Blocked: 3 } as const;
export const GroupRole = { Member: 0, Owner: 1 } as const;

export type UserSearchDto = { id: string; fullName: string; relation?: 'friend' | 'outgoing' | 'incoming' | 'none'; university?: string; mutual?: string };
export type FriendDto = { friendshipId: string; userId: string; fullName: string; status: number; isOutgoing: boolean; createdAt: string; shareCount?: number; mutualGroup?: string };
export type FriendListDto = { friends: FriendDto[]; pendingIncoming: FriendDto[]; pendingOutgoing: FriendDto[] };
export type GroupMemberDto = { userId: string; fullName: string; role: number; joinedAt: string };
export type GroupShare = { shareId: string; contentType: SharedContentType; title: string; owner: string; createdAt: string };
export type StudyGroupDetailDto = { id: string; name: string; description: string | null; inviteCode: string; ownerId: string; isOwner: boolean; members: GroupMemberDto[]; shares?: GroupShare[] };
/** Grup sohbeti (GroupsController · GET/POST groups/{id}/messages). Mesajlar eskiden yeniye gelir. */
export type GroupMessageDto = { id: string; groupId: string; sender: { id: string; displayName: string }; text: string; createdAt: string; pending?: boolean };
export type GroupMessagePageDto = { items: GroupMessageDto[]; hasMore: boolean };
export const GROUP_MESSAGE_MAX = 2000;
export type StudyGroupListItemDto = { id: string; name: string; description: string | null; memberCount: number; myRole: number; shareCount?: number };
export type FeedItemDto = {
  shareId: string;
  contentType: SharedContentType;
  contentId: string;
  title: string;
  owner: { id: string; displayName: string };
  visibility: PrivacyLevel;
  itemCount: number;
  createdAt: string;
  subject?: string;
  level?: string;
  durationMin?: number;
};
export type CursorPagedResult<T> = { items: T[]; nextCursor: string | null };
export type NotificationDto = { id: string; title: string; message: string; isRead: boolean; createdAt: string; kind?: 'friendRequest'; refId?: string };

export const GROUP_MEMBER_LIMIT = 30;
export const DAILY_REPORT_LIMIT = 5;
export const REPORT_REASONS = ['Uygunsuz içerik', 'Telif hakkı ihlali', 'Yanlış bilgi', 'Spam', 'Diğer'] as const;
export type FeedFilter = 'all' | 'friends' | 'groups' | 'public';

export const contentLabel = (t: SharedContentType) => (t === 1 ? 'Sesli özet' : t === 2 ? 'Bilgi kartı destesi' : 'Test');
export const initials = (name: string) =>
  name
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0]!.toLocaleUpperCase('tr-TR'))
    .join('');

// ------------------------------------------------------------------ örnek veri
const uid = () => Math.random().toString(36).slice(2, 10);
const wait = (ms = 400) => new Promise((r) => setTimeout(r, ms));
const minsAgo = (m: number) => new Date(Date.now() - m * 60_000).toISOString();
const ME = 'me';

const people = {
  yunus: { id: 'u-yunus', name: 'Yunus Dik' },
  kerim: { id: 'u-kerim', name: 'Abdulkerim Yılmaz' },
  zeynep: { id: 'u-zeynep', name: 'Zeynep Aydın' },
  elif: { id: 'u-elif', name: 'Elif Kaya' },
  emre: { id: 'u-emre', name: 'Yunus Emre Kılıç' },
  arslan: { id: 'u-arslan', name: 'Yunus Arslan' },
};

let friends: FriendDto[] = [
  { friendshipId: 'f1', userId: people.yunus.id, fullName: people.yunus.name, status: 1, isOutgoing: false, createdAt: minsAgo(60 * 24 * 30), shareCount: 8 },
  { friendshipId: 'f2', userId: people.kerim.id, fullName: people.kerim.name, status: 1, isOutgoing: true, createdAt: minsAgo(60 * 24 * 20), shareCount: 5 },
  { friendshipId: 'f3', userId: people.zeynep.id, fullName: people.zeynep.name, status: 1, isOutgoing: false, createdAt: minsAgo(60 * 24 * 10), shareCount: 2 },
  { friendshipId: 'f4', userId: people.elif.id, fullName: people.elif.name, status: 0, isOutgoing: false, createdAt: minsAgo(5), mutualGroup: 'BM 2. Sınıf' },
  { friendshipId: 'f5', userId: people.emre.id, fullName: people.emre.name, status: 0, isOutgoing: true, createdAt: minsAgo(60 * 3) },
];

const code = () => Array.from({ length: 8 }, () => 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'[Math.floor(Math.random() * 32)]).join('');
const member = (u: { id: string; name: string }, role = 0): GroupMemberDto => ({ userId: u.id, fullName: u.name, role, joinedAt: minsAgo(60 * 24 * 7) });
const extra = (n: number) => Array.from({ length: n }, (_, i) => ({ userId: `x${i}`, fullName: `Üye ${i + 1}`, role: 0, joinedAt: minsAgo(60 * 24) }));

const groupMessages: Record<string, GroupMessageDto[]> = {
  'g-vy': [
    { id: 'gm1', groupId: 'g-vy', sender: { id: people.yunus.id, displayName: people.yunus.name }, text: 'Yarın 3. bölümü birlikte dinleyelim mi?', createdAt: minsAgo(180) },
    { id: 'gm2', groupId: 'g-vy', sender: { id: people.kerim.id, displayName: people.kerim.name }, text: 'Olur, ben İkili Arama Ağaçları destesini paylaştım, önce onu çalışalım.', createdAt: minsAgo(150) },
    { id: 'gm3', groupId: 'g-vy', sender: { id: ME, displayName: 'Dilara Ertuğrul' }, text: 'Tamamdır, akşam testi de çözerim 👍', createdAt: minsAgo(30) },
  ],
};

const groups: StudyGroupDetailDto[] = [
  {
    id: 'g-vy',
    name: 'VY Çalışma Grubu',
    description: 'Veri Yapıları dersi',
    inviteCode: 'K7Q2M9XA',
    ownerId: ME,
    isOwner: true,
    members: [member({ id: ME, name: 'Dilara Ertuğrul' }, 1), member(people.yunus), member(people.kerim), member(people.elif), ...extra(8)],
    shares: [
      { shareId: 's-g1', contentType: 2, title: 'İkili Arama Ağaçları', owner: 'Dilara E.', createdAt: minsAgo(90) },
      { shareId: 's-g2', contentType: 3, title: 'Veri Yapıları – Hafta 5', owner: 'Yunus D.', createdAt: minsAgo(60 * 26) },
    ],
  },
  {
    id: 'g-bm',
    name: 'BM 2. Sınıf',
    description: null,
    inviteCode: 'BM2S4N1F',
    ownerId: people.kerim.id,
    isOwner: false,
    members: [member(people.kerim, 1), member({ id: ME, name: 'Dilara Ertuğrul' }), member(people.elif), ...extra(25)],
    shares: [{ shareId: 's-g3', contentType: 1, title: 'Süreç Senkronizasyonu', owner: 'Abdulkerim Y.', createdAt: minsAgo(60 * 20) }],
  },
  {
    id: 'g-alg',
    name: 'Algoritma Vize Hazırlık',
    description: null,
    inviteCode: 'ALG5V1ZE',
    ownerId: people.zeynep.id,
    isOwner: false,
    members: [member(people.zeynep, 1), member({ id: ME, name: 'Dilara Ertuğrul' }), ...extra(3)],
    shares: [],
  },
];
const groupShareCount: Record<string, number> = { 'g-vy': 9, 'g-bm': 21, 'g-alg': 3 };

const feed: (FeedItemDto & { scope: Exclude<FeedFilter, 'all'> })[] = [
  { shareId: 's1', contentType: 2, contentId: 'c1', title: 'Normalizasyon – 3. Bölüm', owner: { id: people.yunus.id, displayName: people.yunus.name }, visibility: 1, itemCount: 14, createdAt: minsAgo(120), subject: 'Veritabanı', scope: 'friends' },
  { shareId: 's2', contentType: 1, contentId: 'c2', title: 'Süreç Senkronizasyonu', owner: { id: people.kerim.id, displayName: people.kerim.name }, visibility: 2, itemCount: 0, createdAt: minsAgo(60 * 20), subject: 'İşletim Sistemleri', level: 'orta', durationMin: 3, scope: 'groups' },
  { shareId: 's3', contentType: 3, contentId: 'c3', title: 'Veri Yapıları – Hafta 5', owner: { id: people.yunus.id, displayName: people.yunus.name }, visibility: 2, itemCount: 10, createdAt: minsAgo(60 * 26), subject: 'Veri Yapıları', scope: 'groups' },
  { shareId: 's4', contentType: 2, contentId: 'c4', title: 'Sıralama Algoritmaları', owner: { id: 'u-p1', displayName: 'Mert Can' }, visibility: 3, itemCount: 18, createdAt: minsAgo(60 * 30), subject: 'Algoritmalar', scope: 'public' },
  { shareId: 's5', contentType: 1, contentId: 'c5', title: 'TCP/IP Katmanları', owner: { id: people.zeynep.id, displayName: people.zeynep.name }, visibility: 1, itemCount: 0, createdAt: minsAgo(60 * 50), subject: 'Bilgisayar Ağları', level: 'kısa', durationMin: 2, scope: 'friends' },
  { shareId: 's6', contentType: 3, contentId: 'c6', title: 'Olasılık – Koşullu Olasılık', owner: { id: 'u-p2', displayName: 'Ayşe Demir' }, visibility: 3, itemCount: 10, createdAt: minsAgo(60 * 72), subject: 'Olasılık', scope: 'public' },
];

let notifications: NotificationDto[] = [
  { id: 'n1', title: 'Arkadaşlık isteği', message: 'Elif Kaya sana arkadaşlık isteği gönderdi.', isRead: false, createdAt: minsAgo(5), kind: 'friendRequest', refId: 'f4' },
  { id: 'n2', title: 'Test hazır', message: 'Testin hazır: Veri Yapıları – Hafta 5', isRead: false, createdAt: minsAgo(60) },
  { id: 'n3', title: 'Grup', message: "VY Çalışma Grubu'na yeni deste paylaşıldı.", isRead: false, createdAt: minsAgo(180) },
  { id: 'n4', title: 'Arkadaşlık', message: 'Abdulkerim Yılmaz isteğini kabul etti.', isRead: true, createdAt: minsAgo(60 * 26) },
  { id: 'n5', title: 'Şikâyet', message: 'Şikâyetin incelendi: içerik kaldırıldı.', isRead: true, createdAt: minsAgo(60 * 50) },
];
let reportsToday = 0;
const reported = new Set<string>();

const mock = {
  // --- Akış (GET /feed?cursor=&pageSize=)
  async feed(filter: FeedFilter, cursor: string | null): Promise<CursorPagedResult<FeedItemDto>> {
    await wait();
    const list = feed.filter((f) => (filter === 'all' || f.scope === filter) && !reported.has(f.shareId));
    const start = cursor ? Number(cursor) : 0;
    const items = list.slice(start, start + 4);
    return { items, nextCursor: start + 4 < list.length ? String(start + 4) : null };
  },
  async copy(shareId: string) {
    await wait(600);
    const f = feed.find((x) => x.shareId === shareId);
    return { newContentId: uid(), contentType: f?.contentType ?? 2, message: 'Kitaplığına eklendi.' };
  },
  // --- Paylaşım (POST /shares)
  async share(contentType: SharedContentType, contentId: string, privacy: PrivacyLevel, groupId?: string) {
    await wait(500);
    if (privacy === Privacy.Group && !groupId) throw new Error('Paylaşmak için bir grup seç.');
    return { shareId: uid(), contentType, contentId, privacy, groupId };
  },
  // --- Şikâyet (POST /reports)
  async report(shareId: string, reason: string) {
    await wait(500);
    if (reportsToday >= DAILY_REPORT_LIMIT) throw new Error('Bugün en fazla 5 içerik şikâyet edebilirsin.');
    reportsToday++;
    reported.add(shareId);
    return { reason };
  },
  // --- Arkadaşlar
  async friends(): Promise<FriendListDto> {
    await wait();
    return {
      friends: friends.filter((f) => f.status === 1),
      pendingIncoming: friends.filter((f) => f.status === 0 && !f.isOutgoing),
      pendingOutgoing: friends.filter((f) => f.status === 0 && f.isOutgoing),
    };
  },
  async search(q: string): Promise<UserSearchDto[]> {
    await wait(300);
    const t = q.trim().toLocaleLowerCase('tr-TR');
    if (t.length < 2) return [];
    const rel = (id: string): UserSearchDto['relation'] => {
      const f = friends.find((x) => x.userId === id);
      return !f ? 'none' : f.status === 1 ? 'friend' : f.isOutgoing ? 'outgoing' : 'incoming';
    };
    const extraInfo: Record<string, Pick<UserSearchDto, 'university' | 'mutual'>> = {
      [people.yunus.id]: { university: 'Fırat Üniversitesi' },
      [people.emre.id]: { mutual: '2 ortak arkadaş' },
      [people.arslan.id]: { mutual: 'Ortak grup yok' },
    };
    return Object.values(people)
      .filter((p) => p.name.toLocaleLowerCase('tr-TR').includes(t))
      .map((p) => ({ id: p.id, fullName: p.name, relation: rel(p.id), ...extraInfo[p.id] }));
  },
  async sendRequest(userId: string) {
    await wait();
    const p = Object.values(people).find((x) => x.id === userId)!;
    friends.push({ friendshipId: uid(), userId, fullName: p.name, status: 0, isOutgoing: true, createdAt: new Date().toISOString() });
  },
  async respond(friendshipId: string, accept: boolean) {
    await wait();
    friends = friends.map((f) => (f.friendshipId === friendshipId ? { ...f, status: accept ? 1 : 2, shareCount: 0 } : f));
    notifications = notifications.filter((n) => n.refId !== friendshipId);
  },
  async removeFriend(userId: string, block = false) {
    await wait();
    friends = block ? friends.map((f) => (f.userId === userId ? { ...f, status: 3 } : f)) : friends.filter((f) => f.userId !== userId);
  },
  // --- Gruplar
  async groups(): Promise<StudyGroupListItemDto[]> {
    await wait();
    return groups.map((g) => ({ id: g.id, name: g.name, description: g.description, memberCount: g.members.length, myRole: g.isOwner ? 1 : 0, shareCount: groupShareCount[g.id] ?? g.shares?.length ?? 0 }));
  },
  async group(id: string): Promise<StudyGroupDetailDto> {
    await wait(300);
    const g = groups.find((x) => x.id === id);
    if (!g) throw new Error('Grup bulunamadı.');
    return g;
  },
  async createGroup(name: string, description?: string) {
    await wait(500);
    const g: StudyGroupDetailDto = { id: uid(), name: name.trim(), description: description ?? null, inviteCode: code(), ownerId: ME, isOwner: true, members: [member({ id: ME, name: 'Dilara Ertuğrul' }, 1)], shares: [] };
    groups.unshift(g);
    return g;
  },
  async join(inviteCode: string) {
    await wait(600);
    const g = groups.find((x) => x.inviteCode === inviteCode.toUpperCase());
    if (g) return g;
    if (inviteCode.toUpperCase() !== 'DERSAI26') throw new Error('Bu kodla bir grup bulunamadı. Kodu kontrol et.');
    const ng: StudyGroupDetailDto = { id: uid(), name: 'Ders-AI Ekibi', description: null, inviteCode: 'DERSAI26', ownerId: people.kerim.id, isOwner: false, members: [member(people.kerim, 1), member(people.yunus), member({ id: ME, name: 'Dilara Ertuğrul' })], shares: [] };
    groups.push(ng);
    return ng;
  },
  // --- Grup sohbeti ve paylaşımları
  async groupMessages(groupId: string, before?: string | null): Promise<GroupMessagePageDto> {
    await wait(250);
    const all = (groupMessages[groupId] ??= []);
    const older = before ? all.filter((m) => m.createdAt < before) : all;
    const page = older.slice(-30);
    return { items: page, hasMore: older.length > page.length };
  },
  async sendGroupMessage(groupId: string, text: string): Promise<GroupMessageDto> {
    await wait(300);
    const t = text.trim();
    if (!t) throw new Error('Mesaj boş olamaz.');
    const m = { id: uid(), groupId, sender: { id: ME, displayName: 'Dilara Ertuğrul' }, text: t, createdAt: new Date().toISOString() };
    (groupMessages[groupId] ??= []).push(m);
    return m;
  },
  async deleteGroupMessage(groupId: string, messageId: string) {
    await wait(200);
    groupMessages[groupId] = (groupMessages[groupId] ?? []).filter((m) => m.id !== messageId);
  },
  async groupShares(groupId: string): Promise<FeedItemDto[]> {
    await wait(250);
    const g = groups.find((x) => x.id === groupId);
    return (g?.shares ?? []).map((sh) => ({ shareId: sh.shareId, contentType: sh.contentType, contentId: sh.shareId, title: sh.title, owner: { id: sh.owner, displayName: sh.owner }, visibility: Privacy.Group, itemCount: 0, createdAt: sh.createdAt }));
  },
  async regenerateCode(id: string) {
    await wait(400);
    const g = groups.find((x) => x.id === id)!;
    g.inviteCode = code();
    return g.inviteCode;
  },
  async leave(id: string) {
    await wait(400);
    const i = groups.findIndex((x) => x.id === id);
    if (i >= 0) groups.splice(i, 1);
  },
  /** Grubu siler (yalnızca sahibi). Gruba yapılan paylaşımlar "Özel" olur. */
  async deleteGroup(id: string) {
    await wait(400);
    const i = groups.findIndex((x) => x.id === id);
    if (i >= 0) groups.splice(i, 1);
  },
  // --- Bildirimler
  async notifications(): Promise<NotificationDto[]> {
    await wait(300);
    return notifications;
  },
  /** Yalnızca örnek veri: başka bir ekranın ürettiği bildirimi listeye ekler. */
  async pushMock(message: string) {
    notifications = [{ id: uid(), title: 'Bildirim', message, isRead: false, createdAt: new Date().toISOString() }, ...notifications];
  },
  async markAllRead() {
    await wait(200);
    notifications = notifications.map((n) => ({ ...n, isRead: true }));
  },
};

// ------------------------------------------------------------------ gerçek API
// Backend'de karşılığı olmayanlar: grup listesi (GET /groups yok, kimlikler cihazda tutulur) ve
// akış filtresi (feed tek liste döner, filtre istemcide visibility ile yapılır).
const real = {
  ...mock,
  async feed(filter: FeedFilter, cursor: string | null) {
    const { data } = await api.get<CursorPagedResult<FeedItemDto>>('/feed', { params: { cursor: cursor ?? undefined, pageSize: 20 } });
    const want = { all: null, friends: Privacy.Friends, groups: Privacy.Group, public: Privacy.Public }[filter];
    return want == null ? data : { ...data, items: data.items.filter((i) => i.visibility === want) };
  },
  copy: async (shareId: string) => (await api.post<{ newContentId: string; contentType: number; message: string }>(`/shares/${shareId}/copy`)).data,
  share: async (contentType: SharedContentType, contentId: string, privacy: PrivacyLevel, groupId?: string) =>
    (await api.post('/shares', { contentType, contentId, privacy, groupId: groupId ?? null })).data,
  report: async (shareId: string, reason: string) => (await api.post('/reports', { sharedContentId: shareId, reason })).data,
  friends: async () => (await api.get<FriendListDto>('/friends')).data,
  search: async (q: string) => (q.trim().length < 2 ? [] : (await api.get<UserSearchDto[]>('/users/search', { params: { q } })).data),
  sendRequest: async (userId: string) => void (await api.post('/friends/requests', { addresseeId: userId })),
  respond: async (friendshipId: string, accept: boolean) => void (await api.put(`/friends/requests/${friendshipId}`, { accept })),
  removeFriend: async (userId: string, block = false) => void (await api.delete(`/friends/${userId}`, { params: { block } })),
  group: async (id: string) => (await api.get<StudyGroupDetailDto>(`/groups/${id}`)).data,
  createGroup: async (name: string, description?: string) => {
    const g = (await api.post<StudyGroupDetailDto>('/groups', { name, description })).data;
    return g;
  },
  join: async (inviteCode: string) => {
    const g = (await api.post<StudyGroupDetailDto>('/groups/join', { inviteCode: inviteCode.toUpperCase() })).data;
    return g;
  },
  /** "Gruplarım" (GET /groups): kullanıcının kurduğu ve katıldığı gruplar. */
  groups: async () => (await api.get<StudyGroupListItemDto[]>('/groups')).data,
  groupMessages: async (groupId: string, before?: string | null) =>
    (await api.get<GroupMessagePageDto>(`/groups/${groupId}/messages`, { params: { before: before ?? undefined, limit: 30 } })).data,
  sendGroupMessage: async (groupId: string, text: string) => (await api.post<GroupMessageDto>(`/groups/${groupId}/messages`, { text })).data,
  deleteGroupMessage: async (groupId: string, messageId: string) => void (await api.delete(`/groups/${groupId}/messages/${messageId}`)),
  groupShares: async (groupId: string) => (await api.get<FeedItemDto[]>(`/groups/${groupId}/shares`)).data,
  regenerateCode: async (id: string) => (await api.post<StudyGroupDetailDto>(`/groups/${id}/invite-code`)).data.inviteCode,
  async leave(id: string) {
    const me = useAuthStore.getState().user?.id;
    if (!me) throw new Error('Oturum bulunamadı.');
    await api.delete(`/groups/${id}/members/${me}`);
  },
  async deleteGroup(id: string) {
    await api.delete(`/groups/${id}`);
  },
  notifications: async () => (await api.get<NotificationDto[]>('/notifications')).data,
  markAllRead: async () => void (await api.put('/notifications/read')),
};

export const socialApi = apiConfig.useMock ? mock : real;

/**
 * Akıştaki "Dinle" düğmesinin okuyacağı metin. Gerçek modda paylaşılan içeriğin kendisi alınır:
 * özette özet metni, destede kartların ön ve arka yüzü, testte sorular ve şıkları.
 */
export async function feedItemSpeechText(item: FeedItemDto): Promise<string> {
  if (apiConfig.useMock) return `${item.title}. ${mockSectionText(item.title)}`;
  if (item.contentType === ContentType.Summary) {
    const { data } = await api.get<{ content: string }>(`/summaries/${item.contentId}`);
    return `${item.title}. ${data.content}`;
  }
  if (item.contentType === ContentType.FlashcardDeck) {
    const { data } = await api.get<{ cards: { front: string; back: string; orderIndex: number }[] }>(`/flashcard-decks/${item.contentId}`);
    const cards = [...data.cards].sort((a, b) => a.orderIndex - b.orderIndex);
    return [item.title, ...cards.map((c) => `${c.front}. ${c.back}`)].join('. ');
  }
  const { data } = await api.get<{ questions: { questionText: string; options: string[]; orderIndex: number }[] }>(`/quizzes/${item.contentId}`);
  const questions = [...data.questions].sort((a, b) => a.orderIndex - b.orderIndex);
  return [item.title, ...questions.map((q, i) => `Soru ${i + 1}. ${q.questionText} ${q.options.map((o, k) => `${'ABCD'[k]}, ${o}`).join('. ')}`)].join('. ');
}

// ------------------------------------------------------------------ hook'lar
export const useFeed = (filter: FeedFilter) =>
  useInfiniteQuery({
    queryKey: ['feed', filter],
    queryFn: ({ pageParam }) => socialApi.feed(filter, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  });
export const useFriends = () => useQuery({ queryKey: ['friends'], queryFn: socialApi.friends });
export const useUserSearch = (q: string) => useQuery({ queryKey: ['userSearch', q], queryFn: () => socialApi.search(q), enabled: q.trim().length >= 2 });
export const useGroups = () => useQuery({ queryKey: ['groups'], queryFn: socialApi.groups });
export const useGroup = (id: string) => useQuery({ queryKey: ['group', id], queryFn: () => socialApi.group(id) });
export const useGroupShares = (id: string) => useQuery({ queryKey: ['groupShares', id], queryFn: () => socialApi.groupShares(id) });

/**
 * Grup sohbeti. Her sayfa eskiden yeniye sıralıdır; ilk sayfa en yeni mesajlardır, sonraki sayfalar daha eskidir.
 * Yeni mesajlar SignalR "groupMessage" olayıyla ilk sayfaya eklenir; bağlantı yoksa 15 sn'de bir yenilenir.
 */
export const groupMessagesKey = (groupId: string) => ['groupMessages', groupId] as const;
export type GroupMessagesData = InfiniteData<GroupMessagePageDto, string | null>;
export const useGroupMessages = (groupId: string) =>
  useInfiniteQuery({
    queryKey: groupMessagesKey(groupId),
    queryFn: ({ pageParam }) => socialApi.groupMessages(groupId, pageParam),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => (last.hasMore && last.items[0] ? last.items[0].createdAt : undefined),
    refetchInterval: 15_000,
  });

/** Mesajı önbelleğe ekler (tekrarı ve aynı mesajın bekleyen kopyasını önler). */
export function addGroupMessage(data: GroupMessagesData | undefined, m: GroupMessageDto, replaceId?: string): GroupMessagesData | undefined {
  if (!data) return data;
  const [first, ...rest] = data.pages;
  if (!first) return data;
  const exists = data.pages.some((p) => p.items.some((x) => x.id === m.id));
  const items = first.items.filter((x) => x.id !== replaceId && x.id !== m.id);
  if (exists && !replaceId) return data;
  return { ...data, pages: [{ ...first, items: [...items, m].sort((a, b) => a.createdAt.localeCompare(b.createdAt)) }, ...rest] };
}

export function removeGroupMessage(data: GroupMessagesData | undefined, messageId: string): GroupMessagesData | undefined {
  if (!data) return data;
  return { ...data, pages: data.pages.map((p) => ({ ...p, items: p.items.filter((x) => x.id !== messageId) })) };
}
export const useNotifications = () => useQuery({ queryKey: ['notifications'], queryFn: socialApi.notifications, refetchInterval: 60_000 });
export const useUnreadCount = () => {
  const n = useNotifications();
  return (n.data ?? []).filter((x) => !x.isRead).length;
};
