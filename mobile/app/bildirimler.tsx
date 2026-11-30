import { IconBell, IconChevronLeft, IconFlag, IconStack2, IconTarget, IconUserCheck, IconUserPlus } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { socialApi, useNotifications, type NotificationDto } from '@/api/social';
import { Card, IconBox, IconButton, Text } from '@/components/ui';
import { isToday, timeAgo } from '@/lib/time';
import { palette, radius, spacing, useTheme } from '@/theme';

function iconFor(n: NotificationDto) {
  const m = n.message.toLocaleLowerCase('tr-TR');
  if (n.kind === 'friendRequest') return IconUserPlus;
  if (m.includes('kabul')) return IconUserCheck;
  if (m.includes('test')) return IconTarget;
  if (m.includes('deste') || m.includes('grup')) return IconStack2;
  if (m.includes('şikâyet') || m.includes('şikayet')) return IconFlag;
  return IconBell;
}

/** 5.9 · Bildirimler. Arkadaşlık istekleri buradan da yanıtlanabilir. */
export default function NotificationsScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const q = useNotifications();
  const [busy, setBusy] = useState<string | null>(null);
  const list = q.data ?? [];
  const today = list.filter((n) => isToday(n.createdAt));
  const older = list.filter((n) => !isToday(n.createdAt));

  const readAll = async () => {
    await socialApi.markAllRead();
    qc.invalidateQueries({ queryKey: ['notifications'] });
  };

  const respond = async (n: NotificationDto, accept: boolean) => {
    if (!n.refId) return;
    setBusy(n.id);
    try {
      await socialApi.respond(n.refId, accept);
      qc.invalidateQueries({ queryKey: ['notifications'] });
      qc.invalidateQueries({ queryKey: ['friends'] });
    } finally {
      setBusy(null);
    }
  };

  const Item = ({ n }: { n: NotificationDto }) => {
    const Icon = iconFor(n);
    return (
      <View style={[styles.item, !n.isRead && { backgroundColor: colors.surface }]}>
        <IconBox size={44} tone={n.isRead ? 'muted' : 'accent'}>
          <Icon size={20} strokeWidth={1.75} color={n.isRead ? colors.text : palette.nar} />
        </IconBox>
        <View style={{ flex: 1, gap: spacing.sm }}>
          <View style={styles.line}>
            <Text variant={n.isRead ? 'body' : 'label'} style={{ flex: 1 }}>
              {n.message}
            </Text>
            <Text variant="caption" tone="secondary">
              {timeAgo(n.createdAt)}
            </Text>
          </View>
          {n.kind === 'friendRequest' ? (
            busy === n.id ? (
              <ActivityIndicator color={palette.nar} style={{ alignSelf: 'flex-start' }} />
            ) : (
              <View style={styles.actions}>
                <Pressable accessibilityRole="button" onPress={() => respond(n, true)} style={[styles.small, { backgroundColor: colors.primary }]}>
                  <Text variant="label" style={{ color: colors.onPrimary }}>
                    Kabul et
                  </Text>
                </Pressable>
                <Pressable accessibilityRole="button" onPress={() => respond(n, false)} style={[styles.small, { borderWidth: 1, borderColor: colors.border }]}>
                  <Text variant="label">Reddet</Text>
                </Pressable>
              </View>
            )
          ) : null}
        </View>
        {!n.isRead ? <View style={styles.dot} accessibilityLabel="Okunmadı" /> : null}
      </View>
    );
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="h3" style={{ flex: 1 }}>
          Bildirimler
        </Text>
        {list.some((n) => !n.isRead) ? (
          <Pressable accessibilityRole="button" hitSlop={8} onPress={readAll}>
            <Text variant="label" tone="accent">
              Tümünü okundu say
            </Text>
          </Pressable>
        ) : null}
      </View>
      <ScrollView
        contentContainerStyle={styles.body}
        refreshControl={<RefreshControl refreshing={q.isRefetching} onRefresh={() => void q.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}
      >
        {q.isLoading ? <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} /> : null}
        {!q.isLoading && list.length === 0 ? (
          <Card>
            <Text variant="label">Bildirimin yok</Text>
            <Text variant="caption" tone="secondary">
              Arkadaşlık istekleri, hazır testler ve grup paylaşımları burada görünür.
            </Text>
          </Card>
        ) : null}
        {today.length ? (
          <>
            <Text variant="overline" tone="secondary">
              BUGÜN
            </Text>
            {today.map((n) => (
              <Item key={n.id} n={n} />
            ))}
          </>
        ) : null}
        {older.length ? (
          <>
            <Text variant="overline" tone="secondary" style={{ marginTop: spacing.md }}>
              DAHA ÖNCE
            </Text>
            {older.map((n) => (
              <Item key={n.id} n={n} />
            ))}
          </>
        ) : null}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.sm },
  item: { flexDirection: 'row', alignItems: 'flex-start', gap: spacing.md, padding: spacing.md, borderRadius: radius.card },
  line: { flexDirection: 'row', gap: spacing.sm },
  actions: { flexDirection: 'row', gap: spacing.sm },
  small: { height: 36, paddingHorizontal: spacing.lg, borderRadius: radius.chip, justifyContent: 'center' },
  dot: { width: 8, height: 8, borderRadius: 4, backgroundColor: palette.nar, marginTop: 8 },
});
