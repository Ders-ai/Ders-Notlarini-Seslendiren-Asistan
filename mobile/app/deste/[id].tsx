import { IconShare, IconAlertCircle, IconCheck, IconPencil, IconRefresh, IconVolume, IconX } from '@tabler/icons-react-native';
import * as Speech from 'expo-speech';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useMemo, useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';
import Animated, { interpolate, useAnimatedStyle, useSharedValue, withTiming } from 'react-native-reanimated';
import { SafeAreaView } from 'react-native-safe-area-context';

import { studyApi, useDeck, type FlashcardDto } from '@/api/study';
import { Button, IconButton, ProgressBar, Text } from '@/components/ui';
import { ShareSheet, type ShareTarget } from '@/features/social/ShareSheet';
import { usePlayerStore } from '@/store/player';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

/** 4.2 Bilgi kartı ön yüz · 4.3 arka yüz. "Tekrar et" işaretlenen kart destenin sonuna eklenir. */
export default function DeckScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const deck = useDeck(id);
  const rate = usePlayerStore((s) => s.rate);
  const [queue, setQueue] = useState<FlashcardDto[]>([]);
  const [pos, setPos] = useState(0);
  const [done, setDone] = useState(false);
  const [share, setShare] = useState<ShareTarget | null>(null);
  const flip = useSharedValue(0);
  const [back, setBack] = useState(false);

  useEffect(() => {
    if (deck.data && queue.length === 0) setQueue(deck.data.cards);
  }, [deck.data, queue.length]);
  // Kart düzenlenip geri dönülünce güncel halini göster.
  useEffect(() => {
    if (!deck.data) return;
    setQueue((q) => q.map((c) => deck.data!.cards.find((x) => x.id === c.id) ?? c));
  }, [deck.data]);
  useEffect(() => () => void Speech.stop(), []);

  const card = queue[pos];
  const total = useMemo(() => deck.data?.cards.length ?? 0, [deck.data]);

  const turn = () => {
    const to = back ? 0 : 1;
    flip.value = withTiming(to, { duration: 320 });
    setBack(!back);
  };
  const reset = () => {
    flip.value = 0;
    setBack(false);
    Speech.stop();
  };
  const next = (again: boolean) => {
    if (!card) return;
    if (!again) studyApi.markKnown(id, card.id);
    const q = again ? [...queue, card] : queue;
    setQueue(q);
    reset();
    if (pos + 1 >= q.length) setDone(true);
    else setPos(pos + 1);
  };

  const frontStyle = useAnimatedStyle(() => ({ transform: [{ perspective: 1000 }, { rotateY: `${interpolate(flip.value, [0, 1], [0, 180])}deg` }], opacity: flip.value < 0.5 ? 1 : 0 }));
  const backStyle = useAnimatedStyle(() => ({ transform: [{ perspective: 1000 }, { rotateY: `${interpolate(flip.value, [0, 1], [180, 360])}deg` }], opacity: flip.value >= 0.5 ? 1 : 0 }));

  const speak = (t: string) => {
    Speech.stop();
    if (t) Speech.speak(t, { language: 'tr-TR', rate });
  };

  if (!deck.data || !card) {
    return (
      <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
        <ActivityIndicator color={palette.nar} style={{ marginTop: 80 }} />
      </SafeAreaView>
    );
  }

  if (done) {
    return (
      <SafeAreaView style={[styles.root, styles.doneWrap, { backgroundColor: colors.background }]}>
        <Text variant="h1" align="center">
          Deste bitti 🎉
        </Text>
        <Text tone="secondary" align="center">
          {total} kartın hepsini gözden geçirdin.
        </Text>
        <Button title="Baştan çalış" onPress={() => (setQueue(deck.data!.cards), setPos(0), setDone(false))} style={{ alignSelf: 'stretch' }} />
        <Button title="Kapat" variant="ghost" onPress={() => router.back()} style={{ alignSelf: 'stretch' }} />
      </SafeAreaView>
    );
  }

  const Face = ({ side }: { side: 'front' | 'back' }) => (
    <Animated.View style={[styles.card, { backgroundColor: colors.surface, borderColor: colors.border }, side === 'front' ? frontStyle : backStyle]} pointerEvents={(side === 'back') === back ? 'auto' : 'none'}>
      <View style={styles.cardTop}>
        <Text variant="overline" tone="secondary">
          {side === 'front' ? 'KAVRAM' : 'TANIM'}
        </Text>
        <IconButton label="Sesli dinle" onPress={() => speak(side === 'front' ? card.front : card.back)}>
          <IconVolume size={20} strokeWidth={1.75} color={palette.nar} />
        </IconButton>
      </View>
      <View style={styles.cardBody}>
        {side === 'front' ? (
          <Text style={styles.term} align="center">
            {card.front}
          </Text>
        ) : (
          <>
            <Text variant="body" style={{ fontSize: 19, lineHeight: 28 }}>
              {card.back || 'Bu kartın tanımı metinden bulunamadı.'}
            </Text>
            <Text variant="caption" tone="secondary">
              Kaynak: {deck.data!.title}
            </Text>
          </>
        )}
      </View>
      {side === 'front' ? (
        <View style={styles.hint}>
          <IconRefresh size={14} color={colors.textSecondary} />
          <Text variant="caption" tone="secondary">
            Çevirmek için dokun
          </Text>
        </View>
      ) : card.needsReview ? (
        <Pressable accessibilityRole="button" onPress={() => router.push({ pathname: '/kart-duzenle', params: { deckId: id, cardId: card.id } })} style={[styles.review, { backgroundColor: colors.border }]}>
          <IconAlertCircle size={16} color={colors.text} />
          <Text variant="caption" style={{ flex: 1 }}>
            Düzenlemeniz önerilir
          </Text>
          <Text variant="label" tone="accent">
            Düzenle
          </Text>
        </Pressable>
      ) : null}
    </Animated.View>
  );

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Kapat" onPress={() => router.back()}>
          <IconX size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <View style={{ flex: 1 }}>
          <Text variant="label" align="center" numberOfLines={1}>
            {deck.data.title}
          </Text>
          <Text variant="caption" tone="secondary" align="center">
            Kart {Math.min(pos + 1, queue.length)} / {queue.length}
          </Text>
        </View>
        <IconButton label="Desteyi paylaş" onPress={() => setShare({ type: 2, id, title: deck.data!.title, meta: `Bilgi kartı destesi · ${deck.data!.cards.length} kart` })}>
          <IconShare size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <IconButton label="Kartı düzenle" onPress={() => router.push({ pathname: '/kart-duzenle', params: { deckId: id, cardId: card.id } })}>
          <IconPencil size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
      </View>
      <View style={{ paddingHorizontal: spacing.xl }}>
        <ProgressBar value={queue.length ? (pos + 1) / queue.length : 0} />
      </View>

      <Pressable accessibilityRole="button" accessibilityLabel={back ? 'Ön yüze çevir' : 'Arka yüze çevir'} onPress={turn} style={styles.stage}>
        <View style={[styles.stack, { backgroundColor: colors.surface, borderColor: colors.border }]} />
        <Face side="front" />
        <Face side="back" />
      </Pressable>

      <View style={styles.actions}>
        <Button title="Tekrar et" variant="secondary" icon={<IconRefresh size={18} color={colors.text} />} onPress={() => next(true)} style={{ flex: 1 }} />
        <Button title="Biliyorum" icon={<IconCheck size={18} color={colors.onPrimary} />} onPress={() => next(false)} style={{ flex: 1 }} />
      </View>
      <ShareSheet target={share} onClose={() => setShare(null)} />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  stage: { flex: 1, margin: spacing.xl, marginBottom: spacing.lg },
  stack: { position: 'absolute', left: 14, right: 14, top: 16, bottom: -12, borderRadius: radius.card + 6, borderWidth: 1, opacity: 0.6 },
  card: { position: 'absolute', top: 0, left: 0, right: 0, bottom: 0, borderRadius: radius.card + 6, borderWidth: 1, padding: spacing.xl, backfaceVisibility: 'hidden' },
  cardTop: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  cardBody: { flex: 1, justifyContent: 'center', gap: spacing.md },
  term: { fontFamily: fonts.serif, fontSize: 30, lineHeight: 38 },
  hint: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 6 },
  review: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, padding: spacing.md, borderRadius: radius.input },
  actions: { flexDirection: 'row', gap: spacing.md, paddingHorizontal: spacing.xl, paddingBottom: spacing.xl },
  doneWrap: { justifyContent: 'center', padding: spacing.xl, gap: spacing.lg },
});
