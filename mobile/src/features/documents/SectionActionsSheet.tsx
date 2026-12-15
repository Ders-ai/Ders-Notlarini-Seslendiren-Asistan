import { IconChevronRight, IconDownload, IconHeadphones, IconSparkles, IconStack2, IconTarget } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { useState, type ComponentType } from 'react';
import { router } from 'expo-router';
import { ActivityIndicator, Alert, Pressable, StyleSheet, View } from 'react-native';

import { studyApi } from '@/api/study';
import { usersApi } from '@/api/users';

import { Card, IconBox, Sheet, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

type Icon = ComponentType<{ size?: number; strokeWidth?: number; color?: string }>;

/** 2.8 · Bölüm işlemleri — özet, kart ve test her zaman seçili bölüm üzerinden üretilir. */
export type SectionRef = { id: string; title: string; label: string; position: number; count: number };

export function SectionActionsSheet({ section, docId, docTitle, onClose }: { section: SectionRef | null; docId: string; docTitle: string; onClose: () => void }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [busy, setBusy] = useState<string | null>(null);
  const fullTitle = section ? `${section.label.replace('BÖLÜM ', '')} ${section.title}`.trim() : '';
  const subject = docTitle.split(' – ')[0];

  const createDeck = async () => {
    if (!section) return;
    setBusy('deck');
    try {
      const d = await studyApi.createDeck(docId, section.id, fullTitle);
      qc.invalidateQueries({ queryKey: ['decks'] });
      onClose();
      router.push({ pathname: '/deste/[id]', params: { id: d.id } });
    } catch (e) {
      Alert.alert('Kartlar oluşturulamadı', e instanceof Error ? e.message : '');
    } finally {
      setBusy(null);
    }
  };

  const createQuiz = async () => {
    if (!section) return;
    setBusy('quiz');
    try {
      const q = await studyApi.createQuiz(docId, section.id, fullTitle, subject);
      qc.invalidateQueries({ queryKey: ['quizzes'] });
      qc.invalidateQueries({ queryKey: ['quizQuota'] });
      onClose();
      router.push({ pathname: '/test/[id]', params: { id: q.id } });
    } catch (e) {
      Alert.alert('Test oluşturulamadı', e instanceof Error ? e.message : '');
    } finally {
      setBusy(null);
    }
  };

  const download = async () => {
    if (!section) return;
    setBusy('download');
    try {
      await usersApi.addDownload({ docId, sectionId: section.id, title: section.title, subject });
      qc.invalidateQueries({ queryKey: ['downloads'] });
      onClose();
      Alert.alert('İndiriliyor', 'Ses indirilince Ayarlar › İndirilen sesler bölümünden internetsiz dinleyebilirsin.', [
        { text: 'Tamam' },
        { text: 'İndirilenleri aç', onPress: () => router.push('/indirilenler') },
      ]);
    } catch (e) {
      Alert.alert('İndirilemedi', e instanceof Error ? e.message : '');
    } finally {
      setBusy(null);
    }
  };


  const rows: { icon: Icon; title: string; sub: string; onPress: () => void; badge?: string; accent?: boolean; key?: string }[] = [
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
    { icon: IconStack2, title: 'Bilgi kartı oluştur', sub: 'Kilit kavramlardan 5–20 kart', onPress: createDeck, key: 'deck' },
    { icon: IconTarget, title: 'Test oluştur', sub: 'Çoktan seçmeli sorular', onPress: createQuiz, key: 'quiz' },
    { icon: IconDownload, title: 'Sesi indir', sub: 'İnternetsiz dinlemek için', onPress: download, key: 'download' },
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
          <Pressable key={r.title} accessibilityRole="button" onPress={r.onPress} disabled={!!busy} style={styles.row}>
            <IconBox size={44}>
              <r.icon size={20} strokeWidth={1.75} color={r.accent ? palette.nar : colors.text} />
            </IconBox>
            <View style={{ flex: 1 }}>
              <Text variant="label">{r.title}</Text>
              <Text variant="caption" tone="secondary">
                {r.sub}
              </Text>
            </View>
            {busy && r.key === busy ? (
              <ActivityIndicator color={palette.nar} />
            ) : r.badge ? (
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
