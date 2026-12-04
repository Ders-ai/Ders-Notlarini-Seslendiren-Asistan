import { IconChevronRight } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useReportGroups, type AdminTab, type ReportGroup } from '@/api/admin';
import { Card, Chip, Text } from '@/components/ui';
import { AdminHeader } from '@/features/admin/AdminHeader';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

const inTab = (g: ReportGroup, t: AdminTab) => (t === 'open' ? g.status === 0 : t === 'review' ? g.status === 1 : g.status >= 2);
export const typeLabel = (t: number) => (t === 1 ? 'Özet' : t === 2 ? 'Deste' : 'Test');

/** 7.2 · Şikâyet kuyruğu (GET admin/reports). İçerik başına toplanır, en çok şikâyet alan üstte. */
export default function ReportQueue() {
  const { colors } = useTheme();
  const q = useReportGroups();
  const [tab, setTab] = useState<AdminTab>('open');
  const all = q.data ?? [];
  const list = all.filter((g) => inTab(g, tab));
  const count = (t: AdminTab) => all.filter((g) => inTab(g, t)).length;

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <AdminHeader title="Şikâyet kuyruğu" sub="Şikâyet sayısına göre" />
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body} refreshControl={<RefreshControl refreshing={q.isRefetching} onRefresh={() => void q.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}>
        <View style={styles.chips}>
          <Chip label={`Açık · ${count('open')}`} active={tab === 'open'} onPress={() => setTab('open')} />
          <Chip label={`İncelemede${count('review') ? ` · ${count('review')}` : ''}`} active={tab === 'review'} onPress={() => setTab('review')} />
          <Chip label="Kapatılan" active={tab === 'closed'} onPress={() => setTab('closed')} />
        </View>
        {q.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
        {!q.isLoading && list.length === 0 ? (
          <Card>
            <Text variant="label">Burada şikâyet yok</Text>
            <Text variant="caption" tone="secondary">
              {tab === 'open' ? 'Yeni şikâyet gelince burada görünür.' : 'Bu durumda bekleyen şikâyet bulunmuyor.'}
            </Text>
          </Card>
        ) : null}
        {list.map((g) => (
          <Pressable key={g.sharedContentId} accessibilityRole="button" onPress={() => router.push({ pathname: '/yonetim/inceleme/[id]', params: { id: g.sharedContentId } })}>
            <Card style={{ gap: spacing.md }}>
              <View style={styles.top}>
                <View style={[styles.count, { backgroundColor: g.count >= 3 ? colors.dangerSoft : colors.border }]}>
                  <Text style={[styles.countText, { color: g.count >= 3 ? palette.nar : colors.text }]}>{g.count}</Text>
                </View>
                <View style={{ flex: 1 }}>
                  <Text variant="label" numberOfLines={1}>
                    {g.title}
                  </Text>
                  <Text variant="caption" tone="secondary">
                    {typeLabel(g.contentType)} · {g.ownerName}
                  </Text>
                </View>
                <IconChevronRight size={18} color={colors.textSecondary} />
              </View>
              <View style={styles.tags}>
                <View style={[styles.tag, { backgroundColor: colors.border }]}>
                  <Text variant="caption">En sık: {g.reasons[0]?.reason}</Text>
                </View>
                {g.autoHidden ? (
                  <View style={[styles.tag, { backgroundColor: colors.dangerSoft }]}>
                    <View style={styles.dot} />
                    <Text variant="caption" tone="accent">
                      Otomatik gizlendi
                    </Text>
                  </View>
                ) : null}
                {g.status === 3 ? (
                  <View style={[styles.tag, { backgroundColor: colors.dangerSoft }]}>
                    <Text variant="caption" tone="accent">
                      Kaldırıldı
                    </Text>
                  </View>
                ) : g.status === 4 ? (
                  <View style={[styles.tag, { backgroundColor: colors.border }]}>
                    <Text variant="caption">Reddedildi</Text>
                  </View>
                ) : null}
              </View>
            </Card>
          </Pressable>
        ))}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.md },
  chips: { flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' },
  top: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  count: { width: 40, height: 40, borderRadius: 20, alignItems: 'center', justifyContent: 'center' },
  countText: { fontFamily: fonts.semibold, fontSize: 16 },
  tags: { flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' },
  tag: { flexDirection: 'row', alignItems: 'center', gap: 6, paddingHorizontal: spacing.md, height: 28, borderRadius: radius.chip },
  dot: { width: 7, height: 7, borderRadius: 4, backgroundColor: palette.nar },
});
