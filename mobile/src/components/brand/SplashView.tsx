import { useEffect } from 'react';
import { StyleSheet, View } from 'react-native';
import Animated, { useAnimatedStyle, useSharedValue, withRepeat, withTiming } from 'react-native-reanimated';

import { Text } from '@/components/ui';
import { fonts, palette, spacing, useTheme } from '@/theme';
import { LogoMark } from './Logo';

/** 1.1 · Açılış — oturum kontrol edilirken gösterilir. */
export function SplashView() {
  const { colors } = useTheme();
  const p = useSharedValue(0);
  useEffect(() => {
    p.value = withRepeat(withTiming(1, { duration: 1100 }), -1, false);
  }, [p]);
  const bar = useAnimatedStyle(() => ({ width: `${20 + p.value * 60}%` }));

  return (
    <View style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.center}>
        <LogoMark size={76} />
        <Text style={styles.word}>
          <Text style={[styles.word, { color: colors.text }]}>Ders</Text>
          <Text style={[styles.word, { color: palette.nar }]}>AI</Text>
        </Text>
        <Text tone="secondary" align="center">
          Ders notların, sesli öğrenme{'\n'}asistanına dönüşsün.
        </Text>
      </View>
      <View style={styles.bottom} accessibilityLabel="Oturum kontrol ediliyor">
        <View style={[styles.track, { backgroundColor: colors.border }]}>
          <Animated.View style={[styles.fill, bar]} />
        </View>
        <Text variant="caption" tone="secondary">Oturum kontrol ediliyor…</Text>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, paddingHorizontal: spacing.xl },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: spacing.lg },
  word: { fontFamily: fonts.serif, fontSize: 44, lineHeight: 52 },
  bottom: { alignItems: 'center', gap: spacing.md, paddingBottom: 64 },
  track: { width: 120, height: 4, borderRadius: 2, overflow: 'hidden' },
  fill: { height: 4, borderRadius: 2, backgroundColor: palette.nar },
});
