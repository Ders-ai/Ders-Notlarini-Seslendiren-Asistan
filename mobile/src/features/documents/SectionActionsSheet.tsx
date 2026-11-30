import { IconChevronRight, IconDownload, IconHeadphones, IconSparkles, IconStack2, IconTarget } from '@tabler/icons-react-native';
import type { ComponentType } from 'react';
import { router } from 'expo-router';
import { Alert, Pressable, StyleSheet, View } from 'react-native';

import { Card, IconBox, Sheet, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

type Icon = ComponentType<{ size?: number; strokeWidth?: number; color?: string }>;

/** 2.8 · Bölüm işlemleri — özet, kart ve test her zaman seçili bölüm üzerinden üretilir. */
export type SectionRef = { id: string; title: string; label: string; position: number; count: number };

export function SectionActionsSheet({ section, docId, docTitle, onClose }: { section: SectionRef | null; docId: string; docTitle: string; onClose: () => void }) {
  const { colors } = useTheme();
  const soon = (what: string, part: string) => () => Alert.alert(what, `Bu özellik ${part} ile gelecek.`);

  const rows: { icon: Icon; title: string; sub: string; onPress: () => void; badge?: string; accent?: boolean }[] = [
    {
      icon: IconHeadphones,
      title: 'Bu bölümü dinle',
      sub: 'Kaldığın yerden ya da baştan',
      onPress: () => {
        if (!section) return;
        onClose();
        router.push({ pathname: '/oynatici', params: { docId, sectionId: section.id, docTitle, position: String(section.position), count: String(section.count) } });
      },
      accent: true,
    },
    {
      icon: IconSparkles,
      title: 'Sesli özet',
      sub: 'Kısa · orta · detaylı',
      onPress: () => {
        if (!section) return;
        onClose();
        router.push({ pathname: '/ozet', params: { docId, sectionId: section.id } });
      },
    },
    { icon: IconStack2, title: 'Bilgi kartı oluştur', sub: 'Kilit kavramlardan 5–20 kart', onPress: soon('Bilgi kartları', 'Bölüm 4') },
    { icon: IconTarget, title: 'Test oluştur', sub: 'Çoktan seçmeli sorular', onPress: soon('Testler', 'Bölüm 4') },
    { icon: IconDownload, title: 'Sesi indir', sub: 'İnternetsiz dinlemek için', onPress: soon('Çevrimdışı dinleme', '8. hafta'), badge: '8. hafta' },
  ];

  return (
    <Sheet visible={!!section} onClose={onClose}>
      <View style={{ gap: spacing.xs }}>
        <Text variant="overline" tone="secondary">
          {section?.label}
        </Text>
        <Text variant="h2">{section?.title}</Text>
      </View>
      <Card padded={false} style={styles.list}>
        {rows.map((r) => (
          <Pressable key={r.title} accessibilityRole="button" onPress={r.onPress} style={styles.row}>
            <IconBox size={44}>
              <r.icon size={20} strokeWidth={1.75} color={r.accent ? palette.nar : colors.text} />
            </IconBox>
            <View style={{ flex: 1 }}>
              <Text variant="label">{r.title}</Text>
              <Text variant="caption" tone="secondary">
                {r.sub}
              </Text>
            </View>
            {r.badge ? (
              <View style={[styles.badge, { backgroundColor: colors.primary }]}>
                <Text variant="caption" style={{ color: colors.onPrimary }}>
                  {r.badge}
                </Text>
              </View>
            ) : (
              <IconChevronRight size={18} color={colors.textSecondary} />
            )}
          </Pressable>
        ))}
      </Card>
    </Sheet>
  );
}

const styles = StyleSheet.create({
  list: { paddingVertical: spacing.xs },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.lg, paddingVertical: spacing.md, minHeight: 64 },
  badge: { paddingHorizontal: spacing.md, height: 26, borderRadius: radius.chip, justifyContent: 'center' },
});
