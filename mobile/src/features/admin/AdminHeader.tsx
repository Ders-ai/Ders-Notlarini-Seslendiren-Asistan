import { IconChevronLeft } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import type { ReactNode } from 'react';
import { StyleSheet, View } from 'react-native';

import { IconButton, Text } from '@/components/ui';
import { spacing, useTheme } from '@/theme';

/** Yönetim ekranlarının ortak başlığı: geri, ortada başlık ve alt yazı, sağda isteğe bağlı öğe. */
export function AdminHeader({ title, sub, right }: { title: string; sub?: string; right?: ReactNode }) {
  const { colors } = useTheme();
  return (
    <View style={styles.header}>
      <IconButton label="Geri" onPress={() => router.back()}>
        <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
      </IconButton>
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
