import axios, { AxiosError } from 'axios';

import { tokenStorage } from './tokenStorage';
import { apiConfig } from './config';

/** Tüm istekler /api/v1 altına gider (backend README). */
export const api = axios.create({
  baseURL: `${apiConfig.baseUrl}/api/v1`,
  timeout: apiConfig.timeoutMs,
  headers: { 'Content-Type': 'application/json' },
});

// ---------------------------------------------------------------------------
// Oturum yenileme (POST /auth/refresh). Erişim anahtarı 15 dakikada dolar.
// 1) İstekten önce: bitmesine 60 sn'den az kaldıysa önce yenilenir.
// 2) Sunucu yine de 401 dönerse bir kez yenilenip istek tekrarlanır.
// Aynı anda gelen istekler tek bir yenileme isteğini bekler. Yenileme de reddedilirse oturum kapanır.
// ---------------------------------------------------------------------------
type RefreshResponse = { accessToken: string; accessTokenExpiresAt: string; refreshToken: string; user: unknown };
type SessionHandlers = { onRefreshed?: (user: unknown) => void | Promise<void>; onExpired?: () => void | Promise<void> };

let handlers: SessionHandlers = {};
/** Auth deposu bağlanır: yenilenen kullanıcıyı kaydetmek ve oturum düşünce girişe dönmek için. */
export function setSessionHandlers(h: SessionHandlers) {
  handlers = h;
}

// Yenileme isteği ara katmanlara girmesin diye ayrı istemci.
const bare = axios.create({ baseURL: `${apiConfig.baseUrl}/api/v1`, timeout: apiConfig.timeoutMs, headers: { 'Content-Type': 'application/json' } });
let refreshing: Promise<string | null> | null = null;

export function refreshSession(): Promise<string | null> {
  refreshing ??= (async () => {
    try {
      const refreshToken = await tokenStorage.getRefreshToken();
      if (!refreshToken) throw new Error('no refresh token');
      const { data } = await bare.post<RefreshResponse>('/auth/refresh', { refreshToken });
      await tokenStorage.save(data.accessToken, data.refreshToken, data.accessTokenExpiresAt);
      await handlers.onRefreshed?.(data.user);
      return data.accessToken;
    } catch (e) {
      // Ağ hatasında oturumu kapatma; yalnızca sunucu reddederse (400/401) kapat.
      if (e instanceof AxiosError && !e.response) return null;
      await tokenStorage.clear();
      await handlers.onExpired?.();
      return null;
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}

const isAuthCall = (url?: string) => !!url && /\/auth\/(login|register|refresh|forgot-password|reset-password)/.test(url);

api.interceptors.request.use(async (config) => {
  if (isAuthCall(config.url)) return config;
  let token = await tokenStorage.getAccessToken();
  const exp = await tokenStorage.getExpiresAt();
  if (token && exp && exp - Date.now() < 60_000) token = (await refreshSession()) ?? token;
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

api.interceptors.response.use(undefined, async (error: AxiosError) => {
  const cfg = error.config as (typeof error.config & { _retried?: boolean }) | undefined;
  if (error.response?.status === 401 && cfg && !cfg._retried && !isAuthCall(cfg.url)) {
    cfg._retried = true;
    const token = await refreshSession();
    if (token) {
      cfg.headers.Authorization = `Bearer ${token}`;
      return api.request(cfg);
    }
  }
  // Ekranlar e.message gösteriyor: İngilizce "Request failed with status code 403" yerine sunucunun Türkçe mesajı.
  error.message = errorMessage(error);
  throw error;
});

/** Backend'in hata gövdesinden kullanıcıya gösterilecek Türkçe mesajı çıkarır. */
export function errorMessage(error: unknown): string {
  if (error instanceof AxiosError) {
    if (!error.response) return 'Sunucuya ulaşılamadı. İnternet bağlantını kontrol et.';
    const data = error.response.data as { message?: string; title?: string; detail?: string; errors?: Record<string, string[]> } | undefined;
    const first = data?.errors ? Object.values(data.errors).flat()[0] : undefined;
    const byStatus: Record<number, string> = {
      403: 'Bu işlem için yetkin yok.',
      404: 'Aradığın kayıt bulunamadı.',
      409: 'Bu işlem şu an yapılamıyor; kayıt zaten var ya da değişmiş.',
      413: 'Dosya çok büyük (en fazla 20 MB).',
      429: 'Çok fazla deneme yapıldı. Biraz sonra tekrar dene.',
    };
    return data?.detail ?? data?.message ?? first ?? byStatus[error.response.status] ?? (error.response.status >= 500 ? 'Sunucuda bir sorun oluştu. Biraz sonra tekrar dene.' : data?.title ?? 'Beklenmeyen bir hata oluştu.');
  }
  return 'Beklenmeyen bir hata oluştu.';
}
