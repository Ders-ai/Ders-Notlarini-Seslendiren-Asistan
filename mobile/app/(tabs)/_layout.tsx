import { router } from 'expo-router';
import { Tabs } from 'expo-router/js-tabs';
import { useEffect } from 'react';

import { IslandTabBar } from '@/components/navigation/IslandTabBar';
import { flags } from '@/lib/flags';

export default function TabsLayout() {
  // 1.9 · Bildirim izni bu cihazda henüz sorulmadıysa (ör. kayıttan hemen sonra) bir kez gösterilir.
  // Yönlendirme sekmeler yüklendikten sonra yapılır; kayıt ekranından doğrudan gitmek, giriş sonrası
  // ekranlar henüz kaydedilmeden yönlendirmeye çalıştığı için hata veriyordu.
  useEffect(() => {
    let alive = true;
    flags.notificationAsked().then((asked) => {
      if (alive && !asked) router.push('/bildirim-izni');
    });
    return () => {
      alive = false;
    };
  }, []);

  return (
    <Tabs screenOptions={{ headerShown: false }} tabBar={(props) => <IslandTabBar {...props} />}>
      <Tabs.Screen name="index" options={{ title: 'Bugün' }} />
      <Tabs.Screen name="kitaplik" options={{ title: 'Kitaplık' }} />
      <Tabs.Screen name="akis" options={{ title: 'Akış' }} />
      <Tabs.Screen name="arkadaslar" options={{ title: 'Arkadaşlar' }} />
      <Tabs.Screen name="profil" options={{ title: 'Profil' }} />
    </Tabs>
  );
}
