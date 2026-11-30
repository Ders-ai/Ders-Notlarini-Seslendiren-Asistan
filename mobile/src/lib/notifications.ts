import * as Device from 'expo-device';
import * as Notifications from 'expo-notifications';
import { Platform } from 'react-native';

/**
 * 1.9 · Bildirim izni. Android 13+ için POST_NOTIFICATIONS izni istenir.
 * Cihaz anahtarının backend'e kaydı (POST /devices, 7. hafta) push altyapısı bağlanınca eklenecek.
 */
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
  if (current.granted) return true;
  const res = await Notifications.requestPermissionsAsync();
  return res.granted;
}
