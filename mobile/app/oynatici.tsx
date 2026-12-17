import { IconChevronDown, IconDots, IconPlayerPauseFilled, IconPlayerPlayFilled, IconRewindBackward10, IconRewindForward10 } from '@tabler/icons-react-native';
import { useQuery } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, useWindowDimensions, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { VOICES, learningApi } from '@/api/learning';
import { VoiceCloud } from '@/components/brand/VoiceCloud';
import { Card, IconButton, ProgressBar, Text } from '@/components/ui';
import { PlayerMenuSheet, SLEEP_OPTIONS } from '@/features/player/PlayerMenuSheet';
import { Transcript } from '@/features/player/Transcript';
import { VoiceSpeedSheet } from '@/features/player/VoiceSpeedSheet';
import { mmss } from '@/lib/sentences';
import { playerTotal, usePlayerStore } from '@/store/player';
import { palette, radius, spacing, useTheme } from '@/theme';

const SKIP_SEC = 10;
/** Metin büyükken ses bulutu küçülür, metne yer açılır. */
const SMALL_CLOUD = 72;

const fmtRate = (r: number) => `${String(r).replace('.', ',')}×`;

/** 3.1 Ses oynatıcı · 3.2 Ses hazırlanıyor (ilk parça). */
export default function PlayerScreen() {
  const { docId, sectionId, docTitle = '', position = '', count = '', start = '' } = useLocalSearchParams<{
    docId: string;
    sectionId: string;
    /** Kaldığın yer (sn), Bugün ekranındaki "Devam et" kartından gelir. */
    start?: string;
    docTitle?: string;
    position?: string;
    count?: string;
  }>();
  const { colors } = useTheme();
  const { width, height } = useWindowDimensions();
  const p = usePlayerStore();
  const total = usePlayerStore(playerTotal);
  const [speedSheet, setSpeedSheet] = useState(false);
  const [menu, setMenu] = useState(false);
  const [sleep, setSleep] = useState(0);
  // Metin yalnızca dokununca büyür/küçülür.
  const [expanded, setExpanded] = useState(false);
  const [bodyHeight, setBodyHeight] = useState(0);
  const toggleText = useCallback(() => setExpanded((v) => !v), []);
  const sleepTimer = useRef<ReturnType<typeof setTimeout> | null>(null);

  const section = useQuery({ queryKey: ['section', docId, sectionId], queryFn: () => learningApi.section(docId, sectionId) });

  useEffect(() => {
    if (!section.data) return;
    // Aynı bölüm zaten çalıyorsa baştan başlatma.
    if (p.sectionId === sectionId && p.sentences.length) return;
    p.load(docId, sectionId, section.data.title.replace(/^(?:\d+(?:\.\d+)+[.)]?|\d+[.)])\s+/, ''), section.data.content, Number(start) || 0);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [section.data]);

  useEffect(() => () => void (sleepTimer.current && clearTimeout(sleepTimer.current)), []);

  const cycleSleep = () => {
    const next = SLEEP_OPTIONS[(SLEEP_OPTIONS.indexOf(sleep) + 1) % SLEEP_OPTIONS.length];
    setSleep(next);
    if (sleepTimer.current) clearTimeout(sleepTimer.current);
    if (next) sleepTimer.current = setTimeout(() => (usePlayerStore.getState().pause(), setSleep(0)), next * 60_000);
  };

  const voice = VOICES.find((v) => v.id === p.voiceId) ?? VOICES[0];
  const cloud = Math.min(width * 0.62, height * 0.28, 280);
  const showText = !p.error && !p.preparing;
  const big = expanded && showText;

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Oynatıcıyı küçült" onPress={() => router.back()}>
          <IconChevronDown size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <View style={{ flex: 1 }}>
          <Text variant="label" align="center" numberOfLines={1}>
            {docTitle}
          </Text>
          {position ? (
            <Text variant="caption" tone="secondary" align="center">
              Bölüm {position} / {count}
            </Text>
          ) : null}
        </View>
        <IconButton label="Oynatıcı menüsü" onPress={() => setMenu(true)}>
          <IconDots size={20} color={colors.text} />
        </IconButton>
      </View>

      <ScrollView overScrollMode="never" style={{ flex: 1 }} onLayout={(e) => setBodyHeight(e.nativeEvent.layout.height)} contentContainerStyle={styles.body}>
        <VoiceCloud key={big ? 'small' : 'large'} size={big ? SMALL_CLOUD : cloud} dots={big ? 120 : undefined} mode={p.playing ? 'speak' : 'calm'} />

        <View style={[styles.pill, { backgroundColor: colors.surface, borderColor: colors.border }]}>
          <Text variant="caption" tone="secondary">
            {p.preparing ? 'Ses hazırlanıyor…' : p.buffering ? 'Sıradaki parça hazırlanıyor…' : `${voice.name} ${p.playing ? 'okuyor' : 'duraklatıldı'} · ${fmtRate(p.rate)}`}
          </Text>
        </View>
        <Text variant="h2" align="center">
          {p.title || section.data?.title || ''}
        </Text>

        {p.error ? (
          <Card style={styles.prep}>
            <Text variant="label">Okunacak metin yok</Text>
            <Text variant="caption" tone="secondary">
              {p.error}
            </Text>
            <Pressable accessibilityRole="button" onPress={() => router.back()} hitSlop={8}>
              <Text variant="label" tone="accent">
                Konu akışına dön
              </Text>
            </Pressable>
          </Card>
        ) : p.preparing ? (
          <Card style={styles.prep}>
            <View style={styles.rowBetween}>
              <Text variant="label">İlk parça hazırlanıyor</Text>
              <ActivityIndicator color={palette.nar} />
            </View>
            <Text variant="caption" tone="secondary">
              Hazır olunca çalmaya başlar; uzun bölümlerin kalanı sen dinlerken hazırlanır.
            </Text>
          </Card>
        ) : (
          <Transcript
            sentences={p.sentences}
            index={p.index}
            highlight={p.highlight}
            expanded={expanded}
            expandedHeight={Math.max(220, bodyHeight - SMALL_CLOUD - 150)}
            onToggle={toggleText}
          />
        )}
      </ScrollView>

      {/* Oynatma çubuğu kaydırma alanının dışında: metin büyüse de ekranın altında kalır. */}
      <View style={styles.footer}>
        <View style={styles.progress}>
          <Text variant="caption" tone="secondary">
            {mmss(p.elapsed)}
          </Text>
          <View style={{ flex: 1 }}>
            <ProgressBar value={total ? p.elapsed / total : 0} />
          </View>
          <Text variant="caption" tone="secondary">
            {mmss(total)}
          </Text>
        </View>

        <View style={[styles.controls, { backgroundColor: colors.surface, borderColor: colors.border }]}>
          <Pressable accessibilityRole="button" accessibilityLabel="Oynatma hızı" onPress={() => setSpeedSheet(true)} style={[styles.chip, { backgroundColor: colors.border }]}>
            <Text variant="caption">{fmtRate(p.rate)}</Text>
          </Pressable>
          <Pressable accessibilityRole="button" accessibilityLabel="10 saniye geri" hitSlop={8} onPress={() => p.skip(-SKIP_SEC)} disabled={p.preparing}>
            <IconRewindBackward10 size={30} strokeWidth={1.75} color={p.preparing ? colors.border : colors.text} />
          </Pressable>
          <Pressable
            accessibilityRole="button"
            accessibilityLabel={p.playing ? 'Duraklat' : 'Oynat'}
            onPress={p.toggle}
            disabled={p.preparing}
            style={[styles.play, { backgroundColor: p.preparing ? colors.border : palette.nar }]}
          >
            {p.playing ? <IconPlayerPauseFilled size={28} color={palette.beyaz} /> : <IconPlayerPlayFilled size={28} color={palette.beyaz} />}
          </Pressable>
          <Pressable accessibilityRole="button" accessibilityLabel="10 saniye ileri" hitSlop={8} onPress={() => p.skip(SKIP_SEC)} disabled={p.preparing}>
            <IconRewindForward10 size={30} strokeWidth={1.75} color={p.preparing ? colors.border : colors.text} />
          </Pressable>
          <Pressable accessibilityRole="button" accessibilityLabel="Ses seçimi" onPress={() => setSpeedSheet(true)} style={[styles.chip, { backgroundColor: colors.border }]}>
            <Text variant="caption">{voice.name}</Text>
          </Pressable>
        </View>
      </View>

      <VoiceSpeedSheet visible={speedSheet} onClose={() => setSpeedSheet(false)} />
      <PlayerMenuSheet
        visible={menu}
        onClose={() => setMenu(false)}
        onTopics={() => (setMenu(false), router.back())}
        onSummary={() => (setMenu(false), router.push({ pathname: '/ozet', params: { docId, sectionId } }))}
        sleep={sleep}
        onSleep={cycleSleep}
      />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { alignItems: 'center', paddingHorizontal: spacing.xl, paddingBottom: spacing.xl, gap: spacing.md },
  pill: { paddingHorizontal: spacing.md, height: 30, borderRadius: radius.chip, borderWidth: 1, justifyContent: 'center' },
  footer: { paddingHorizontal: spacing.xl, paddingTop: spacing.sm, paddingBottom: spacing.md, gap: spacing.md },
  prep: { alignSelf: 'stretch', gap: spacing.md },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  progress: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, alignSelf: 'stretch' },
  controls: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', alignSelf: 'stretch', borderWidth: 1, borderRadius: 44, paddingHorizontal: spacing.md, height: 88 },
  chip: { minWidth: 58, height: 36, borderRadius: radius.chip, alignItems: 'center', justifyContent: 'center', paddingHorizontal: spacing.sm },
  play: { width: 64, height: 64, borderRadius: 32, alignItems: 'center', justifyContent: 'center' },
});
