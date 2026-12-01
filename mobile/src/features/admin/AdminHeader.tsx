import { IconChevronLeft, IconLogout } from '@tabler/icons-react-native';
import { Alert } from 'react-native';
import { router } from 'expo-router';
import type { ReactNode } from 'react';
import { StyleSheet, View } from 'react-native';

import { IconButton, Text } from '@/components/ui';
import { useAuthStore } from '@/store/auth';
import { spacing, useTheme } from '@/theme';

/** Yönetim ekranlarının ortak başlığı. Ana panelde (root) geri yerine çıkış düğmesi gösterilir. */
export function AdminHeader({ title, sub, right, root }: { title: string; sub?: string; right?: ReactNode; root?: boolean }) {
  const { colors } = useTheme();
  const signOut = useAuthStore((s) => s.signOut);
  const logout = () =>
    Alert.alert('Panelden çıkış', 'Yönetici oturumu kapatılacak.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Çıkış yap', style: 'destructive', onPress: () => void signOut() },
    ]);
  return (
    <View style={styles.header}>
      {root ? (
        <IconButton label="Çıkış yap" onPress={logout}>
          <IconLogout size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
      ) : (
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
      )}
      <View style={{ flex: 1 }}>
        <Text variant="label" align="center" numberOfLines={1}>
          {title}
        </Text>
        {sub ? (
          <Text variant="caption" tone="secondary" align="center">
            {sub}
          </Text>
        ) : null}
      </View>
      <View style={{ minWidth: 46, alignItems: 'flex-end' }}>{right}</View>
    </View>
  );
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
});
