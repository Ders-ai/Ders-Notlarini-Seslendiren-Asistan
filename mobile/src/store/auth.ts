import * as SecureStore from 'expo-secure-store';
import { create } from 'zustand';
import { Alert } from 'react-native';

import { ApiError, authApi } from '@/api/auth';
import { api, setSessionHandlers } from '@/api/client';
import { apiConfig } from '@/api/config';
import { tokenStorage } from '@/api/tokenStorage';
import { takeDeviceToken } from '@/lib/notifications';
import type { AuthResponse, UserDto } from '@/types/api';

type Status = 'loading' | 'signedOut' | 'signedIn';

type AuthState = {
  status: Status;
  user: UserDto | null;
  /** Yönetici girişiyle açılan oturum: uygulama yalnızca Yönetim Paneli olarak çalışır (Bölüm 7). */
  adminMode: boolean;
  restore: () => Promise<void>;
  signIn: (email: string, password: string) => Promise<void>;
  /** Ayrı yönetici girişi: rolü Admin olmayan hesap reddedilir ve oturum açılmaz. */
  signInAdmin: (email: string, password: string) => Promise<void>;
  signUp: (fullName: string, email: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
  /** Profil güncellenince (6.5) cihazdaki kullanıcı bilgisini yeniler. */
  setUser: (user: UserDto) => Promise<void>;
  /** Hesap silinince (6.4) sunucuya çıkış isteği atmadan oturumu temizler. */
  clearSession: () => Promise<void>;
};

const USER_KEY = 'dersai.user';
const ADMIN_KEY = 'dersai.adminMode';

async function persist(res: AuthResponse) {
  await tokenStorage.save(res.accessToken, res.refreshToken, res.accessTokenExpiresAt);
  await SecureStore.setItemAsync(USER_KEY, JSON.stringify(res.user));
}

/**
 * Kayıtlı oturumun sunucuda hâlâ geçerli olduğunu doğrular (GET users/me). Hesap silinmiş ya da veritabanı
 * sıfırlanmışsa (404) oturum kapatılıp giriş ekranına dönülür; anahtar geçersizse (401) yenileme denenir,
 * o da olmazsa oturum zaten kapanır. İnternet yoksa oturum korunur (çevrimdışı dinleme için).
 */
async function verifySession() {
  if (apiConfig.useMock) return;
  try {
    const { data } = await api.get<UserDto>('/users/me');
    await useAuthStore.getState().setUser(data);
  } catch (e) {
    const status = (e as { response?: { status?: number } }).response?.status;
    if (status === 404 && useAuthStore.getState().status === 'signedIn') await useAuthStore.getState().clearSession();
  }
}

export const useAuthStore = create<AuthState>((set) => ({
  status: 'loading',
  user: null,
  adminMode: false,

  /** 1.1 Açılış: kayıtlı anahtar varsa oturumu geri yükler. */
  async restore() {
    try {
      const [token, raw, admin] = await Promise.all([tokenStorage.getAccessToken(), SecureStore.getItemAsync(USER_KEY), SecureStore.getItemAsync(ADMIN_KEY)]);
      const user = raw ? (JSON.parse(raw) as UserDto) : null;
      set(token && user ? { status: 'signedIn', user, adminMode: admin === '1' && user.role === 'Admin' } : { status: 'signedOut', user: null, adminMode: false });
      if (token && user) void verifySession();
    } catch {
      set({ status: 'signedOut', user: null });
    }
  },

  async signIn(email, password) {
    const res = await authApi.login({ email: email.trim(), password });
    await persist(res);
    await SecureStore.deleteItemAsync(ADMIN_KEY);
    set({ status: 'signedIn', user: res.user, adminMode: false });
  },

  async signInAdmin(email, password) {
    const res = await authApi.login({ email: email.trim(), password });
    if (res.user.role !== 'Admin') {
      try {
        await authApi.logout(res.refreshToken);
      } catch {
        // Oturum zaten cihaza kaydedilmedi.
      }
      throw new ApiError('Bu hesabın yönetici yetkisi yok.', 'invalid');
    }
    await persist(res);
    await SecureStore.setItemAsync(ADMIN_KEY, '1');
    set({ status: 'signedIn', user: res.user, adminMode: true });
  },

  async signUp(fullName, email, password) {
    const res = await authApi.register({ fullName: fullName.trim(), email: email.trim(), password });
    await persist(res);
    set({ status: 'signedIn', user: res.user, adminMode: false });
  },

  async signOut() {
    const refresh = await tokenStorage.getRefreshToken();
    const device = await takeDeviceToken();
    try {
      if (refresh) await authApi.logout(refresh, device);
    } catch {
      // Sunucuya ulaşılamasa da cihazdaki oturum kapatılır.
    }
    await tokenStorage.clear();
    await SecureStore.deleteItemAsync(USER_KEY);
    await SecureStore.deleteItemAsync(ADMIN_KEY);
    set({ status: 'signedOut', user: null, adminMode: false });
  },

  async setUser(user) {
    await SecureStore.setItemAsync(USER_KEY, JSON.stringify(user));
    set({ user });
  },

  async clearSession() {
    await tokenStorage.clear();
    await SecureStore.deleteItemAsync(USER_KEY);
    await SecureStore.deleteItemAsync(ADMIN_KEY);
    set({ status: 'signedOut', user: null, adminMode: false });
  },
}));

// Arka planda oturum yenilenince kullanıcı bilgisi güncellenir; yenileme reddedilirse girişe dönülür.
setSessionHandlers({
  onRefreshed: async (user) => {
    if (user) await useAuthStore.getState().setUser(user as UserDto);
  },
  onExpired: async () => {
    if (useAuthStore.getState().status !== 'signedIn') return;
    await useAuthStore.getState().clearSession();
    Alert.alert('Oturumun sona erdi', 'Güvenliğin için yeniden giriş yapman gerekiyor.');
  },
});
