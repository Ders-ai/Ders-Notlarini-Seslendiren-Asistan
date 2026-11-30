import { useRef, type ComponentRef } from 'react';
import { Pressable, StyleSheet, TextInput, View } from 'react-native';

import { fonts, spacing, useTheme } from '@/theme';
import { Text } from './Text';

/** 6 haneli doğrulama kodu kutuları (1.7). Tek gizli TextInput, SMS/e-posta otomatik doldurmayı destekler. */
export function CodeInput({ value, onChange, length = 6, error }: { value: string; onChange: (v: string) => void; length?: number; error?: boolean }) {
  const { colors } = useTheme();
  const ref = useRef<ComponentRef<typeof TextInput>>(null);
  const digits = value.split('');

  return (
    <Pressable onPress={() => ref.current?.focus()} accessibilityLabel="Doğrulama kodu" style={styles.row}>
      {Array.from({ length }, (_, i) => {
        const active = i === Math.min(value.length, length - 1);
        return (
          <View
            key={i}
            style={[
              styles.cell,
              { backgroundColor: colors.surface, borderColor: error ? colors.accent : active ? colors.accent : colors.border, borderWidth: active || error ? 1.5 : 1 },
            ]}
          >
            <Text style={styles.digit}>{digits[i] ?? ''}</Text>
          </View>
        );
      })}
      <TextInput
        ref={ref}
        value={value}
        onChangeText={(t) => onChange(t.replace(/[^0-9]/g, '').slice(0, length))}
        keyboardType="number-pad"
        textContentType="oneTimeCode"
        autoComplete="one-time-code"
        maxLength={length}
        autoFocus
        style={styles.hidden}
      />
    </Pressable>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', gap: spacing.sm },
  cell: { flex: 1, aspectRatio: 0.82, maxHeight: 64, borderRadius: 14, alignItems: 'center', justifyContent: 'center' },
  digit: { fontFamily: fonts.semibold, fontSize: 22 },
  hidden: { position: 'absolute', opacity: 0, width: 1, height: 1 },
});
