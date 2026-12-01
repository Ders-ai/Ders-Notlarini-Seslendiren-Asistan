import { router, Stack } from 'expo-router';
import { useEffect, useState } from 'react';

import { flags } from '@/lib/flags';
import { useTheme } from '@/theme';

/** Oturum açılmamışken görünen ekranlar. Tanıtım (1.2) yalnızca ilk açılışta gösterilir. */
export default function AuthLayout() {
  const { colors } = useTheme();
  const [seen, setSeen] = useState<boolean | null>(null);

  useEffect(() => {
    flags.onboardingSeen().then(setSeen).catch(() => setSeen(true));
  }, []);

  // İlk açılışta giriş yerine tanıtıma yönlendir.
  useEffect(() => {
    if (seen === false) router.replace('/tanitim');
  }, [seen]);

  if (seen === null) return null;

  return (
    <Stack
      screenOptions={{ headerShown: false, contentStyle: { backgroundColor: colors.background }, animation: 'slide_from_right' }}
    >
      <Stack.Screen name="giris" />
      <Stack.Screen name="tanitim" options={{ animation: 'fade' }} />
      <Stack.Screen name="kayit" />
      <Stack.Screen name="yonetici-giris" />
      <Stack.Screen name="sifre-sifirla/index" />
      <Stack.Screen name="sifre-sifirla/kod" />
      <Stack.Screen name="sifre-sifirla/yeni" />
    </Stack>
  );
}
