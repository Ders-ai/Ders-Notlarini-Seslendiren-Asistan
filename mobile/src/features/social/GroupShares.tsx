import { IconPlus, IconStack2, IconTarget } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import * as Speech from 'expo-speech';
import { router } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, Pressable, RefreshControl, StyleSheet, View } from 'react-native';

import { ContentType, feedItemSpeechText, Privacy, socialApi, useGroupShares, type FeedItemDto, type SharedContentType } from '@/api/social';
import { useDecks, useQuizzes } from '@/api/study';
import { Button, Card, IconBox, Sheet, Text } from '@/components/ui';
import { FeedCard } from '@/features/social/FeedCard';
import { speakText } from '@/lib/speak';
import { usePlayerStore } from '@/store/player';
import { palette, spacing, useTheme } from '@/theme';

/**
 * 5.7 · Grup paylaşımları (GET groups/{id}/shares). Kartlar akıştakiyle aynıdır: dinle, kitaplığa ekle, şikâyet et.
 * "Gruba paylaş" ile kendi destelerinden ya da testlerinden birini bu gruba paylaşırsın.
 */
export function GroupShares({ groupId, groupName }: { groupId: string; groupName: string }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const shares = useGroupShares(groupId);
  const rate = usePlayerStore((s) => s.rate);
  const [speaking, setSpeaking] = useState<string | null>(null);
  const [picker, setPicker] = useState(false);

  useEffect(() => () => void Speech.stop(), []);

  const add = useCallback(
    async (item: FeedItemDto) => {
      try {
        const r = await socialApi.copy(item.shareId);
        qc.invalidateQueries({ queryKey: [item.contentType === 2 ? 'decks' : item.contentType === 3 ? 'quizzes' : 'documents'] });
        Alert.alert('Eklendi', r.message);
      } catch (e) {
        Alert.alert('Eklenemedi', e instanceof Error ? e.message : '');
        throw e;
      }
    },
    [qc],
  );

  const listen = useCallback(
    (it: FeedItemDto) => {
      Speech.stop();
      if (speaking === it.shareId) return setSpeaking(null);
      setSpeaking(it.shareId);
      feedItemSpeechText(it)
        .then((text) => speakText(text, { language: 'tr-TR', rate, onDone: () => setSpeaking(null), onStopped: () => setSpeaking(null) }))
        .catch(() => {
          setSpeaking(null);
          Alert.alert('Dinlenemedi', 'İçerik alınamadı. Bağlantınızı kontrol edip tekrar deneyin.');
        });
    },
    [speaking, rate],
  );

  const more = useCallback((it: FeedItemDto) => {
    Alert.alert(it.title, undefined, [
      { text: 'İçeriği şikâyet et', style: 'destructive', onPress: () => router.push({ pathname: '/sikayet', params: { shareId: it.shareId, title: it.title, owner: it.owner.displayName } }) },
      { text: 'Vazgeç', style: 'cancel' },
    ]);
  }, []);

  return (
    <>
      <FlatList
        overScrollMode="never"
        data={shares.data ?? []}
        keyExtractor={(i) => i.shareId}
        contentContainerStyle={styles.list}
        refreshControl={<RefreshControl refreshing={shares.isRefetching} onRefresh={() => void shares.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}
        ListHeaderComponent={<Button title="Gruba paylaş" icon={<IconPlus size={18} color={colors.onPrimary} />} onPress={() => setPicker(true)} />}
        ListEmptyComponent={
          shares.isLoading ? (
            <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} />
          ) : (
            <Card style={{ gap: spacing.xs }}>
              <Text variant="label">Henüz paylaşım yok</Text>
              <Text variant="caption" tone="secondary">
                Bir desteyi ya da testi bu gruba paylaş; üyeler dinleyip kendi kitaplıklarına ekleyebilir.
              </Text>
            </Card>
          )
        }
        renderItem={({ item }) => <FeedCard item={item} onListen={listen} onAdd={add} onMore={more} />}
      />
      <SharePicker
        visible={picker}
        groupName={groupName}
        onClose={() => setPicker(false)}
        onPick={async (type, id) => {
          try {
            await socialApi.share(type, id, Privacy.Group, groupId);
            setPicker(false);
            qc.invalidateQueries({ queryKey: ['groupShares', groupId] });
            qc.invalidateQueries({ queryKey: ['feed'] });
            qc.invalidateQueries({ queryKey: ['myShares'] });
          } catch (e) {
            Alert.alert('Paylaşılamadı', e instanceof Error ? e.message : '');
          }
        }}
      />
    </>
  );
}

/** Kendi destelerin ve hazır testlerin; birine dokununca gruba paylaşılır. */
function SharePicker({ visible, groupName, onClose, onPick }: { visible: boolean; groupName: string; onClose: () => void; onPick: (type: SharedContentType, id: string) => Promise<void> }) {
  const { colors } = useTheme();
  const decks = useDecks();
  const quizzes = useQuizzes();
  const [busy, setBusy] = useState<string | null>(null);
  const items = [
    ...(decks.data ?? []).map((d) => ({ type: ContentType.FlashcardDeck as SharedContentType, id: d.id, title: d.title, meta: `Deste · ${d.cardCount} kart` })),
    ...(quizzes.data ?? []).filter((q) => q.status === 1).map((q) => ({ type: ContentType.Quiz as SharedContentType, id: q.id, title: q.title, meta: `Test · ${q.questionCount} soru` })),
  ];

  return (
    <Sheet visible={visible} onClose={onClose}>
      <Text variant="h2">Gruba paylaş</Text>
      <Text tone="secondary">{groupName} üyeleri görebilir.</Text>
      {decks.isLoading || quizzes.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
      {!decks.isLoading && !quizzes.isLoading && items.length === 0 ? (
        <Text variant="caption" tone="secondary">
          Paylaşılacak deste ya da test yok. Bir belgenin bölümünden bilgi kartı ya da test oluştur.
        </Text>
      ) : null}
      <View style={{ gap: spacing.sm }}>
        {items.slice(0, 12).map((it) => (
          <Pressable
            key={`${it.type}-${it.id}`}
            accessibilityRole="button"
            disabled={!!busy}
            onPress={async () => {
              setBusy(it.id);
              await onPick(it.type, it.id);
              setBusy(null);
            }}
            style={[styles.pick, { borderColor: colors.border }]}
          >
            <IconBox size={40}>{it.type === ContentType.Quiz ? <IconTarget size={18} color={colors.text} /> : <IconStack2 size={18} color={colors.text} />}</IconBox>
            <View style={{ flex: 1 }}>
              <Text variant="label" numberOfLines={1}>
                {it.title}
              </Text>
              <Text variant="caption" tone="secondary">
                {it.meta}
              </Text>
            </View>
            {busy === it.id ? <ActivityIndicator color={palette.nar} /> : null}
          </Pressable>
        ))}
      </View>
    </Sheet>
  );
}

const styles = StyleSheet.create({
  list: { paddingHorizontal: spacing.xl, paddingTop: spacing.md, paddingBottom: spacing.xxl, gap: spacing.md },
  pick: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, padding: spacing.sm, borderWidth: 1, borderRadius: 16 },
});
