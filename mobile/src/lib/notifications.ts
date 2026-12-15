import Constants from 'expo-constants';
import * as Device from 'expo-device';
import * as Notifications from 'expo-notifications';
import * as SecureStore from 'expo-secure-store';
import { Platform } from 'react-native';

import { api } from '@/api/client';
import { apiConfig } from '@/api/config';

const TOKEN_KEY = 'dersai.pushToken';

/** Uygulama açıkken gelen telefon bildirimi de üstte gösterilir (anlık liste SignalR ile ayrıca güncellenir). */
export function setupNotifications() {
  Notifications.setNotificationHandler({
    handleNotification: async () => ({ shouldShowBanner: true, shouldShowList: true, shouldPlaySound: false, shouldSetBadge: false }),
  });
}

/** 1.9 · Bildirim izni. Android 13+ için POST_NOTIFICATIONS izni istenir; izin verilirse cihaz sunucuya kaydedilir. */
export async function requestNotificationPermission(): Promise<boolean> {
  if (Platform.OS === 'android') {
    await Notifications.setNotificationChannelAsync('default', {
      name: 'Genel',
      importance: Notifications.AndroidImportance.DEFAULT,
      lightColor: '#C03D2B',
    });
  }
  if (!Device.isDevice && Platform.OS === 'ios') return false;
  const current = await Notifications.getPermissionsAsync();
  const granted = current.granted || (await Notifications.requestPermissionsAsync()).granted;
  if (granted) void registerDevice();
  return granted;
}

/**
 * Telefonun Expo push anahtarını POST /devices ile kaydeder; sunucu (ExpoPushSender) uygulama kapalıyken
 * bildirimleri bu anahtara gönderir. İzin yoksa, örnek veri modundaysa ya da proje henüz EAS'e bağlı değilse
 * (projectId yok) sessizce atlanır — uygulama içi bildirimler yine çalışır.
 */
export async function registerDevice(): Promise<string | null> {
  try {
    if (apiConfig.useMock || !Device.isDevice) return null;
    if (!(await Notifications.getPermissionsAsync()).granted) return null;
    const projectId = Constants.expoConfig?.extra?.eas?.projectId ?? Constants.easConfig?.projectId;
    if (!projectId) return null;
    const { data: token } = await Notifications.getExpoPushTokenAsync({ projectId });
    await api.post('/devices', { token, platform: Platform.OS === 'ios' ? 'ios' : 'android' });
    await SecureStore.setItemAsync(TOKEN_KEY, token);
    return token;
  } catch {
    return null;
  }
}

/** Çıkışta sunucuya iletilir (POST /auth/logout · deviceToken), böylece bu telefona bildirim gitmez. */
export async function takeDeviceToken(): Promise<string | null> {
  const t = await SecureStore.getItemAsync(TOKEN_KEY);
  if (t) await SecureStore.deleteItemAsync(TOKEN_KEY);
  return t;
}
