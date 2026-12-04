import * as SecureStore from 'expo-secure-store';

const ACCESS = 'dersai.accessToken';
const REFRESH = 'dersai.refreshToken';
const EXPIRES = 'dersai.accessTokenExpiresAt';

/** JWT ve yenileme anahtarı cihazın güvenli deposunda (Android Keystore) tutulur. */
export const tokenStorage = {
  getAccessToken: () => SecureStore.getItemAsync(ACCESS),
  getRefreshToken: () => SecureStore.getItemAsync(REFRESH),
  /** Erişim anahtarının bitiş zamanı (ms). Bilinmiyorsa null. */
  async getExpiresAt(): Promise<number | null> {
    const v = await SecureStore.getItemAsync(EXPIRES);
    return v ? Number(v) : null;
  },
  async save(accessToken: string, refreshToken: string, expiresAt?: string) {
    await SecureStore.setItemAsync(ACCESS, accessToken);
    await SecureStore.setItemAsync(REFRESH, refreshToken);
    if (expiresAt) await SecureStore.setItemAsync(EXPIRES, String(new Date(expiresAt).getTime()));
    else await SecureStore.deleteItemAsync(EXPIRES);
  },
  async clear() {
    await SecureStore.deleteItemAsync(ACCESS);
    await SecureStore.deleteItemAsync(REFRESH);
    await SecureStore.deleteItemAsync(EXPIRES);
  },
};
