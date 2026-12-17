import { IconChevronLeft, IconInfoCircle, IconPlayerPauseFilled, IconPlayerPlayFilled, IconShare } from '@tabler/icons-react-native';
import { useQuery } from '@tanstack/react-query';
import * as Speech from 'expo-speech';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { learningApi, SUMMARY_RATIO, type SummaryLength } from '@/api/learning';
import { Card, IconButton, ProgressBar, Segmented, Text } from '@/components/ui';
import { estimateSeconds, mmss, splitSentences } from '@/lib/sentences';
import { ShareSheet, type ShareTarget } from '@/features/social/ShareSheet';
import { usePlayerStore } from '@/store/player';
import { palette, spacing, useTheme } from '@/theme';

/** 3.5 · Sesli özet — kısa %10, orta %20, detaylı %35 (TextRank). Cümleler ders notundan seçilir. */
export default function SummaryScreen() {
  const { docId, sectionId } = useLocalSearchParams<{ docId: string; sectionId: string }>();
  const { colors } = useTheme();
  const [length, setLength] = useState<SummaryLength>('Medium');
  const [playing, setPlaying] = useState(false);
  const [index, setIndex] = useState(-1);
  const [share, setShare] = useState<ShareTarget | null>(null);
  const rate = usePlayerStore((s) => s.rate);

  const section = useQuery({ queryKey: ['section', docId, sectionId], queryFn: () => learningApi.section(docId, sectionId) });
  const summary = useQuery({ queryKey: ['summary', docId, sectionId, length], queryFn: () => learningApi.summary(docId, sectionId, length) });
  const sentences = summary.data ? splitSentences(summary.data.content) : [];
  const total = sentences.reduce((a, s) => a + estimateSeconds(s, rate), 0);
  const elapsed = sentences.slice(0, Math.max(0, index)).reduce((a, s) => a + estimateSeconds(s, rate), 0);

  useEffect(() => {
    // Ana oynatıcı çalıyorsa özet başlarken duraklat.
    usePlayerStore.getState().pause();
    return () => void Speech.stop();
  }, []);

  useEffect(() => {
    Speech.stop();
    setPlaying(false);
    setIndex(-1);
  }, [length]);

  const speakFrom = (i: number) => {
    if (i >= sentences.length) {
      setPlaying(false);
      setIndex(-1);
      return;
    }
    setIndex(i);
    Speech.speak(sentences[i], { language: 'tr-TR', rate, onDone: () => speakFrom(i + 1), onError: () => (setPlaying(false), setIndex(-1)) });
  };

  const toggle = () => {
    if (playing) {
      Speech.stop();
      setPlaying(false);
    } else {
      setPlaying(true);
      speakFrom(Math.max(0, index));
    }
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <View style={{ flex: 1 }}>
          <Text variant="label" align="center">
            Sesli özet
          </Text>
          <Text variant="caption" tone="secondary" align="center" numberOfLines={1}>
            {section.data?.title ?? ''}
          </Text>
        </View>
        <IconButton label="Paylaş" onPress={() => setShare({ type: 1, id: sectionId, title: section.data?.title ?? 'Sesli özet', meta: `Sesli özet · ${({ Short: 'kısa', Medium: 'orta', Detailed: 'detaylı' } as const)[length]}` })}>
          <IconShare size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
      </View>

      <ScrollView overScrollMode="never" contentContainerStyle={styles.body}>
        <Segmented
          options={[
            { key: 'Short', label: 'Kısa' },
            { key: 'Medium', label: 'Orta' },
            { key: 'Detailed', label: 'Detaylı' },
          ]}
          value={length}
          onChange={setLength}
        />
        <Text variant="caption" tone="secondary">
          Bölümün %{Math.round(SUMMARY_RATIO[length] * 100)}'si · {mmss(total)}
        </Text>

        <Card style={styles.card}>
          {summary.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
          {sentences.map((s, i) => (
            <View key={i} style={i === index ? [styles.hl, { backgroundColor: colors.border }] : undefined}>
              <Text variant="body">{s}</Text>
            </View>
          ))}
        </Card>
        <View style={styles.note}>
          <IconInfoCircle size={16} strokeWidth={1.75} color={colors.textSecondary} />
          <Text variant="caption" tone="secondary">
            Cümleler ders notundan seçilir.
          </Text>
        </View>
      </ScrollView>

      <View style={[styles.bar, { backgroundColor: colors.surface, borderColor: colors.border }]}>
        <Pressable accessibilityRole="button" accessibilityLabel={playing ? 'Duraklat' : 'Özeti dinle'} onPress={toggle} disabled={!sentences.length} style={styles.barPlay}>
          {playing ? <IconPlayerPauseFilled size={22} color={palette.beyaz} /> : <IconPlayerPlayFilled size={22} color={palette.beyaz} />}
        </Pressable>
        <View style={{ flex: 1, gap: 6 }}>
          <Text variant="label">Özeti dinle</Text>
          <ProgressBar value={total ? elapsed / total : 0} height={4} />
        </View>
        <Text variant="caption" tone="secondary">
          {mmss(total)}
        </Text>
      </View>
      <ShareSheet target={share} onClose={() => setShare(null)} />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingBottom: 120, gap: spacing.md },
  card: { gap: spacing.md },
  hl: { borderRadius: 10, paddingHorizontal: spacing.sm, paddingVertical: 4, marginHorizontal: -spacing.sm },
  note: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs },
  bar: { position: 'absolute', left: spacing.lg, right: spacing.lg, bottom: spacing.xl, flexDirection: 'row', alignItems: 'center', gap: spacing.md, borderWidth: 1, borderRadius: 36, padding: spacing.md },
  barPlay: { width: 50, height: 50, borderRadius: 25, backgroundColor: palette.nar, alignItems: 'center', justifyContent: 'center' },
});
