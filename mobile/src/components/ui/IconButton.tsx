import type { ReactNode } from 'react';
import { Pressable, StyleSheet } from 'react-native';

import { useTheme } from '@/theme';

/** Yuvarlak, kenarlıklı ikon düğmesi (geri, kapat, bildirim). 46 pt dokunma alanı. */
export function IconButton({ children, onPress, label }: { children: ReactNode; onPress?: () => void; label: string }) {
  const { colors } = useTheme();
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={label}
      onPress={onPress}
      style={({ pressed }) => [styles.btn, { backgroundColor: colors.surface, borderColor: colors.border, opacity: pressed ? 0.8 : 1 }]}
    >
      {children}
    </Pressable>
  );
}

const styles = StyleSheet.create({ btn: { width: 46, height: 46, borderRadius: 23, borderWidth: 1, alignItems: 'center', justifyContent: 'center' } });
