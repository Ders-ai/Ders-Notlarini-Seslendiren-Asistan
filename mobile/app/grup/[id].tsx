import { IconChevronLeft, IconFileText, IconRefresh, IconShare, IconStack2, IconTarget } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Alert, Pressable, ScrollView, Share, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { GROUP_MEMBER_LIMIT, socialApi, useGroup } from '@/api/social';
import { Avatar, Button, Card, IconBox, IconButton, Text } from '@/components/ui';
import { timeAgo } from '@/lib/time';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

const SHOWN = 4;

/** 5.7 · Grup sayfası: davet kodu (yalnızca sahibi yeniler), üyeler ve grup paylaşımları. */
export default function GroupScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const qc = useQueryClient();
  const g = useGroup(id);
  const [busy, setBusy] = useState(false);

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
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
      </View>
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body}>
        <View style={{ gap: 4 }}>
          <Text variant="h1">{d.name}</Text>
          <Text tone="secondary">
            {d.members.length} / {GROUP_MEMBER_LIMIT} üye · Sahibi: {d.isOwner ? 'sen' : (owner?.fullName ?? '-')}
          </Text>
        </View>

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
          <View style={styles.members} accessibilityLabel={`${d.members.length} üye: ${d.members.map((m) => m.fullName).join(', ')}`}>
            {d.members.slice(0, SHOWN).map((m, i) => (
              <View key={m.userId} style={{ marginLeft: i ? -10 : 0 }}>
                <Avatar name={m.fullName} size={46} ring />
              </View>
            ))}
            {rest > 0 ? (
              <View style={[styles.more, { backgroundColor: colors.border, borderColor: colors.background }]}>
                <Text variant="label">+{rest}</Text>
              </View>
            ) : null}
          </View>
        </View>

        <View style={{ gap: spacing.sm }}>
          <Text variant="overline" tone="secondary">
            GRUP PAYLAŞIMLARI
          </Text>
          {d.shares?.length ? null : (
            <Text variant="caption" tone="secondary">
              Henüz paylaşım yok. Bir deste, test ya da özet paylaşırken "Grup"u seç.
            </Text>
          )}
          {d.shares?.map((s) => {
            const Icon = s.contentType === 1 ? IconFileText : s.contentType === 2 ? IconStack2 : IconTarget;
            return (
              <Card key={s.shareId} style={styles.share}>
                <IconBox size={44}>
                  <Icon size={20} strokeWidth={1.75} color={colors.text} />
                </IconBox>
                <View style={{ flex: 1 }}>
                  <Text variant="label" numberOfLines={1}>
                    {s.title}
                  </Text>
                  <Text variant="caption" tone="secondary">
                    {s.contentType === 1 ? 'Özet' : s.contentType === 2 ? 'Deste' : 'Test'} · {s.owner} · {timeAgo(s.createdAt, true).toLocaleLowerCase('tr-TR')}
                  </Text>
                </View>
              </Card>
            );
          })}
        </View>

        {d.isOwner ? <Button title="Grubu sil" variant="ghost" onPress={remove} /> : <Button title="Gruptan ayrıl" variant="ghost" onPress={leave} />}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl + spacing.md, gap: spacing.xl },
  code: { fontFamily: fonts.serif, fontSize: 34, lineHeight: 40, letterSpacing: 4 },
  codeActions: { flexDirection: 'row', gap: spacing.sm },
  codeBtn: { flexDirection: 'row', alignItems: 'center', gap: 6, height: 40, paddingHorizontal: spacing.lg, borderRadius: radius.chip },
  members: { flexDirection: 'row', alignItems: 'center' },
  more: { width: 46, height: 46, borderRadius: 23, borderWidth: 2, marginLeft: -10, alignItems: 'center', justifyContent: 'center' },
  share: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
});
