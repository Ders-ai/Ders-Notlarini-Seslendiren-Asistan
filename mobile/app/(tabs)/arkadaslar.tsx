import { IconCheck, IconChevronRight, IconKey, IconPlus, IconSearch, IconUserPlus, IconUsersGroup, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Alert, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { GROUP_MEMBER_LIMIT, socialApi, useFriends, useGroups, type FriendDto } from '@/api/social';
import { Avatar, Button, Card, IconBox, IconButton, Segmented, TAB_BAR_SPACE, Text } from '@/components/ui';
import { CreateGroupSheet } from '@/features/social/CreateGroupSheet';
import { palette, radius, spacing, useTheme } from '@/theme';

type Tab = 'arkadaslar' | 'gruplar';

/** 5.4 · Arkadaşlar · 5.6 · Gruplar. */
export default function FriendsScreen() {
  const { colors } = useTheme();
  const [tab, setTab] = useState<Tab>('arkadaslar');
  const friends = useFriends();
  const groups = useGroups();
  const refreshing = tab === 'arkadaslar' ? friends.isRefetching : groups.isRefetching;

  return (
    <SafeAreaView edges={['top', 'left', 'right']} style={[styles.root, { backgroundColor: colors.background }]}>
      <ScrollView
        contentContainerStyle={styles.content}
        refreshControl={
          <RefreshControl
            refreshing={refreshing}
            onRefresh={() => void (tab === 'arkadaslar' ? friends.refetch() : groups.refetch())}
            tintColor={palette.nar}
            colors={[palette.nar]}
          />
        }
      >
        <View style={styles.head}>
          <Text variant="h1">Arkadaşlar</Text>
          <IconButton label="Arkadaş ekle" onPress={() => router.push('/kullanici-ara')}>
            <IconUserPlus size={20} strokeWidth={1.75} color={colors.text} />
          </IconButton>
        </View>
        <Segmented
          options={[
            { key: 'arkadaslar', label: 'Arkadaşlar' },
            { key: 'gruplar', label: 'Gruplar' },
          ]}
          value={tab}
          onChange={setTab}
        />
        {tab === 'arkadaslar' ? <FriendsTab q={friends} /> : <GroupsTab q={groups} />}
      </ScrollView>
    </SafeAreaView>
  );
}

function FriendsTab({ q }: { q: ReturnType<typeof useFriends> }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [busy, setBusy] = useState<string | null>(null);

  const respond = async (f: FriendDto, accept: boolean) => {
    setBusy(f.friendshipId);
    try {
      await socialApi.respond(f.friendshipId, accept);
      qc.invalidateQueries({ queryKey: ['friends'] });
      qc.invalidateQueries({ queryKey: ['notifications'] });
    } finally {
      setBusy(null);
    }
  };

  const remove = (f: FriendDto) =>
    Alert.alert(f.fullName, 'Bu kişiyi arkadaşlarından çıkarmak istiyor musun?', [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Engelle',
        style: 'destructive',
        onPress: async () => (await socialApi.removeFriend(f.userId, true), qc.invalidateQueries({ queryKey: ['friends'] })),
      },
      {
        text: 'Çıkar',
        style: 'destructive',
        onPress: async () => (await socialApi.removeFriend(f.userId), qc.invalidateQueries({ queryKey: ['friends'] })),
      },
    ]);

  if (q.isLoading) return <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} />;
  const d = q.data;

  return (
    <>
      <Pressable
        accessibilityRole="search"
        onPress={() => router.push('/kullanici-ara')}
        style={[styles.search, { backgroundColor: colors.surface, borderColor: colors.border }]}
      >
        <IconSearch size={18} color={colors.textSecondary} />
        <Text tone="secondary">Ad veya e-posta ile ara</Text>
      </Pressable>

      {d?.pendingIncoming.length ? (
        <View style={styles.block}>
          <Text variant="overline" tone="secondary">
            İSTEKLER · {d.pendingIncoming.length}
          </Text>
          {d.pendingIncoming.map((f) => (
            <Card key={f.friendshipId} style={styles.row}>
              <Avatar name={f.fullName} />
              <View style={{ flex: 1 }}>
                <Text variant="label">{f.fullName}</Text>
                <Text variant="caption" tone="secondary">
                  {f.mutualGroup ? `Ortak grup: ${f.mutualGroup}` : 'Seni arkadaş olarak eklemek istiyor'}
                </Text>
              </View>
              {busy === f.friendshipId ? (
                <ActivityIndicator color={palette.nar} />
              ) : (
                <>
                  <Pressable accessibilityRole="button" accessibilityLabel={`${f.fullName} isteğini reddet`} onPress={() => respond(f, false)} style={[styles.round, { borderColor: colors.border }]}>
                    <IconX size={18} color={colors.text} />
                  </Pressable>
                  <Pressable accessibilityRole="button" accessibilityLabel={`${f.fullName} isteğini kabul et`} onPress={() => respond(f, true)} style={[styles.round, { backgroundColor: colors.primary, borderColor: colors.primary }]}>
                    <IconCheck size={18} color={colors.onPrimary} />
                  </Pressable>
                </>
              )}
            </Card>
          ))}
        </View>
      ) : null}

      <View style={styles.block}>
        <Text variant="overline" tone="secondary">
          ARKADAŞLARIN · {d?.friends.length ?? 0}
        </Text>
        {d?.friends.length === 0 ? (
          <Card>
            <Text variant="label">Henüz arkadaşın yok</Text>
            <Text variant="caption" tone="secondary">
              Sağ üstten arkadaşlarını bul, paylaşımları akışında görünsün.
            </Text>
          </Card>
        ) : null}
        {d?.friends.map((f) => (
          <Pressable key={f.friendshipId} accessibilityRole="button" accessibilityHint="Seçenekler için dokun" onPress={() => remove(f)} style={styles.listRow}>
            <Avatar name={f.fullName} />
            <View style={{ flex: 1 }}>
              <Text variant="label">{f.fullName}</Text>
              <Text variant="caption" tone="secondary">
                {f.shareCount ?? 0} paylaşım
              </Text>
            </View>
            <IconChevronRight size={18} color={colors.textSecondary} />
          </Pressable>
        ))}
        {d?.pendingOutgoing.length ? (
          <Text variant="caption" tone="secondary">
            Yanıt bekleyen {d.pendingOutgoing.length} isteğin var.
          </Text>
        ) : null}
      </View>
    </>
  );
}

function GroupsTab({ q }: { q: ReturnType<typeof useGroups> }) {
  const { colors } = useTheme();
  const [create, setCreate] = useState(false);

  return (
    <>
      <View style={styles.buttons}>
        <Button title="Grup oluştur" icon={<IconPlus size={18} color={colors.onPrimary} />} onPress={() => setCreate(true)} style={{ flex: 1 }} />
        <Button title="Kodla katıl" variant="secondary" icon={<IconKey size={18} color={colors.text} />} onPress={() => router.push('/grup-katil')} style={{ flex: 1 }} />
      </View>
      {q.isLoading ? <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} /> : null}
      {q.data?.length === 0 ? (
        <Card>
          <Text variant="label">Henüz bir grubun yok</Text>
          <Text variant="caption" tone="secondary">
            Bir grup kur ya da arkadaşının paylaştığı kodla katıl.
          </Text>
        </Card>
      ) : null}
      {q.data?.map((g) => (
        <Pressable key={g.id} accessibilityRole="button" onPress={() => router.push({ pathname: '/grup/[id]', params: { id: g.id } })}>
          <Card style={styles.row}>
            <IconBox size={48} tone={g.myRole === 1 ? 'accent' : 'muted'}>
              <IconUsersGroup size={22} strokeWidth={1.75} color={g.myRole === 1 ? palette.nar : colors.text} />
            </IconBox>
            <View style={{ flex: 1, gap: 2 }}>
              <View style={styles.titleRow}>
                <Text variant="label" numberOfLines={1} style={{ flexShrink: 1 }}>
                  {g.name}
                </Text>
                {g.myRole === 1 ? (
                  <View style={[styles.tag, { backgroundColor: colors.border }]}>
                    <Text variant="caption" style={{ fontSize: 11 }}>
                      Sahibi
                    </Text>
                  </View>
                ) : null}
              </View>
              <Text variant="caption" tone="secondary">
                {g.memberCount} üye · {g.shareCount ?? 0} paylaşım
                {g.memberCount >= GROUP_MEMBER_LIMIT ? ' · dolu' : ''}
              </Text>
            </View>
            <IconChevronRight size={18} color={colors.textSecondary} />
          </Card>
        </Pressable>
      ))}
      <CreateGroupSheet visible={create} onClose={() => setCreate(false)} />
    </>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  content: { paddingHorizontal: spacing.xl, paddingTop: spacing.md, paddingBottom: TAB_BAR_SPACE, gap: spacing.lg },
  head: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  search: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, height: 52, paddingHorizontal: spacing.lg, borderRadius: radius.input, borderWidth: 1 },
  block: { gap: spacing.sm },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  listRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 60 },
  round: { width: 40, height: 40, borderRadius: 20, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  buttons: { flexDirection: 'row', gap: spacing.sm },
  titleRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  tag: { paddingHorizontal: 8, height: 20, borderRadius: radius.chip, justifyContent: 'center' },
});
