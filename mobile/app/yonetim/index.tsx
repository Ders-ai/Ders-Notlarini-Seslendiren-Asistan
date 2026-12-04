import { IconChevronRight, IconFileText, IconFlag, IconList, IconStack2, IconUsers } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import type { ComponentType } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useAdminStats } from '@/api/admin';
import { Card, IconBox, ProgressBar, Text } from '@/components/ui';
import { AdminHeader } from '@/features/admin/AdminHeader';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

type IconT = ComponentType<{ size?: number; strokeWidth?: number; color?: string }>;
const fmt = (n?: number) => (n == null ? '–' : n.toLocaleString('tr-TR'));

/** 7.1 · Yönetim paneli (GET admin/stats). Yalnızca "Yönetici girişi" ile açılan oturumda görünür. */
export default function AdminHome() {
  const { colors } = useTheme();
  const s = useAdminStats();
  const d = s.data;

  const Tile = ({ icon: Icon, n, label, alert }: { icon: IconT; n?: number; label: string; alert?: boolean }) => (
    <Card style={[styles.tile, alert && { backgroundColor: colors.dangerSoft, borderColor: colors.dangerSoft }]}>
      <Icon size={20} strokeWidth={1.75} color={alert ? palette.nar : colors.text} />
      <Text style={[styles.num, { color: colors.text }]}>{fmt(n)}</Text>
      <Text variant="caption" style={{ color: alert ? palette.nar : colors.textSecondary }}>
        {label}
      </Text>
    </Card>
  );

  const Link = ({ icon: Icon, title, badge, to, last }: { icon: IconT; title: string; badge?: number; to: '/yonetim/sikayetler' | '/yonetim/kullanicilar' | '/yonetim/denetim'; last?: boolean }) => (
    <Pressable accessibilityRole="button" onPress={() => router.push(to)} style={[styles.link, !last && { borderBottomWidth: StyleSheet.hairlineWidth, borderBottomColor: colors.border }]}>
      <IconBox size={38}>
        <Icon size={18} strokeWidth={1.75} color={colors.text} />
      </IconBox>
      <Text variant="label" style={{ flex: 1 }}>
        {title}
      </Text>
      {badge ? (
        <View style={styles.badge}>
          <Text style={styles.badgeText}>{badge}</Text>
        </View>
      ) : (
        <IconChevronRight size={18} color={colors.textSecondary} />
      )}
    </Pressable>
  );

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <AdminHeader
        root
        title="Yönetim Paneli"
        sub="Son 7 gün"
        right={
          <View style={[styles.role, { backgroundColor: colors.primary }]}>
            <Text variant="caption" style={{ color: colors.onPrimary, fontSize: 11 }}>
              Yönetici
            </Text>
          </View>
        }
      />
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body} refreshControl={<RefreshControl refreshing={s.isRefetching} onRefresh={() => void s.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}>
        <View style={styles.grid}>
          <Tile icon={IconUsers} n={d?.activeUsers7Days} label="Aktif kullanıcı" />
          <Tile icon={IconFileText} n={d?.totalDocuments} label="Yüklenen belge" />
          <Tile icon={IconStack2} n={d ? d.totalTtsGenerated + d.totalQuizzesGenerated : undefined} label="Üretilen içerik" />
          <Tile icon={IconFlag} n={d?.openReportsCount} label="Açık şikâyet" alert={!!d?.openReportsCount} />
        </View>

        <Card style={{ gap: spacing.md }}>
          <Text variant="label">Dış servis kullanımı</Text>
          {[
            { l: 'Azure TTS · aylık kota', v: d?.ttsQuotaUsed },
            { l: 'Groq API · günlük sınır', v: d?.groqDailyUsed },
          ].map((x) => (
            <View key={x.l} style={{ gap: 6 }}>
              <View style={styles.usage}>
                <Text variant="caption" tone="secondary">
                  {x.l}
                </Text>
                <Text variant="label" style={{ color: (x.v ?? 0) > 0.85 ? palette.nar : colors.text }}>
                  %{Math.round((x.v ?? 0) * 100)}
                </Text>
              </View>
              <ProgressBar value={x.v ?? 0} />
            </View>
          ))}
        </Card>

        <View style={[styles.links, { backgroundColor: colors.surface, borderColor: colors.border }]}>
          <Link icon={IconFlag} title="Şikâyet kuyruğu" badge={d?.openReportsCount} to="/yonetim/sikayetler" />
          <Link icon={IconUsers} title="Kullanıcılar" to="/yonetim/kullanicilar" />
          <Link icon={IconList} title="Denetim kaydı" to="/yonetim/denetim" last />
        </View>
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.md },
  role: { paddingHorizontal: 10, height: 26, borderRadius: radius.chip, justifyContent: 'center' },
  grid: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.md },
  tile: { flexBasis: '47%', flexGrow: 1, gap: 4 },
  num: { fontFamily: fonts.serif, fontSize: 30, lineHeight: 36, marginTop: spacing.xs },
  usage: { flexDirection: 'row', justifyContent: 'space-between' },
  links: { borderRadius: radius.card, borderWidth: 1, paddingHorizontal: spacing.md },
  link: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 60 },
  badge: { minWidth: 24, height: 24, borderRadius: 12, paddingHorizontal: 6, backgroundColor: palette.nar, alignItems: 'center', justifyContent: 'center' },
  badgeText: { fontFamily: fonts.bold, fontSize: 12, color: palette.beyaz },
});
