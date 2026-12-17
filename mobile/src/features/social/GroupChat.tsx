import { IconSend } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { memo, useMemo, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, KeyboardAvoidingView, Platform, Pressable, StyleSheet, TextInput, View } from 'react-native';

import { apiConfig } from '@/api/config';
import {
  addGroupMessage,
  GROUP_MESSAGE_MAX,
  groupMessagesKey,
  removeGroupMessage,
  socialApi,
  useGroupMessages,
  type GroupMessageDto,
  type GroupMessagesData,
} from '@/api/social';
import { Text } from '@/components/ui';
import { useAuthStore } from '@/store/auth';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

const clock = (iso: string) => new Date(iso).toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
const dayKey = (iso: string) => new Date(iso).toDateString();
function dayLabel(iso: string) {
  const d = new Date(iso);
  const today = new Date();
  const yesterday = new Date(Date.now() - 86_400_000);
  if (d.toDateString() === today.toDateString()) return 'Bugün';
  if (d.toDateString() === yesterday.toDateString()) return 'Dün';
  return d.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long' });
}

type Row = { m: GroupMessageDto; mine: boolean; showName: boolean; day: string | null };

/**
 * 5.7 · Grup sohbeti. Liste ters çevrilmiştir (en yeni altta); yukarı kaydırınca eski mesajlar yüklenir.
 * Gönderilen mesaj hemen ekranda "gönderiliyor" olarak görünür, sunucu onaylayınca kesinleşir.
 * Kendi mesajını ya da (grup sahibiysen) herhangi bir mesajı basılı tutarak silebilirsin.
 */
export function GroupChat({ groupId, isOwner }: { groupId: string; isOwner: boolean }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const me = useAuthStore((s) => s.user?.id);
  const q = useGroupMessages(groupId);
  const [text, setText] = useState('');
  const isMine = (m: GroupMessageDto) => m.sender.id === me || (apiConfig.useMock && m.sender.id === 'me');

  // Sayfalar: ilk sayfa en yeni. Ters listede en yeni mesaj başta olmalı.
  const rows = useMemo<Row[]>(() => {
    const chrono = [...(q.data?.pages ?? [])].reverse().flatMap((p) => p.items);
    const out: Row[] = chrono.map((m, i) => {
      const prev = chrono[i - 1];
      const newDay = !prev || dayKey(prev.createdAt) !== dayKey(m.createdAt);
      return { m, mine: isMine(m), showName: newDay || prev?.sender.id !== m.sender.id, day: newDay ? dayLabel(m.createdAt) : null };
    });
    return out.reverse();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [q.data, me]);

  const update = (fn: (d: GroupMessagesData | undefined) => GroupMessagesData | undefined) =>
    qc.setQueryData<GroupMessagesData>(groupMessagesKey(groupId), fn);

  const send = async () => {
    const t = text.trim();
    if (!t) return;
    setText('');
    const tempId = `tmp-${Date.now()}`;
    const temp: GroupMessageDto = { id: tempId, groupId, sender: { id: me ?? 'me', displayName: 'Sen' }, text: t, createdAt: new Date().toISOString(), pending: true };
    update((d) => addGroupMessage(d, temp));
    try {
      const real = await socialApi.sendGroupMessage(groupId, t);
      update((d) => addGroupMessage(d, real, tempId));
    } catch (e) {
      update((d) => removeGroupMessage(d, tempId));
      setText(t);
      Alert.alert('Mesaj gönderilemedi', e instanceof Error ? e.message : '');
    }
  };

  const askDelete = (m: GroupMessageDto, mine: boolean) => {
    if (m.pending || (!mine && !isOwner)) return;
    Alert.alert('Mesajı sil', mine ? 'Mesajın gruptaki herkes için silinecek.' : `${m.sender.displayName} adlı üyenin mesajı silinecek.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Sil',
        style: 'destructive',
        onPress: async () => {
          try {
            await socialApi.deleteGroupMessage(groupId, m.id);
            update((d) => removeGroupMessage(d, m.id));
          } catch (e) {
            Alert.alert('Silinemedi', e instanceof Error ? e.message : '');
          }
        },
      },
    ]);
  };

  return (
    <KeyboardAvoidingView style={{ flex: 1 }} behavior={Platform.OS === 'ios' ? 'padding' : undefined} keyboardVerticalOffset={Platform.OS === 'ios' ? 90 : 0}>
      {q.isLoading ? (
        <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} />
      ) : rows.length === 0 ? (
        // Boş durum ters çevrilmiş listenin dışında gösterilir (Android ters listede yazıyı ayna gibi çevirir).
        <View style={styles.empty}>
          <Text variant="h3" align="center">
            Sohbeti başlat
          </Text>
          <Text tone="secondary" align="center">
            Grubundaki herkes yazdığını anında görür. Çalışma planı yapın, soru sorun. 👋
          </Text>
        </View>
      ) : (
        <FlatList
          inverted
          overScrollMode="never"
          data={rows}
          keyExtractor={(r) => r.m.id}
          contentContainerStyle={styles.list}
          onEndReachedThreshold={0.3}
          onEndReached={() => q.hasNextPage && !q.isFetchingNextPage && void q.fetchNextPage()}
          ListFooterComponent={q.isFetchingNextPage ? <ActivityIndicator color={palette.nar} style={{ marginVertical: spacing.md }} /> : undefined}
          renderItem={({ item }) => <Bubble row={item} onLongPress={() => askDelete(item.m, item.mine)} />}
        />
      )}

      <View style={[styles.bar, { borderTopColor: colors.border, backgroundColor: colors.background }]}>
        <TextInput
          value={text}
          onChangeText={setText}
          placeholder="Mesaj yaz"
          placeholderTextColor={colors.textSecondary}
          multiline
          maxLength={GROUP_MESSAGE_MAX}
          accessibilityLabel="Mesaj"
          style={[styles.input, { backgroundColor: colors.surface, borderColor: colors.border, color: colors.text }]}
        />
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="Gönder"
          disabled={!text.trim()}
          onPress={send}
          style={[styles.send, { backgroundColor: palette.nar, opacity: text.trim() ? 1 : 0.4 }]}
        >
          <IconSend size={20} color={palette.beyaz} />
        </Pressable>
      </View>
    </KeyboardAvoidingView>
  );
}

const Bubble = memo(function Bubble({ row, onLongPress }: { row: Row; onLongPress: () => void }) {
  const { colors } = useTheme();
  const { m, mine, showName, day } = row;
  return (
    <View>
      {day ? (
        <View style={styles.dayWrap}>
          <Text variant="caption" tone="secondary" style={[styles.day, { backgroundColor: colors.border }]}>
            {day}
          </Text>
        </View>
      ) : null}
      <View style={[styles.row, mine ? styles.rowMine : null, showName ? { marginTop: spacing.sm } : null]}>
        <Pressable
          onLongPress={onLongPress}
          delayLongPress={350}
          accessibilityLabel={`${mine ? 'Sen' : m.sender.displayName}: ${m.text}, ${clock(m.createdAt)}`}
          style={[
            styles.bubble,
            mine
              ? { backgroundColor: colors.inverse, borderBottomRightRadius: 6 }
              : { backgroundColor: colors.surface, borderColor: colors.border, borderWidth: 1, borderBottomLeftRadius: 6 },
            m.pending ? { opacity: 0.6 } : null,
          ]}
        >
          {!mine && showName ? (
            <Text variant="caption" style={{ color: palette.nar, fontFamily: fonts.semibold }}>
              {m.sender.displayName}
            </Text>
          ) : null}
          <Text variant="body" selectable style={{ color: mine ? colors.onInverse : colors.text }}>
            {m.text}
          </Text>
          <Text variant="caption" style={[styles.time, { color: mine ? colors.onInverseSecondary : colors.textSecondary }]}>
            {m.pending ? 'gönderiliyor…' : clock(m.createdAt)}
          </Text>
        </Pressable>
      </View>
    </View>
  );
});

const styles = StyleSheet.create({
  list: { paddingHorizontal: spacing.xl, paddingVertical: spacing.md, gap: 4, flexGrow: 1 },
  empty: { flex: 1, justifyContent: 'center', gap: spacing.sm, paddingHorizontal: spacing.xl },
  row: { flexDirection: 'row', justifyContent: 'flex-start' },
  rowMine: { justifyContent: 'flex-end' },
  bubble: { maxWidth: '82%', borderRadius: 18, paddingHorizontal: spacing.md, paddingVertical: spacing.sm, gap: 2 },
  time: { alignSelf: 'flex-end', fontSize: 11, lineHeight: 14 },
  dayWrap: { alignItems: 'center', marginVertical: spacing.md },
  day: { paddingHorizontal: spacing.md, paddingVertical: 2, borderRadius: radius.chip, overflow: 'hidden' },
  bar: { flexDirection: 'row', alignItems: 'flex-end', gap: spacing.sm, paddingHorizontal: spacing.xl, paddingTop: spacing.sm, paddingBottom: spacing.md, borderTopWidth: StyleSheet.hairlineWidth },
  input: { flex: 1, minHeight: 46, maxHeight: 120, borderWidth: 1, borderRadius: 23, paddingHorizontal: spacing.lg, paddingTop: 12, paddingBottom: 12, fontFamily: fonts.regular, fontSize: 16 },
  send: { width: 46, height: 46, borderRadius: 23, alignItems: 'center', justifyContent: 'center' },
});
