import { IconBell } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { Button, Screen, Text } from '@/components/ui';
import { flags } from '@/lib/flags';
import { requestNotificationPermission } from '@/lib/notifications';
import { spacing, useTheme } from '@/theme';

/** 1.9 · Bildirim izni — kayıttan hemen sonra bir kez gösterilir. */
export default function NotificationPermissionScreen() {
  const { colors } = useTheme();
  const [loading, setLoading] = useState(false);

  const done = async () => {
    await flags.setNotificationAsked();
    // Sekmelerin üstünde açıldığı için geri dönülür; doğrudan açıldıysa ana ekrana gidilir.
    if (router.canGoBack()) router.back();
    else router.replace('/');
  };

  const allow = async () => {
    setLoading(true);
    try {
      await requestNotificationPermission();
    } finally {
      setLoading(false);
      done();
    }
  };

  return (
    <Screen scroll={false} edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <View style={styles.center}>
        <View style={[styles.bell, { backgroundColor: colors.surface, borderColor: colors.border }]}>
          <IconBell size={40} strokeWidth={1.5} color={colors.text} />
        </View>
        <Text variant="h1" align="center">
          Hiçbir şeyi kaçırma
        </Text>
        <Text tone="secondary" align="center" style={styles.body}>
          Testin hazır olduğunda, arkadaşlık isteği geldiğinde ve grubuna yeni paylaşım yapıldığında haber verelim.
        </Text>
      </View>
      <Button title="Bildirimlere izin ver" onPress={allow} loading={loading} />
      <Button title="Şimdi değil" variant="ghost" onPress={done} />
    </Screen>
  );
}

const styles = StyleSheet.create({
  content: { paddingBottom: spacing.lg, gap: spacing.sm },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: spacing.lg },
  bell: { width: 128, height: 128, borderRadius: 64, borderWidth: 1, alignItems: 'center', justifyContent: 'center', marginBottom: spacing.md },
  body: { maxWidth: 320 },
});
