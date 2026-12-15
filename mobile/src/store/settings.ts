import * as SecureStore from 'expo-secure-store';
import { create } from 'zustand';

export type ThemeMode = 'system' | 'light' | 'dark';
export type NotificationPrefs = {
  friendRequests: boolean;
  groupShares: boolean;
  quizReady: boolean;
  reviewReminder: boolean;
  reportResults: boolean;
};

/** Yazı boyutu adımları (6.2). Sistem yazı boyutunun üstüne çarpan olarak uygulanır. */
export const FONT_SCALES = [0.9, 1, 1.15, 1.3] as const;

type Persisted = {
  themeMode: ThemeMode;
  fontScale: number;
  defaultPrivacy: number;
  wifiOnly: boolean;
  notifications: NotificationPrefs;
};

type SettingsState = Persisted & {
  loaded: boolean;
  load: () => Promise<void>;
  setThemeMode: (mode: ThemeMode) => void;
  setFontScale: (v: number) => void;
  setDefaultPrivacy: (v: number) => void;
  setWifiOnly: (v: boolean) => void;
  setNotification: (key: keyof NotificationPrefs, v: boolean) => void;
  setNotifications: (prefs: NotificationPrefs) => void;
};

const KEY = 'dersai.settings';
const defaults: Persisted = {
  themeMode: 'system',
  fontScale: 1,
  defaultPrivacy: 1,
  wifiOnly: true,
  notifications: { friendRequests: true, groupShares: false, quizReady: true, reviewReminder: true, reportResults: true },
};

/** Cihaza özel tercihler. SecureStore'da saklanır, uygulama açılınca yüklenir. */
export const useSettingsStore = create<SettingsState>((set, get) => {
  const save = (patch: Partial<Persisted>) => {
    set(patch);
    const { themeMode, fontScale, defaultPrivacy, wifiOnly, notifications } = get();
    void SecureStore.setItemAsync(KEY, JSON.stringify({ themeMode, fontScale, defaultPrivacy, wifiOnly, notifications }));
  };
  return {
    ...defaults,
    loaded: false,
    async load() {
      try {
        const raw = await SecureStore.getItemAsync(KEY);
        const p = raw ? (JSON.parse(raw) as Partial<Persisted>) : {};
        set({ ...defaults, ...p, notifications: { ...defaults.notifications, ...p.notifications }, loaded: true });
      } catch {
        set({ loaded: true });
      }
    },
    setThemeMode: (themeMode) => save({ themeMode }),
    setFontScale: (fontScale) => save({ fontScale }),
    setDefaultPrivacy: (defaultPrivacy) => save({ defaultPrivacy }),
    setWifiOnly: (wifiOnly) => save({ wifiOnly }),
    setNotification: (key, v) => save({ notifications: { ...get().notifications, [key]: v } }),
    setNotifications: (prefs) => save({ notifications: prefs }),
  };
});
