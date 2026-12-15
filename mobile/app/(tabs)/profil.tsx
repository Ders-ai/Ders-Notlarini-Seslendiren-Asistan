import { IconDots, IconFileText, IconPencil, IconSettings, IconStack2, IconTarget, IconUsers, IconUsersGroup, IconWorld, IconLock } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Alert, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import type { PrivacyLevel } from '@/api/social';
import { usersApi, useMyShares, useProfileExtra, useProfileStats, type MyShare } from '@/api/users';
import { Avatar, Card, IconBox, IconButton, TAB_BAR_SPACE, Text } from '@/components/ui';
import { PRIVACY_LABEL, PrivacySheet } from '@/features/settings/PrivacySheet';
import { useAuthStore } from '@/store/auth';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

const SHOWN = 3;

/** 6.1 · Profil: istatistikler ve paylaşımlarım. Paylaşımın gizliliği ⋯ menüsünden değiştirilir (PUT /shares/{id}). */
export default function ProfileScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const stats = useProfileStats();
  const extra = useProfileExtra();
  const shares = useMyShares();
  const [all, setAll] = useState(false);
  const [edit, setEdit] = useState<MyShare | null>(null);
  const list = all ? (shares.data ?? []) : (shares.data ?? []).slice(0, SHOWN);

  const refresh = () => Promise.all([stats.refetch(), shares.refetch()]);

  const change = async (p: PrivacyLevel) => {
    if (!edit) return;
    if (p === 2 && edit.privacy !== 2) {
      setEdit(null);
      return Alert.alert('Grupla paylaş', 'Bir gruba paylaşmak için içeriği açıp Paylaş penceresinden grubu seç.');
    }
    await usersApi.updateShare(edit.shareId, p);
    setEdit(null);
    qc.invalidateQueries({ queryKey: ['myShares'] });
  };

  const remove = () => {
    if (!edit) return;
    const s = edit;
    setEdit(null);
    Alert.alert('Paylaşımı kaldır', `"${s.title}" artık kimsenin akışında görünmeyecek. İçerik kitaplığında kalır.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Kaldır',
        style: 'destructive',
        onPress: async () => {
          await usersApi.unshare(s.shareId);
          qc.invalidateQueries({ queryKey: ['myShares'] });
          qc.invalidateQueries({ queryKey: ['profileStats'] });
        },
      },
    ]);
  };

  const statItems = [
    { n: stats.data?.shares, l: 'Paylaşım' },
    { n: stats.data?.friends, l: 'Arkadaş' },
    { n: stats.data?.groups, l: 'Grup' },
  ];

  return (
    <SafeAreaView edges={['top', 'left', 'right']} style={[styles.root, { backgroundColor: colors.background }]}>
      <ScrollView
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={stats.isRefetching || shares.isRefetching} onRefresh={() => void refresh()} tintColor={palette.nar} colors={[palette.nar]} />}
      >
        <View style={styles.head}>
          <Text variant="h1">Profil</Text>
          <IconButton label="Ayarlar" onPress={() => router.push('/ayarlar')}>
            <IconSettings size={20} strokeWidth={1.75} color={colors.text} />
          </IconButton>
        </View>

        <Pressable accessibilityRole="button" accessibilityLabel="Profili düzenle" onPress={() => router.push('/profil-duzenle')} style={styles.me}>
          <View>
            <Avatar name={user?.fullName ?? '?'} size={96} />
            <View style={[styles.pen, { backgroundColor: colors.primary, borderColor: colors.background }]}>
              <IconPencil size={14} color={colors.onPrimary} />
            </View>
          </View>
          <Text variant="h2" align="center">
            {user?.fullName}
          </Text>
          <Text tone="secondary" align="center">
            {user?.role === 'Admin' ? 'Yönetici' : 'Öğrenci'}
            {extra.data?.university ? ` · ${extra.data.university}` : ''}
          </Text>
        </Pressable>

        <Card style={styles.stats}>
          {statItems.map((s, i) => (
            <View key={s.l} style={[styles.stat, i > 0 && { borderLeftWidth: 1, borderLeftColor: colors.border }]}>
              <Text style={[styles.num, { color: colors.text }]}>{s.n ?? '–'}</Text>
              <Text variant="caption" tone="secondary">
                {s.l}
              </Text>
            </View>
          ))}
        </Card>

        <View style={styles.sharesHead}>
          <Text variant="h3">Paylaşımlarım</Text>
          {(shares.data?.length ?? 0) > SHOWN ? (
            <Pressable accessibilityRole="button" hitSlop={8} onPress={() => setAll(!all)}>
              <Text variant="label" tone="accent">
                {all ? 'Daha az' : 'Tümü'}
              </Text>
            </Pressable>
          ) : null}
        </View>
        {shares.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
        {shares.data?.length === 0 ? (
          <Card>
            <Text variant="label">Henüz bir şey paylaşmadın</Text>
            <Text variant="caption" tone="secondary">
              Bir desteyi, testi ya da özeti paylaşınca burada görünür.
            </Text>
          </Card>
        ) : null}
        {list.map((s) => {
          const Icon = s.contentType === 1 ? IconFileText : s.contentType === 2 ? IconStack2 : IconTarget;
          const P = s.privacy === 0 ? IconLock : s.privacy === 1 ? IconUsers : s.privacy === 2 ? IconUsersGroup : IconWorld;
          return (
            <View key={s.shareId} style={styles.share}>
              <IconBox size={44}>
                <Icon size={20} strokeWidth={1.75} color={colors.text} />
              </IconBox>
              <View style={{ flex: 1 }}>
                <Text variant="label" numberOfLines={1}>
                  {s.title}
                </Text>
                <View style={styles.meta}>
                  <P size={13} color={colors.textSecondary} />
                  <Text variant="caption" tone="secondary">
                    {s.contentType === 1 ? 'Özet' : s.contentType === 2 ? 'Deste' : 'Test'} · {s.privacy === 2 && s.groupName ? s.groupName : PRIVACY_LABEL[s.privacy]}
                  </Text>
                </View>
                {s.removed || s.underReview ? (
                  <Text variant="caption" tone={s.removed ? 'accent' : 'secondary'}>
                    {s.removed ? 'Yönetici tarafından kaldırıldı' : 'Şikâyet nedeniyle incelemede'}
                  </Text>
                ) : null}
              </View>
              <Pressable accessibilityRole="button" accessibilityLabel={`${s.title} paylaşım ayarları`} hitSlop={10} onPress={() => setEdit(s)} style={styles.more}>
                <IconDots size={20} color={colors.textSecondary} />
              </Pressable>
            </View>
          );
        })}
      </ScrollView>

      <PrivacySheet
        visible={!!edit}
        title={edit?.title ?? ''}
        value={(edit?.privacy ?? 1) as PrivacyLevel}
        allowGroup={edit?.privacy === 2}
        onSelect={change}
        onRemove={remove}
        onClose={() => setEdit(null)}
      />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  content: { paddingHorizontal: spacing.xl, paddingTop: spacing.md, paddingBottom: TAB_BAR_SPACE, gap: spacing.lg },
  head: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  me: { alignItems: 'center', gap: spacing.xs },
  pen: { position: 'absolute', right: 0, bottom: 0, width: 30, height: 30, borderRadius: 15, borderWidth: 3, alignItems: 'center', justifyContent: 'center' },
  stats: { flexDirection: 'row', paddingHorizontal: 0 },
  stat: { flex: 1, alignItems: 'center', gap: 2 },
  num: { fontFamily: fonts.serif, fontSize: 28, lineHeight: 34 },
  sharesHead: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', marginTop: spacing.sm },
  share: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 60 },
  meta: { flexDirection: 'row', alignItems: 'center', gap: 4 },
  more: { width: 40, height: 40, borderRadius: radius.chip, alignItems: 'center', justifyContent: 'center' },
});
