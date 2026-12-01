import { IconClock, IconPencil, IconStack2 } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { useDecks } from '@/api/study';
import { Button, Card, IconBox, ProgressBar, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

/** 4.1 · Kitaplık · Desteler. Tekrar zamanı kutusu Leitner sistemi içindir (7. raporda 8. hafta). */
export function DecksTab() {
  const { colors } = useTheme();
  const decks = useDecks();
  const due = (decks.data ?? []).reduce((a, d) => a + (d.cardCount - (d.known ?? 0)), 0);
  const first = decks.data?.[0];

  if (decks.isLoading) return <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} />;

  return (
    <View style={{ gap: spacing.md }}>
      {first ? (
        <View style={[styles.review, { backgroundColor: colors.inverse }]}>
          <View style={styles.row}>
            <IconClock size={14} color={colors.onInverseSecondary} />
            <Text variant="overline" style={{ color: colors.onInverseSecondary }}>
              BUGÜN TEKRAR ZAMANI
            </Text>
          </View>
          <Text variant="h2" style={{ color: colors.onInverse }}>
            {due} kart seni bekliyor
          </Text>
          <Text variant="caption" style={{ color: colors.onInverseSecondary }}>
            {decks.data?.length} desteden · yaklaşık {Math.max(1, Math.round(due / 2))} dk
          </Text>
          <Button title="Tekrara başla" variant="danger" onPress={() => router.push({ pathname: '/deste/[id]', params: { id: first.id } })} style={{ marginTop: spacing.sm }} />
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
        <Pressable key={d.id} accessibilityRole="button" onPress={() => router.push({ pathname: '/deste/[id]', params: { id: d.id } })}>
          <Card style={{ gap: spacing.md }}>
            <View style={styles.row}>
              <IconBox size={44}>
                <IconStack2 size={20} strokeWidth={1.75} color={colors.textSecondary} />
              </IconBox>
              <View style={{ flex: 1 }}>
                <Text variant="label" numberOfLines={1}>
                  {d.title}
                </Text>
                <Text variant="caption" tone="secondary">
                  {d.copiedFrom ? `${d.copiedFrom}'den kopyalandı` : d.subject} · {d.cardCount} kart
                </Text>
              </View>
            </View>
            {d.reviewSuggested ? (
              <View style={[styles.tag, { backgroundColor: colors.border }]}>
                <IconPencil size={13} color={colors.text} />
                <Text variant="caption">{d.reviewSuggested} kartta düzenleme önerisi</Text>
              </View>
            ) : (
              <View style={styles.row}>
                <View style={{ flex: 1 }}>
                  <ProgressBar value={d.cardCount ? (d.known ?? 0) / d.cardCount : 0} />
                </View>
                <Text variant="caption" tone="secondary">
                  %{d.cardCount ? Math.round(((d.known ?? 0) / d.cardCount) * 100) : 0} biliniyor
                </Text>
              </View>
            )}
          </Card>
        </Pressable>
      ))}
    </View>
  );
}

const styles = StyleSheet.create({
  review: { borderRadius: radius.card, padding: spacing.xl, gap: spacing.xs },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  tag: { flexDirection: 'row', alignItems: 'center', gap: 6, alignSelf: 'flex-start', paddingHorizontal: spacing.md, height: 28, borderRadius: radius.chip },
});
