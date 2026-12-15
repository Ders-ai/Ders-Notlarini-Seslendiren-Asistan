import { IconClock, IconPencil, IconStack2 } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { memo } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, View } from 'react-native';

import { studyApi, useDeckStats, useDecks, useDue, type FlashcardDeckListItemDto } from '@/api/study';
import { Button, Card, IconBox, ProgressBar, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

/** Tekrar tarihini kısa yazar: "bugün", "yarın", "3 gün sonra". */
export function dueLabel(iso: string | null | undefined) {
  if (!iso) return null;
  const days = Math.ceil((new Date(iso).getTime() - Date.now()) / 86_400_000);
  return days <= 0 ? 'bugün' : days === 1 ? 'yarın' : `${days} gün sonra`;
}

/** 4.1 · Kitaplık · Desteler. "Bugün tekrar zamanı" kutusu Leitner aralıklı tekrarından gelir (GET reviews/due). */
export function DecksTab() {
  const { colors } = useTheme();
  const decks = useDecks();
  const due = useDue();
  const qc = useQueryClient();
  const dueCount = due.data?.length ?? 0;
  const dueDecks = new Set(due.data?.map((c) => c.deckId)).size;

  const remove = (d: FlashcardDeckListItemDto) =>
    Alert.alert('Desteyi sil', `“${d.title}” ve içindeki ${d.cardCount} kart silinecek. Bu işlem geri alınamaz.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Sil',
        style: 'destructive',
        onPress: async () => {
          try {
            await studyApi.deleteDeck(d.id);
            qc.invalidateQueries({ queryKey: ['decks'] });
            qc.invalidateQueries({ queryKey: ['due'] });
          } catch (e) {
            Alert.alert('Deste silinemedi', e instanceof Error ? e.message : '');
          }
        },
      },
    ]);

  if (decks.isLoading) return <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} />;

  return (
    <View style={{ gap: spacing.md }}>
      {decks.data?.length ? (
        <View style={[styles.review, { backgroundColor: colors.inverse }]}>
          <View style={styles.row}>
            <IconClock size={14} color={colors.onInverseSecondary} />
            <Text variant="overline" style={{ color: colors.onInverseSecondary }}>
              BUGÜN TEKRAR ZAMANI
            </Text>
          </View>
          <Text variant="h2" style={{ color: colors.onInverse }}>
            {dueCount ? `${dueCount} kart seni bekliyor` : 'Bugünlük tekrar bitti'}
          </Text>
          <Text variant="caption" style={{ color: colors.onInverseSecondary }}>
            {dueCount ? `${dueDecks} desteden · yaklaşık ${Math.max(1, Math.round(dueCount / 3))} dk` : 'Yeni kartlar tekrar zamanı gelince burada görünür.'}
          </Text>
          {dueCount ? (
            <Button title="Tekrara başla" variant="danger" onPress={() => router.push({ pathname: '/deste/[id]', params: { id: 'tekrar' } })} style={{ marginTop: spacing.sm }} />
          ) : null}
        </View>
      ) : null}

      {decks.data?.length === 0 ? (
        <Card>
          <Text variant="label">Henüz deste yok</Text>
          <Text variant="caption" tone="secondary">
            Bir belgenin konu akışında bölüme dokun, "Bilgi kartı oluştur"u seç.
          </Text>
        </Card>
      ) : null}

      {decks.data?.map((d) => (
        <DeckCard key={d.id} deck={d} onLongPress={() => remove(d)} />
      ))}
      {decks.data?.length ? (
        <Text variant="caption" tone="secondary" align="center">
          Silmek için desteye basılı tut.
        </Text>
      ) : null}
    </View>
  );
}

const DeckCard = memo(function DeckCard({ deck: d, onLongPress }: { deck: FlashcardDeckListItemDto; onLongPress: () => void }) {
  const { colors } = useTheme();
  const stats = useDeckStats(d.id);
  const s = stats.data;
  const mastered = s ? s.masteredPercent / 100 : 0;
  const status = !s ? ' ' : s.dueNow ? `${s.dueNow} kart bugün` : s.nextDueAt ? `Sonraki tekrar ${dueLabel(s.nextDueAt)}` : 'Tekrar bekleyen yok';

  return (
    <Pressable accessibilityRole="button" accessibilityHint="Silmek için basılı tut" onPress={() => router.push({ pathname: '/deste/[id]', params: { id: d.id } })} onLongPress={onLongPress}>
      <Card style={{ gap: spacing.md }}>
        <View style={styles.row}>
          <IconBox size={44}>
            <IconStack2 size={20} strokeWidth={1.75} color={colors.textSecondary} />
          </IconBox>
          <View style={{ flex: 1 }}>
            <Text variant="label" numberOfLines={1}>
              {d.title}
            </Text>
            <Text variant="caption" tone="secondary" numberOfLines={1}>
              {d.copiedFrom ? `${d.copiedFrom}'den kopyalandı` : (d.subject ?? 'Bilgi kartı destesi')} · {d.cardCount} kart
            </Text>
          </View>
        </View>
        {d.reviewSuggested ? (
          <View style={[styles.tag, { backgroundColor: colors.border }]}>
            <IconPencil size={13} color={colors.text} />
            <Text variant="caption">{d.reviewSuggested} kartta düzenleme önerisi</Text>
          </View>
        ) : null}
        <View style={{ gap: spacing.xs }}>
          <ProgressBar value={mastered} />
          <View style={[styles.row, { justifyContent: 'space-between' }]}>
            <Text variant="caption" tone="secondary">
              %{s ? Math.round(s.masteredPercent) : 0} öğrenildi
            </Text>
            <Text variant="caption" tone={s?.dueNow ? 'accent' : 'secondary'}>
              {status}
            </Text>
          </View>
        </View>
      </Card>
    </Pressable>
  );
});

const styles = StyleSheet.create({
  review: { borderRadius: radius.card, padding: spacing.xl, gap: spacing.xs },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  tag: { flexDirection: 'row', alignItems: 'center', gap: 6, alignSelf: 'flex-start', paddingHorizontal: spacing.md, height: 28, borderRadius: radius.chip },
});
