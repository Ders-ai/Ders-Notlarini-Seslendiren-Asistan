import { useEffect, type ReactNode } from 'react';
import { Modal, Pressable, StyleSheet, View } from 'react-native';
import Animated, { useAnimatedStyle, useSharedValue, withTiming } from 'react-native-reanimated';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { radius, spacing, useTheme } from '@/theme';

/** Alttan açılan pencere (2.4, 2.5, 2.8, 2.9 …). Arka plana dokununca ya da geri tuşuyla kapanır. */
export function Sheet({ visible, onClose, children }: { visible: boolean; onClose: () => void; children: ReactNode }) {
  const { colors } = useTheme();
  const insets = useSafeAreaInsets();
  const y = useSharedValue(600);

  useEffect(() => {
    y.value = withTiming(visible ? 0 : 600, { duration: 220 });
  }, [visible, y]);

  const style = useAnimatedStyle(() => ({ transform: [{ translateY: y.value }] }));

  return (
    <Modal visible={visible} transparent animationType="fade" statusBarTranslucent navigationBarTranslucent onRequestClose={onClose}>
      <Pressable accessibilityLabel="Kapat" style={[StyleSheet.absoluteFill, { backgroundColor: colors.overlay }]} onPress={onClose} />
      <Animated.View
        style={[styles.sheet, { backgroundColor: colors.background, paddingBottom: Math.max(insets.bottom, spacing.lg) + spacing.sm }, style]}
      >
        <View style={[styles.grab, { backgroundColor: colors.border }]} />
        {children}
      </Animated.View>
    </Modal>
  );
}

const styles = StyleSheet.create({
  sheet: {
    position: 'absolute',
    bottom: 0,
    // Tablette tam genişlik yerine ortada (en fazla 640 dp).
    width: '100%',
    maxWidth: 640,
    alignSelf: 'center',
    borderTopLeftRadius: radius.sheet,
    borderTopRightRadius: radius.sheet,
    paddingHorizontal: spacing.xl,
    paddingTop: spacing.md,
    gap: spacing.lg,
    maxHeight: '90%',
  },
  grab: { alignSelf: 'center', width: 52, height: 5, borderRadius: 3, marginBottom: spacing.xs },
});
