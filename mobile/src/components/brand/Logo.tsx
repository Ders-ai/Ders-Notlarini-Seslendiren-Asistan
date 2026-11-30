import { View } from 'react-native';

import { palette } from '@/theme';

/** DersAI işareti: koyu kare içinde ses dalgası çubukları (biri nar çiçeği). */
export function LogoMark({ size = 62 }: { size?: number }) {
  const s = size / 62;
  const bars = [
    { h: 14, c: palette.zemin },
    { h: 28, c: palette.zemin },
    { h: 20, c: palette.zemin },
    { h: 34, c: palette.nar },
    { h: 16, c: palette.zemin },
  ];
  return (
    <View
      accessibilityRole="image"
      accessibilityLabel="DersAI"
      style={{
        width: size,
        height: size,
        borderRadius: size * 0.29,
        backgroundColor: palette.ana,
        flexDirection: 'row',
        alignItems: 'center',
        justifyContent: 'center',
        gap: 4 * s,
      }}
    >
      {bars.map((b, i) => (
        <View key={i} style={{ width: 4 * s, height: b.h * s, borderRadius: 2 * s, backgroundColor: b.c }} />
      ))}
    </View>
  );
}
