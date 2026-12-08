import { Fraunces_500Medium, Fraunces_600SemiBold } from '@expo-google-fonts/fraunces';
import { Manrope_400Regular, Manrope_500Medium, Manrope_600SemiBold, Manrope_700Bold } from '@expo-google-fonts/manrope';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useFonts } from 'expo-font';
import { Stack } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import * as SystemUI from 'expo-system-ui';
import { useEffect, useState } from 'react';
import { View } from 'react-native';
import { GestureHandlerRootView } from 'react-native-gesture-handler';
import { SafeAreaProvider } from 'react-native-safe-area-context';

import { SplashView } from '@/components/brand/SplashView';
import { OfflineBanner } from '@/components/system/OfflineBanner';
import { RealtimeBridge } from '@/components/system/RealtimeBridge';
import { useSettingsStore } from '@/store/settings';
import { useAuthStore } from '@/store/auth';
import { useTheme } from '@/theme';

SplashScreen.preventAutoHideAsync();

/** Açılış ekranının en az ne kadar görüneceği (marka için kısa bir an). */
const MIN_SPLASH_MS = 900;

export default function RootLayout() {
  const { dark, colors } = useTheme();
  const status = useAuthStore((s) => s.status);
  // Yönetici girişiyle açılan oturumda yalnızca yönetim ekranları kayıtlıdır; sunucu da AdminOnly politikasıyla korur.
  const adminMode = useAuthStore((s) => s.adminMode && s.user?.role === 'Admin');
  const restore = useAuthStore((s) => s.restore);
  const [minDone, setMinDone] = useState(false);
  const [queryClient] = useState(() => new QueryClient({ defaultOptions: { queries: { retry: 1, staleTime: 30_000 } } }));
  const [fontsLoaded, fontError] = useFonts({
    Fraunces_500Medium,
    Fraunces_600SemiBold,
    Manrope_400Regular,
    Manrope_500Medium,
    Manrope_600SemiBold,
    Manrope_700Bold,
  });

  useEffect(() => {
    restore();
    void useSettingsStore.getState().load();
    const t = setTimeout(() => setMinDone(true), MIN_SPLASH_MS);
    return () => clearTimeout(t);
  }, [restore]);

  useEffect(() => {
    SystemUI.setBackgroundColorAsync(colors.background);
  }, [colors.background]);

  useEffect(() => {
    if (fontsLoaded || fontError) SplashScreen.hideAsync();
  }, [fontsLoaded, fontError]);

  if (!fontsLoaded && !fontError) return null;

  const ready = status !== 'loading' && minDone;
  const signedIn = status === 'signedIn';

  return (
    <GestureHandlerRootView style={{ flex: 1, backgroundColor: colors.background }}>
      <SafeAreaProvider>
        <QueryClientProvider client={queryClient}>
          <StatusBar style={dark ? 'light' : 'dark'} />
          {!ready ? (
            <SplashView />
          ) : (
            // Tablette ekranlar ortada, okunabilir genişlikte kalır (720 dp). Telefonda etkisi yok.
            <View style={{ flex: 1, width: '100%', maxWidth: 720, alignSelf: 'center' }}>
            <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: colors.background }, animation: 'slide_from_right' }}>
              <Stack.Protected guard={signedIn && adminMode}>
                <Stack.Screen name="yonetim/index" options={{ animation: 'fade' }} />
                <Stack.Screen name="yonetim/sikayetler" />
                <Stack.Screen name="yonetim/inceleme/[id]" />
                <Stack.Screen name="yonetim/askiya-al" />
                <Stack.Screen name="yonetim/denetim" />
                <Stack.Screen name="yonetim/kullanicilar" />
              </Stack.Protected>
              <Stack.Protected guard={signedIn && !adminMode}>
                <Stack.Screen name="(tabs)" />
                <Stack.Screen name="bildirim-izni" options={{ animation: 'fade' }} />
                <Stack.Screen name="belge/[id]" />
                <Stack.Screen name="oynatici" options={{ animation: 'slide_from_bottom' }} />
                <Stack.Screen name="ozet" />
                <Stack.Screen name="deste/[id]" />
                <Stack.Screen name="kart-duzenle" options={{ animation: 'slide_from_bottom' }} />
                <Stack.Screen name="test/[id]" />
                <Stack.Screen name="test/gecmis" />
                <Stack.Screen name="bildirimler" />
                <Stack.Screen name="kullanici-ara" />
                <Stack.Screen name="grup/[id]" />
                <Stack.Screen name="grup-katil" />
                <Stack.Screen name="sikayet" options={{ animation: 'slide_from_bottom' }} />
                <Stack.Screen name="ayarlar" />
                <Stack.Screen name="bildirim-ayarlari" />
                <Stack.Screen name="hesabi-sil" />
                <Stack.Screen name="profil-duzenle" options={{ animation: 'slide_from_bottom' }} />
                <Stack.Screen name="indirilenler" />
              </Stack.Protected>
              <Stack.Protected guard={!signedIn}>
                <Stack.Screen name="(auth)" />
              </Stack.Protected>
            </Stack>
            </View>
          )}
          {ready ? <OfflineBanner /> : null}
          <RealtimeBridge />
        </QueryClientProvider>
      </SafeAreaProvider>
    </GestureHandlerRootView>
  );
}
