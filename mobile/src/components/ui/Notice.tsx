import type { ReactNode } from 'react';
import { StyleSheet, View } from 'react-native';

import { radius, spacing, useTheme } from '@/theme';

/** Bilgi / uyarı kutusu (1.4 "Çok fazla deneme yapıldı" gibi). */
export function Notice({ icon, children }: { icon: ReactNode; children: ReactNode }) {
  const { colors } = useTheme();
  return (
    <View accessibilityLiveRegion="polite" style={[styles.box, { backgroundColor: colors.border }]}>
      {icon}
      <View style={{ flex: 1 }}>{children}</View>
    </View>
  );
}

const styles = StyleSheet.create({ box: { flexDirection: 'row', gap: spacing.md, padding: spacing.lg, borderRadius: radius.input, alignItems: 'flex-start' } });
