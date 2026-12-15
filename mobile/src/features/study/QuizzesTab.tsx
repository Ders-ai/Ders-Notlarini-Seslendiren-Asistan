import { IconLoader2, IconPlayerPlay, IconTarget } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { useQuizzes } from '@/api/study';
import { Card, Chip, IconBox, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

type F = 'all' | 'ready' | 'done';

/** 4.9 · Kitaplık · Testler (GET quizzes). Hazırlanan testler birkaç saniyede bir yenilenir. */
export function QuizzesTab() {
  const { colors } = useTheme();
  const q = useQuizzes();
  const [f, setF] = useState<F>('all');
  const list = (q.data ?? []).filter((x) => (f === 'all' ? true : f === 'ready' ? x.attempts === 0 : x.attempts > 0));

  if (q.isLoading) return <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} />;

  return (
    <View style={{ gap: spacing.md }}>
      <View style={styles.chips}>
        <Chip label={`Tümü · ${q.data?.length ?? 0}`} active={f === 'all'} onPress={() => setF('all')} />
        <Chip label="Hazır" active={f === 'ready'} onPress={() => setF('ready')} />
        <Chip label="Çözülen" active={f === 'done'} onPress={() => setF('done')} />
      </View>
      {list.map((x) => (
        <Pressable key={x.id} accessibilityRole="button" onPress={() => router.push({ pathname: '/test/[id]', params: { id: x.id } })}>
          <Card style={{ gap: spacing.md }}>
            <View style={styles.row}>
              <IconBox size={44}>
                {x.status === 0 ? <IconLoader2 size={20} color={colors.textSecondary} /> : <IconTarget size={20} strokeWidth={1.75} color={colors.textSecondary} />}
              </IconBox>
              <View style={{ flex: 1 }}>
                <Text variant="label" numberOfLines={1}>
                  {x.title}
                </Text>
                <Text variant="caption" tone="secondary">
                  {x.status === 0 ? 'Sorular hazırlanıyor…' : x.status === 2 ? 'Sorular üretilemedi · yeniden dene' : `${x.subject} · ${x.attempts ? `${x.attempts} deneme` : `${x.questionCount} soru`}`}
                </Text>
              </View>
              {x.lastScore != null ? <Text variant="h3">%{x.lastScore}</Text> : null}
            </View>
            {x.status === 1 ? (
              <View style={[styles.row, { justifyContent: 'space-between' }]}>
                {x.attempts === 0 ? (
                  <View style={[styles.tag, { backgroundColor: colors.primary }]}>
                    <Text variant="caption" style={{ color: colors.onPrimary }}>
                      Hazır
                    </Text>
                  </View>
                ) : (
                  <View style={[styles.tag, { backgroundColor: colors.border }]}>
                    <Text variant="caption">{x.createdAt ? new Date(x.createdAt).toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' }) : 'Çözüldü'}</Text>
                  </View>
                )}
                {x.attempts ? (
                  <Pressable accessibilityRole="link" hitSlop={8} onPress={() => router.push({ pathname: '/test/gecmis', params: { id: x.id } })}>
                    <Text variant="label" tone="accent">
                      Başarı geçmişi
                    </Text>
                  </Pressable>
                ) : (
                  <View style={styles.row}>
                    <IconPlayerPlay size={14} color={colors.text} />
                    <Text variant="label">Teste başla</Text>
                  </View>
                )}
              </View>
            ) : null}
          </Card>
        </Pressable>
      ))}
    </View>
  );
}

const styles = StyleSheet.create({
  chips: { flexDirection: 'row', gap: spacing.sm },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  tag: { paddingHorizontal: spacing.md, height: 28, borderRadius: radius.chip, justifyContent: 'center' },
});
