import * as SecureStore from 'expo-secure-store';
import { create } from 'zustand';

import { authApi } from '@/api/auth';
import { tokenStorage } from '@/api/tokenStorage';
import type { AuthResponse, UserDto } from '@/types/api';

type Status = 'loading' | 'signedOut' | 'signedIn';

type AuthState = {
  status: Status;
  user: UserDto | null;
  restore: () => Promise<void>;
  signIn: (email: string, password: string) => Promise<void>;
  signUp: (fullName: string, email: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
  /** Profil güncellenince (6.5) cihazdaki kullanıcı bilgisini yeniler. */
  setUser: (user: UserDto) => Promise<void>;
  /** Hesap silinince (6.4) sunucuya çıkış isteği atmadan oturumu temizler. */
  clearSession: () => Promise<void>;
};

const USER_KEY = 'dersai.user';

async function persist(res: AuthResponse) {
  await tokenStorage.save(res.accessToken, res.refreshToken);
  await SecureStore.setItemAsync(USER_KEY, JSON.stringify(res.user));
}

export const useAuthStore = create<AuthState>((set) => ({
  status: 'loading',
  user: null,

  /** 1.1 Açılış: kayıtlı anahtar varsa oturumu geri yükler. */
  async restore() {
    try {
      const [token, raw] = await Promise.all([tokenStorage.getAccessToken(), SecureStore.getItemAsync(USER_KEY)]);
      set(token && raw ? { status: 'signedIn', user: JSON.parse(raw) as UserDto } : { status: 'signedOut', user: null });
    } catch {
      set({ status: 'signedOut', user: null });
    }
  },

  async signIn(email, password) {
    const res = await authApi.login({ email: email.trim(), password });
    await persist(res);
    set({ status: 'signedIn', user: res.user });
  },

  async signUp(fullName, email, password) {
    const res = await authApi.register({ fullName: fullName.trim(), email: email.trim(), password });
    await persist(res);
    set({ status: 'signedIn', user: res.user });
  },

  async signOut() {
    const refresh = await tokenStorage.getRefreshToken();
    try {
      if (refresh) await authApi.logout(refresh);
    } catch {
      // Sunucuya ulaşılamasa da cihazdaki oturum kapatılır.
    }
    await tokenStorage.clear();
    await SecureStore.deleteItemAsync(USER_KEY);
    set({ status: 'signedOut', user: null });
  },

  async setUser(user) {
    await SecureStore.setItemAsync(USER_KEY, JSON.stringify(user));
    set({ user });
  },

  async clearSession() {
    await tokenStorage.clear();
    await SecureStore.deleteItemAsync(USER_KEY);
    set({ status: 'signedOut', user: null });
  },
}));
