import { Children, type ReactNode } from 'react';
import { StyleSheet, View } from 'react-native';

import { radius, spacing, useTheme } from '@/theme';
import { Text } from './Text';

/** Bilgi / uyarı kutusu (1.4 "Çok fazla deneme yapıldı" gibi). Düz metin verilirse kendisi <Text> içine alır. */
export function Notice({ icon, children }: { icon: ReactNode; children: ReactNode }) {
  const { colors } = useTheme();
  const plain = Children.toArray(children).every((c) => typeof c === 'string' || typeof c === 'number');
  return (
    <View accessibilityLiveRegion="polite" style={[styles.box, { backgroundColor: colors.border }]}>
      {icon}
      <View style={{ flex: 1 }}>{plain ? <Text variant="caption">{children}</Text> : children}</View>
    </View>
  );
}

const styles = StyleSheet.create({ box: { flexDirection: 'row', gap: spacing.md, padding: spacing.lg, borderRadius: radius.input, alignItems: 'flex-start' } });
