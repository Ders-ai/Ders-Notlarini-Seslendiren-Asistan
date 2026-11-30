import { Pressable, StyleSheet, View } from 'react-native';

import { radius, spacing, useTheme } from '@/theme';
import { Text } from './Text';

/** Belgeler / Desteler / Testler gibi bölümlü seçim çubuğu. */
export function Segmented<T extends string>({ options, value, onChange }: { options: { key: T; label: string }[]; value: T; onChange: (v: T) => void }) {
  const { colors } = useTheme();
  return (
    <View accessibilityRole="tablist" style={[styles.wrap, { backgroundColor: colors.border }]}>
      {options.map((o) => {
        const active = o.key === value;
        return (
          <Pressable
            key={o.key}
            accessibilityRole="tab"
            accessibilityState={{ selected: active }}
            onPress={() => onChange(o.key)}
            style={[styles.item, active && { backgroundColor: colors.surface }]}
          >
            <Text variant="label" style={{ color: active ? colors.text : colors.textSecondary }}>
              {o.label}
            </Text>
          </Pressable>
        );
      })}
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: { flexDirection: 'row', borderRadius: radius.input, padding: 4 },
  item: { flex: 1, height: 42, borderRadius: radius.input - 4, alignItems: 'center', justifyContent: 'center', paddingHorizontal: spacing.xs },
});
