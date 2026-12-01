import { IconCheck, IconLock, IconTrash, IconUsers, IconUsersGroup, IconWorld } from '@tabler/icons-react-native';
import { Pressable, StyleSheet, View } from 'react-native';

import { Privacy, type PrivacyLevel } from '@/api/social';
import { Sheet, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

export const PRIVACY_LABEL: Record<number, string> = { 0: 'Özel', 1: 'Arkadaşlar', 2: 'Grup', 3: 'Herkese açık' };

/** Gizlilik seçimi: paylaşımın görünürlüğünü değiştirme (6.1) ve varsayılan paylaşım (6.2) için. */
export function PrivacySheet({
  visible,
  title,
  value,
  onSelect,
  onClose,
  onRemove,
  allowGroup,
}: {
  visible: boolean;
  title: string;
  value: PrivacyLevel;
  onSelect: (p: PrivacyLevel) => void;
  onClose: () => void;
  onRemove?: () => void;
  allowGroup?: boolean;
}) {
  const { colors } = useTheme();
  const opts = [
    { v: Privacy.Private, icon: IconLock },
    { v: Privacy.Friends, icon: IconUsers },
    ...(allowGroup ? [{ v: Privacy.Group, icon: IconUsersGroup }] : []),
    { v: Privacy.Public, icon: IconWorld },
  ] as const;
  return (
    <Sheet visible={visible} onClose={onClose}>
      <Text variant="h3">{title}</Text>
      <View accessibilityRole="radiogroup">
        {opts.map((o) => {
          const sel = value === o.v;
          return (
            <Pressable key={o.v} accessibilityRole="radio" accessibilityState={{ selected: sel }} onPress={() => onSelect(o.v)} style={[styles.row, sel && { backgroundColor: colors.background }]}>
              <o.icon size={22} strokeWidth={1.75} color={sel ? palette.nar : colors.textSecondary} />
              <Text variant="label" style={{ flex: 1 }}>
                {PRIVACY_LABEL[o.v]}
              </Text>
              {sel ? <IconCheck size={20} color={palette.nar} /> : null}
            </Pressable>
          );
        })}
        {onRemove ? (
          <Pressable accessibilityRole="button" onPress={onRemove} style={styles.row}>
            <IconTrash size={22} strokeWidth={1.75} color={palette.nar} />
            <Text variant="label" tone="accent">
              Paylaşımı kaldır
            </Text>
          </Pressable>
        ) : null}
      </View>
    </Sheet>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 56, paddingHorizontal: spacing.md, borderRadius: radius.input },
});
