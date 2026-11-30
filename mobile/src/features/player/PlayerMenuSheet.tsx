import { IconChevronRight, IconDownload, IconListTree, IconMoon, IconSparkles, IconStack2, IconTypography } from '@tabler/icons-react-native';
import type { ComponentType, ReactNode } from 'react';
import { Alert, Pressable, StyleSheet, View } from 'react-native';

import { Card, IconBox, Sheet, Text, Toggle } from '@/components/ui';
import { usePlayerStore } from '@/store/player';
import { radius, spacing, useTheme } from '@/theme';

type Icon = ComponentType<{ size?: number; strokeWidth?: number; color?: string }>;

export const SLEEP_OPTIONS = [0, 15, 30, 45];

/** 3.4 · Oynatıcı menüsü. Uyku zamanlayıcı raporda yok, öneri olarak eklendi (Ek). */
export function PlayerMenuSheet({
  visible,
  onClose,
  onTopics,
  onSummary,
  sleep,
  onSleep,
}: {
  visible: boolean;
  onClose: () => void;
  onTopics: () => void;
  onSummary: () => void;
  sleep: number;
  onSleep: () => void;
}) {
  const { colors } = useTheme();
  const highlight = usePlayerStore((s) => s.highlight);
  const setHighlight = usePlayerStore((s) => s.setHighlight);

  const Row = ({ icon: I, title, onPress, right }: { icon: Icon; title: string; onPress?: () => void; right?: ReactNode }) => (
    <Pressable accessibilityRole="button" onPress={onPress} disabled={!onPress} style={styles.row}>
      <IconBox size={44}>
        <I size={20} strokeWidth={1.75} color={colors.text} />
      </IconBox>
      <Text variant="label" style={{ flex: 1 }}>
        {title}
      </Text>
      {right ?? <IconChevronRight size={18} color={colors.textSecondary} />}
    </Pressable>
  );

  const Pill = ({ label, dark }: { label: string; dark?: boolean }) => (
    <View style={[styles.pill, { backgroundColor: dark ? colors.primary : colors.border }]}>
      <Text variant="caption" style={{ color: dark ? colors.onPrimary : colors.accent }}>
        {label}
      </Text>
    </View>
  );

  return (
    <Sheet visible={visible} onClose={onClose}>
      <Card padded={false} style={{ paddingVertical: spacing.xs }}>
        <Row icon={IconListTree} title="Konu akışını aç" onPress={onTopics} />
        <Row icon={IconSparkles} title="Bu bölümün özeti" onPress={onSummary} />
        <Row icon={IconStack2} title="Bilgi kartı oluştur" onPress={() => Alert.alert('Bilgi kartları', 'Bu özellik Bölüm 4 ile gelecek.')} />
        <Row icon={IconDownload} title="Çevrimdışı için indir" onPress={() => Alert.alert('Çevrimdışı dinleme', '7. raporda 8. haftaya planlı.')} right={<Pill label="8. hafta" dark />} />
        <Row
          icon={IconMoon}
          title="Uyku zamanlayıcı"
          onPress={onSleep}
          right={
            <View style={styles.sleep}>
              <Pill label="Ek" />
              <Text variant="caption" tone="secondary">
                {sleep ? `${sleep} dk` : 'Kapalı'}
              </Text>
            </View>
          }
        />
        <Row icon={IconTypography} title="Okunan cümleyi vurgula" right={<Toggle value={highlight} onValueChange={setHighlight} accessibilityLabel="Okunan cümleyi vurgula" />} />
      </Card>
    </Sheet>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.lg, paddingVertical: spacing.sm, minHeight: 60 },
  pill: { paddingHorizontal: spacing.md, height: 26, borderRadius: radius.chip, justifyContent: 'center' },
  sleep: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
});
