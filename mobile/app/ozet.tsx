import { IconChevronLeft, IconInfoCircle, IconPlayerPauseFilled, IconPlayerPlayFilled, IconShare } from '@tabler/icons-react-native';
import { useQuery } from '@tanstack/react-query';
import { useAudioPlayer, useAudioPlayerStatus } from 'expo-audio';
import * as Speech from 'expo-speech';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { learningApi, type SummaryLength } from '@/api/learning';
import { Button, Card, IconButton, ProgressBar, Segmented, Text } from '@/components/ui';
import { estimateSeconds, mmss, splitSentences } from '@/lib/sentences';
import { resolveSummaryPlayback, summarySentenceAt, type SummaryPlayback } from '@/lib/summaryAudio';
import { ShareSheet, type ShareTarget } from '@/features/social/ShareSheet';
import { usePlayerStore } from '@/store/player';
import { palette, spacing, useTheme } from '@/theme';

const LENGTH_LABEL = { Short: 'Kısa', Medium: 'Orta', Detailed: 'Detaylı' } as const;
/** Sunucu sesi bu sürede yüklenmezse telefonun sesine dönülür. */
const AUDIO_LOAD_TIMEOUT_MS = 10_000;

/**
 * 3.5 · Sesli özet. Özet sunucuda Groq ile yalnızca bölüm metninden hazırlanır (her cümle kaynak alıntısıyla
 * doğrulanır); Groq kullanılamazsa TextRank özeti gelir. Ses sunucudan (GET /summaries/{id}/audio, Piper) çalınır,
 * alınamazsa cihazın Türkçe sesiyle (expo-speech) okunur.
 */
export default function SummaryScreen() {
  const { docId, sectionId } = useLocalSearchParams<{ docId: string; sectionId: string }>();
  const { colors } = useTheme();
  const [length, setLength] = useState<SummaryLength>('Medium');
  const [playing, setPlaying] = useState(false);
  const [index, setIndex] = useState(-1);
  const [share, setShare] = useState<ShareTarget | null>(null);
  const [playback, setPlayback] = useState<SummaryPlayback | null>(null);
  const [audioLoading, setAudioLoading] = useState(false);
  const rate = usePlayerStore((s) => s.rate);
  const voiceId = usePlayerStore((s) => s.voiceId);

  const player = useAudioPlayer(null, { updateInterval: 200 });
  const status = useAudioPlayerStatus(player);
  const loadTimer = useRef<ReturnType<typeof setTimeout> | null>(null);

  const section = useQuery({ queryKey: ['section', docId, sectionId], queryFn: () => learningApi.section(docId, sectionId) });
  // Sunucu aynı bölüm ve uzunluk için özeti saklar; yeniden deneme bir kez yeterli (zaman aşımı 60 sn).
  const summary = useQuery({
    queryKey: ['summary', docId, sectionId, length],
    queryFn: () => learningApi.summary(docId, sectionId, length),
    retry: 1,
    staleTime: Infinity,
  });
  const sentences = summary.data ? splitSentences(summary.data.content) : [];
  const audioMode = playback?.mode === 'audio';
  const audioDurationMs = audioMode ? status.duration * 1000 || playback.durationMs : 0;
  const total = audioMode && audioDurationMs > 0 ? audioDurationMs / 1000 / rate : sentences.reduce((a, s) => a + estimateSeconds(s, rate), 0);
  const elapsed = audioMode
    ? status.currentTime / rate
    : sentences.slice(0, Math.max(0, index)).reduce((a, s) => a + estimateSeconds(s, rate), 0);

  const clearLoadTimer = () => {
    if (loadTimer.current) clearTimeout(loadTimer.current);
    loadTimer.current = null;
  };

  const stopAll = () => {
    clearLoadTimer();
    Speech.stop();
    player.pause();
  };

  useEffect(() => {
    // Ana oynatıcı çalıyorsa özet başlarken duraklat.
    usePlayerStore.getState().pause();
    return () => {
      clearLoadTimer();
      void Speech.stop();
    };
  }, []);

  // Uzunluk ya da özet değişince çalma sıfırlanır; yeni özetin sesi yeniden istenir.
  useEffect(() => {
    stopAll();
    setPlaying(false);
    setIndex(-1);
    setPlayback(null);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [length, summary.data?.id]);

  useEffect(() => {
    if (audioMode) player.setPlaybackRate(rate);
  }, [rate, audioMode, player]);

  const speakFrom = (i: number) => {
    if (i >= sentences.length) {
      setPlaying(false);
      setIndex(-1);
      return;
    }
    setIndex(i);
    Speech.speak(sentences[i]!, { language: 'tr-TR', rate, onDone: () => speakFrom(i + 1), onError: () => (setPlaying(false), setIndex(-1)) });
  };

  /** Sunucu sesi çalınamadı: kalınan cümleden telefonun sesiyle devam edilir. */
  const fallbackToSpeech = (reason: string) => {
    clearLoadTimer();
    player.pause();
    setPlayback({ mode: 'speech', reason });
    setPlaying(true);
    speakFrom(Math.max(0, index));
  };

  // Sunucu sesinde okunan cümle, bitiş ve hata takibi
  useEffect(() => {
    if (!audioMode) return;
    if (status.isLoaded) clearLoadTimer();
    if (status.error && playing) {
      fallbackToSpeech(status.error);
      return;
    }
    if (status.didJustFinish) {
      setPlaying(false);
      setIndex(-1);
      void player.seekTo(0).catch(() => undefined);
      return;
    }
    if (playing) setIndex(summarySentenceAt(sentences, audioDurationMs, status.currentTime * 1000));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [status.currentTime, status.didJustFinish, status.error, status.isLoaded, audioMode, playing]);

  const startAudio = (p: Extract<SummaryPlayback, { mode: 'audio' }>) => {
    player.replace({ uri: p.uri });
    player.setPlaybackRate(rate);
    player.play();
    setPlaying(true);
    clearLoadTimer();
    loadTimer.current = setTimeout(() => fallbackToSpeech('Sunucu sesi zamanında yüklenmedi.'), AUDIO_LOAD_TIMEOUT_MS);
  };

  const toggle = async () => {
    if (playing) {
      stopAll();
      setPlaying(false);
      return;
    }
    if (audioMode) {
      player.play();
      setPlaying(true);
      return;
    }
    if (playback?.mode === 'speech') {
      setPlaying(true);
      speakFrom(Math.max(0, index));
      return;
    }
    if (!summary.data) return;
    // İlk çalma: önce sunucudaki (Piper) ses istenir, alınamazsa telefonun sesi
    setAudioLoading(true);
    const p = await resolveSummaryPlayback(() => learningApi.summaryAudio(summary.data.id, voiceId));
    setAudioLoading(false);
    setPlayback(p);
    if (p.mode === 'audio') startAudio(p);
    else {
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
        <IconButton
          label="Paylaş"
          // Paylaşılan içerik özetin kendisidir (bölüm değil); özet yüklenmeden paylaşılamaz.
          onPress={() => summary.data && setShare({ type: 1, id: summary.data.id, title: section.data?.title ?? 'Sesli özet', meta: `Sesli özet · ${LENGTH_LABEL[length].toLocaleLowerCase('tr-TR')}` })}
        >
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
          {LENGTH_LABEL[length]} özet · {mmss(total)}
        </Text>

        <Card style={styles.card}>
          {summary.isLoading ? (
            <View style={styles.loading}>
              <ActivityIndicator color={palette.nar} />
              <Text variant="caption" tone="secondary" align="center">
                Özet hazırlanıyor. Bu işlem bir dakikaya kadar sürebilir.
              </Text>
            </View>
          ) : null}
          {summary.isError ? (
            <View style={styles.loading}>
              <Text variant="body" align="center">
                Özet hazırlanamadı. Bağlantını kontrol edip tekrar dene.
              </Text>
              <Button title="Tekrar dene" variant="secondary" onPress={() => void summary.refetch()} />
            </View>
          ) : null}
          {sentences.map((s, i) => (
            <View key={i} style={i === index ? [styles.hl, { backgroundColor: colors.border }] : undefined}>
              <Text variant="body">{s}</Text>
            </View>
          ))}
        </Card>
        <View style={styles.note}>
          <IconInfoCircle size={16} strokeWidth={1.75} color={colors.textSecondary} />
          <Text variant="caption" tone="secondary">
            Özet yalnızca bu bölümün metninden hazırlanır.
          </Text>
        </View>
      </ScrollView>

      <View style={[styles.bar, { backgroundColor: colors.surface, borderColor: colors.border }]}>
        <Pressable accessibilityRole="button" accessibilityLabel={playing ? 'Duraklat' : 'Özeti dinle'} onPress={() => void toggle()} disabled={!sentences.length || audioLoading} style={styles.barPlay}>
          {audioLoading ? (
            <ActivityIndicator color={palette.beyaz} />
          ) : playing ? (
            <IconPlayerPauseFilled size={22} color={palette.beyaz} />
          ) : (
            <IconPlayerPlayFilled size={22} color={palette.beyaz} />
          )}
        </Pressable>
        <View style={{ flex: 1, gap: 6 }}>
          <Text variant="label">{audioLoading ? 'Ses hazırlanıyor…' : 'Özeti dinle'}</Text>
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
  loading: { alignItems: 'center', gap: spacing.sm, paddingVertical: spacing.md },
  note: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs },
  bar: { position: 'absolute', left: spacing.lg, right: spacing.lg, bottom: spacing.xl, flexDirection: 'row', alignItems: 'center', gap: spacing.md, borderWidth: 1, borderRadius: 36, padding: spacing.md },
  barPlay: { width: 50, height: 50, borderRadius: 25, backgroundColor: palette.nar, alignItems: 'center', justifyContent: 'center' },
});
