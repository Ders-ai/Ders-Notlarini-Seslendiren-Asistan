import * as SecureStore from 'expo-secure-store';

/** Cihazda tutulan küçük bayraklar (tanıtım görüldü mü, bildirim izni soruldu mu). */
const get = async (key: string) => (await SecureStore.getItemAsync(`dersai.${key}`)) === '1';
const set = (key: string) => SecureStore.setItemAsync(`dersai.${key}`, '1');

export const flags = {
  onboardingSeen: () => get('onboardingSeen'),
  setOnboardingSeen: () => set('onboardingSeen'),
  notificationAsked: () => get('notificationAsked'),
  setNotificationAsked: () => set('notificationAsked'),
};
