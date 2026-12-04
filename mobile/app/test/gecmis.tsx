import { IconChevronLeft, IconTarget } from '@tabler/icons-react-native';
import { router, useLocalSearchParams } from 'expo-router';
import { ActivityIndicator, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useQuizHistory } from '@/api/study';
import { Card, IconBox, IconButton, Text } from '@/components/ui';
import { fonts, palette, spacing, useTheme } from '@/theme';

const fmt = (iso: string) => new Date(iso).toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' });

/** 4.8 · Başarı geçmişi (GET quizzes/{id}/attempts). */
export default function HistoryScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const h = useQuizHistory(id);
  const list = h.data ?? [];
  const chrono = [...list].reverse().slice(-6);
  const avg = list.length ? Math.round(list.reduce((a, x) => a + x.score, 0) / list.length) : 0;
  const best = list.length ? Math.max(...list.map((x) => x.score)) : 0;

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <View style={{ flex: 1 }}>
          <Text variant="label" align="center">
            Başarı geçmişi
          </Text>
          <Text variant="caption" tone="secondary" align="center" numberOfLines={1}>
            {list[0]?.quizTitle ?? ''}
          </Text>
        </View>
        <View style={{ width: 46 }} />
      </View>

      {h.isLoading ? (
        <ActivityIndicator color={palette.nar} style={{ marginTop: 60 }} />
      ) : (
        <ScrollView overScrollMode="never" contentContainerStyle={styles.body}>
          <Card style={{ gap: spacing.lg }}>
            <View style={styles.stats}>
              <View>
                <Text variant="caption" tone="secondary">
                  Ortalama
                </Text>
                <Text style={[styles.big, { color: colors.text }]}>%{avg}</Text>
              </View>
              <View style={{ alignItems: 'flex-end' }}>
                <Text variant="caption" tone="secondary">
                  En yüksek
                </Text>
                <Text style={[styles.big, { color: palette.nar }]}>%{best}</Text>
              </View>
            </View>
            <View style={styles.chart} accessibilityLabel={`Son ${chrono.length} denemenin puanları`}>
              {chrono.map((x, i) => (
                <View key={x.attemptId} style={styles.barCol}>
                  <View style={[styles.bar, { height: `${Math.max(8, x.score)}%`, backgroundColor: i === chrono.length - 1 ? palette.nar : colors.border }]} />
                  <Text variant="caption" tone="secondary" style={{ fontSize: 11 }}>
                    {i === chrono.length - 1 ? 'Son' : fmt(x.completedAt)}
                  </Text>
                </View>
              ))}
            </View>
          </Card>

          {list.map((x) => (
            <View key={x.attemptId} style={styles.row}>
              <IconBox size={44}>
                <IconTarget size={20} strokeWidth={1.75} color={colors.textSecondary} />
              </IconBox>
              <View style={{ flex: 1 }}>
                <Text variant="label">{fmt(x.completedAt)}</Text>
                <Text variant="caption" tone="secondary">
                  {x.correctCount} / {x.totalQuestions} doğru
                </Text>
              </View>
              <Text variant="h3">%{x.score}</Text>
            </View>
          ))}
        </ScrollView>
      )}
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { padding: spacing.xl, gap: spacing.md },
  stats: { flexDirection: 'row', justifyContent: 'space-between' },
  big: { fontFamily: fonts.serif, fontSize: 36, lineHeight: 42 },
  chart: { flexDirection: 'row', alignItems: 'flex-end', gap: spacing.sm, height: 140 },
  barCol: { flex: 1, height: '100%', justifyContent: 'flex-end', alignItems: 'center', gap: 4 },
  bar: { width: '100%', borderTopLeftRadius: 8, borderTopRightRadius: 8, borderBottomLeftRadius: 3, borderBottomRightRadius: 3 },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 56 },
});
