import { IconChevronRight } from '@tabler/icons-react-native';
import type { ComponentType, ReactNode } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { IconBox, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

type IconT = ComponentType<{ size?: number; strokeWidth?: number; color?: string }>;

/** Ayar ekranlarındaki başlıklı beyaz grup. */
export function Section({ title, children, footer }: { title?: string; children: ReactNode; footer?: ReactNode }) {
  const { colors } = useTheme();
  return (
    <View style={{ gap: spacing.sm }}>
      {title ? (
        <Text variant="overline" tone="secondary" style={{ marginLeft: spacing.xs }}>
          {title}
        </Text>
      ) : null}
      <View style={[styles.group, { backgroundColor: colors.surface, borderColor: colors.border }]}>{children}</View>
      {footer}
    </View>
  );
}

/** Tek ayar satırı: ikon, başlık, isteğe bağlı alt yazı ve sağda değer/öğe. onPress verilirse ok gösterilir. */
export function Row({
  icon: Icon,
  title,
  sub,
  value,
  right,
  onPress,
  danger,
  last,
}: {
  icon?: IconT;
  title: string;
  sub?: string;
  value?: string;
  right?: ReactNode;
  onPress?: () => void;
  danger?: boolean;
  last?: boolean;
}) {
  const { colors } = useTheme();
  const body = (
    <View style={[styles.row, !last && { borderBottomWidth: StyleSheet.hairlineWidth, borderBottomColor: colors.border }]}>
      {Icon ? (
        <IconBox size={38} tone={danger ? 'accent' : 'muted'}>
          <Icon size={18} strokeWidth={1.75} color={danger ? palette.nar : colors.text} />
        </IconBox>
      ) : null}
      <View style={{ flex: 1 }}>
        <Text variant="label" tone={danger ? 'accent' : 'default'}>
          {title}
        </Text>
        {sub ? (
          <Text variant="caption" tone="secondary">
            {sub}
          </Text>
        ) : null}
      </View>
      {value ? (
        <Text variant="caption" tone="secondary">
          {value}
        </Text>
      ) : null}
      {right}
      {onPress && !right ? <IconChevronRight size={18} color={colors.textSecondary} /> : null}
    </View>
  );
  return onPress ? (
    <Pressable accessibilityRole="button" accessibilityLabel={value ? `${title}, ${value}` : title} onPress={onPress} style={({ pressed }) => pressed && { opacity: 0.6 }}>
      {body}
    </Pressable>
  ) : (
    body
  );
}

const styles = StyleSheet.create({
  group: { borderRadius: radius.card, borderWidth: 1, paddingHorizontal: spacing.md },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 60, paddingVertical: spacing.sm },
});
