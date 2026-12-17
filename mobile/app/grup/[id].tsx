import { IconChevronLeft, IconRefresh, IconShare } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Alert, Pressable, ScrollView, Share, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { GROUP_MEMBER_LIMIT, socialApi, useGroup } from '@/api/social';
import { Avatar, Button, Card, IconButton, Segmented, Text } from '@/components/ui';
import { GroupChat } from '@/features/social/GroupChat';
import { GroupShares } from '@/features/social/GroupShares';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

const SHOWN = 6;
type Tab = 'chat' | 'shares' | 'info';
const TABS: { key: Tab; label: string }[] = [
  { key: 'chat', label: 'Sohbet' },
  { key: 'shares', label: 'Paylaşımlar' },
  { key: 'info', label: 'Grup' },
];

/** 5.7 · Grup sayfası: sohbet, gruba yapılan paylaşımlar ve grup bilgisi (davet kodu, üyeler). */
export default function GroupScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const qc = useQueryClient();
  const g = useGroup(id);
  const [busy, setBusy] = useState(false);
  const [tab, setTab] = useState<Tab>('chat');

  if (!g.data)
    return (
      <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
        {g.isError ? (
          <View style={{ padding: spacing.xl, gap: spacing.md }}>
            <Text variant="h2">Grup açılamadı</Text>
            <Button title="Geri dön" onPress={() => router.back()} />
          </View>
        ) : (
          <ActivityIndicator color={palette.nar} style={{ marginTop: 80 }} />
        )}
      </SafeAreaView>
    );

  const d = g.data;
  const owner = d.members.find((m) => m.role === 1);
  const rest = d.members.length - SHOWN;

  const regenerate = () =>
    Alert.alert('Kodu yenile', 'Eski kod artık çalışmaz. Yeni kodu tekrar paylaşman gerekir.', [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Yenile',
        onPress: async () => {
          setBusy(true);
          try {
            await socialApi.regenerateCode(d.id);
            await qc.invalidateQueries({ queryKey: ['group', d.id] });
          } catch (e) {
            Alert.alert('Kod yenilenemedi', e instanceof Error ? e.message : '');
          } finally {
            setBusy(false);
          }
        },
      },
    ]);

  const leave = () =>
    Alert.alert('Gruptan ayrıl', `${d.name} grubundan ayrılmak istiyor musun?`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Ayrıl',
        style: 'destructive',
        onPress: async () => {
          try {
            await socialApi.leave(d.id);
            qc.invalidateQueries({ queryKey: ['groups'] });
            router.back();
          } catch (e) {
            Alert.alert('Ayrılamadın', e instanceof Error ? e.message : '');
          }
        },
      },
    ]);

  const remove = () =>
    Alert.alert('Grubu sil', `${d.name} silinecek ve tüm üyeler gruptan çıkacak. Gruba yapılan paylaşımlar "Özel" olur. Bu işlem geri alınamaz.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Grubu sil',
        style: 'destructive',
        onPress: async () => {
          try {
            await socialApi.deleteGroup(d.id);
            qc.invalidateQueries({ queryKey: ['groups'] });
            router.back();
          } catch (e) {
            Alert.alert('Silinemedi', e instanceof Error ? e.message : '');
          }
        },
      },
    ]);

  return (
    <SafeAreaView edges={['top', 'left', 'right', 'bottom']} style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <View style={{ flex: 1 }}>
          <Text variant="h3" numberOfLines={1}>
            {d.name}
          </Text>
          <Text variant="caption" tone="secondary" numberOfLines={1}>
            {d.members.length} üye · {d.members.slice(0, 3).map((m) => m.fullName.split(' ')[0]).join(', ')}
            {d.members.length > 3 ? '…' : ''}
          </Text>
        </View>
      </View>
      <View style={styles.tabs}>
        <Segmented options={TABS} value={tab} onChange={setTab} />
      </View>

      {tab === 'chat' ? <GroupChat groupId={d.id} isOwner={d.isOwner} /> : null}
      {tab === 'shares' ? <GroupShares groupId={d.id} groupName={d.name} /> : null}
      {tab === 'info' ? (
        <ScrollView overScrollMode="never" contentContainerStyle={styles.body}>
          <Text tone="secondary">
            {d.members.length} / {GROUP_MEMBER_LIMIT} üye · Sahibi: {d.isOwner ? 'sen' : (owner?.fullName ?? '-')}
          </Text>

          <Card style={{ gap: spacing.md, backgroundColor: colors.inverse, borderColor: colors.inverse }}>
            <Text variant="overline" style={{ color: colors.onInverseSecondary }}>
              DAVET KODU
            </Text>
            <Text selectable accessibilityLabel={`Davet kodu ${d.inviteCode.split('').join(' ')}`} style={[styles.code, { color: colors.onInverse }]}>
              {d.inviteCode}
            </Text>
            <View style={styles.codeActions}>
              <Pressable
                accessibilityRole="button"
                onPress={() => Share.share({ message: `DersAI'de "${d.name}" grubuna katıl! Davet kodu: ${d.inviteCode}` })}
                style={[styles.codeBtn, { backgroundColor: colors.onInverse }]}
              >
                <IconShare size={16} color={colors.inverse} />
                <Text variant="label" style={{ color: colors.inverse }}>
                  Paylaş
                </Text>
              </Pressable>
              {d.isOwner ? (
                <Pressable accessibilityRole="button" disabled={busy} onPress={regenerate} style={[styles.codeBtn, { borderWidth: 1, borderColor: colors.onInverseSecondary }]}>
                  {busy ? <ActivityIndicator color={colors.onInverse} /> : <IconRefresh size={16} color={colors.onInverse} />}
                  <Text variant="label" style={{ color: colors.onInverse }}>
                    Kodu yenile
                  </Text>
                </Pressable>
              ) : null}
            </View>
          </Card>

          <View style={{ gap: spacing.sm }}>
            <Text variant="overline" tone="secondary">
              ÜYELER
            </Text>
            {d.members.slice(0, SHOWN).map((m) => (
              <View key={m.userId} style={styles.member}>
                <Avatar name={m.fullName} size={40} />
                <Text variant="label" style={{ flex: 1 }} numberOfLines={1}>
                  {m.fullName}
                </Text>
                {m.role === 1 ? (
                  <Text variant="caption" tone="accent">
                    Grup sahibi
                  </Text>
                ) : null}
              </View>
            ))}
            {rest > 0 ? (
              <Text variant="caption" tone="secondary">
                ve {rest} üye daha
              </Text>
            ) : null}
          </View>

          {d.isOwner ? <Button title="Grubu sil" variant="ghost" onPress={remove} /> : <Button title="Gruptan ayrıl" variant="ghost" onPress={leave} />}
        </ScrollView>
      ) : null}
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  tabs: { paddingHorizontal: spacing.xl, paddingBottom: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingTop: spacing.md, paddingBottom: spacing.xxl + spacing.md, gap: spacing.xl },
  member: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 48 },
  code: { fontFamily: fonts.serif, fontSize: 34, lineHeight: 40, letterSpacing: 4 },
  codeActions: { flexDirection: 'row', gap: spacing.sm },
  codeBtn: { flexDirection: 'row', alignItems: 'center', gap: 6, height: 40, paddingHorizontal: spacing.lg, borderRadius: radius.chip },
});
