import { StyleSheet, View } from 'react-native';

import { initials } from '@/api/social';
import { fonts, palette, useTheme } from '@/theme';
import { Text } from './Text';

/** Baş harfli yuvarlak avatar. Renk isimden türetilir, böylece aynı kişi hep aynı renkte görünür. */
export function Avatar({ name, size = 44, ring }: { name: string; size?: number; ring?: boolean }) {
  const { colors } = useTheme();
  const tones = [
    { bg: palette.nar, fg: palette.beyaz },
    { bg: colors.primary, fg: colors.onPrimary },
    { bg: colors.border, fg: colors.text },
    { bg: palette.vurgu, fg: palette.ana },
  ];
  const t = tones[[...name].reduce((a, c) => a + c.charCodeAt(0), 0) % tones.length]!;
  return (
    <View
      accessibilityElementsHidden
      importantForAccessibility="no"
      style={[styles.a, { width: size, height: size, borderRadius: size / 2, backgroundColor: t.bg }, ring && { borderWidth: 2, borderColor: colors.background }]}
    >
      <Text style={{ fontFamily: fonts.semibold, fontSize: size * 0.36, color: t.fg }}>{initials(name)}</Text>
    </View>
  );
}

const styles = StyleSheet.create({ a: { alignItems: 'center', justifyContent: 'center' } });
