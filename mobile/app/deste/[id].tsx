import { IconAlertCircle, IconCheck, IconPencil, IconRefresh, IconShare, IconTrash, IconVolume, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import * as Speech from 'expo-speech';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useMemo, useRef, useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, View } from 'react-native';
import Animated, { interpolate, useAnimatedStyle, useSharedValue, withTiming } from 'react-native-reanimated';
import { SafeAreaView } from 'react-native-safe-area-context';

import { studyApi, useDeck, useDeckStats, useDue, type FlashcardDto } from '@/api/study';
import { Button, IconButton, ProgressBar, Text } from '@/components/ui';
import { dueLabel } from '@/features/study/DecksTab';
import { recordActivity } from '@/lib/streak';
import { ShareSheet, type ShareTarget } from '@/features/social/ShareSheet';
import { speakText } from '@/lib/speak';
import { usePlayerStore } from '@/store/player';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

type StudyCard = FlashcardDto & { deckId: string };
type Mode = 'review' | 'free';

/**
 * 4.2 Bilgi kartı ön yüz · 4.3 arka yüz · Leitner aralıklı tekrar.
 * "review": yalnızca tekrar zamanı gelen kartlar; her cevap POST reviews/{cardId} ile kaydedilir
 * (Biliyorum → bir üst kutu, Tekrar et → 1. kutu). "free": destenin tamamı, kutular değişmez.
 * id = "tekrar" ise tüm destelerdeki bugünün kartları çalışılır.
 */
export default function DeckScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const all = id === 'tekrar';
  const { colors } = useTheme();
  const qc = useQueryClient();
  const deck = useDeck(all ? '' : id);
  const due = useDue(all ? undefined : id);
  const stats = useDeckStats(all ? '' : id);
  const rate = usePlayerStore((s) => s.rate);
  const [mode, setMode] = useState<Mode>('review');
  const [queue, setQueue] = useState<StudyCard[] | null>(null);
  const [pos, setPos] = useState(0);
  const [done, setDone] = useState(false);
  const [share, setShare] = useState<ShareTarget | null>(null);
  const result = useRef({ up: 0, reset: 0, seen: new Set<string>() });
  const flip = useSharedValue(0);
  const [back, setBack] = useState(false);

  // Oturumun kartları bir kez kurulur; cevaplar sunucuya gidince "due" listesi değişse de sıra bozulmaz.
  useEffect(() => {
    if (queue) return;
    if (mode === 'review' && due.data) {
      setQueue(due.data.map((c) => ({ id: c.cardId, deckId: c.deckId, front: c.front, back: c.back, orderIndex: 0 })));
    } else if (mode === 'free' && deck.data) {
      setQueue(deck.data.cards.map((c) => ({ ...c, deckId: id })));
    }
  }, [queue, mode, due.data, deck.data, id]);
  // Kart düzenlenip ya da silinip geri dönülünce güncel halini göster.
  useEffect(() => {
    if (!deck.data) return;
    const cards = deck.data.cards;
    setQueue((q) => q?.flatMap((c) => (c.deckId !== id ? [c] : cards.filter((x) => x.id === c.id).map((x) => ({ ...c, ...x })))) ?? q);
  }, [deck.data, id]);
  useEffect(() => () => void Speech.stop(), []);

  const card = queue?.[pos];
  const needsReview = card?.needsReview ?? deck.data?.cards.find((c) => c.id === card?.id)?.needsReview;
  const title = all ? 'Bugünün tekrarı' : (deck.data?.title ?? '');
  const unique = useMemo(() => new Set(queue?.map((c) => c.id)).size, [queue]);

  const refreshAll = () => {
    qc.invalidateQueries({ queryKey: ['due'] });
    qc.invalidateQueries({ queryKey: ['deckStats'] });
    qc.invalidateQueries({ queryKey: ['decks'] });
  };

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
  const start = (m: Mode) => {
    result.current = { up: 0, reset: 0, seen: new Set() };
    setMode(m);
    setQueue(null);
    setPos(0);
    setDone(false);
    reset();
    if (m === 'review') void due.refetch();
  };
  const next = (again: boolean) => {
    if (!card || !queue) return;
    // Aynı oturumda tekrar gösterilen kart için yalnızca ilk cevap kutuyu değiştirir.
    if (mode === 'review' && !result.current.seen.has(card.id)) {
      result.current.seen.add(card.id);
      if (again) result.current.reset++;
      else result.current.up++;
      studyApi.review(card.id, !again).catch(() => undefined);
      void recordActivity();
    }
    const q = again ? [...queue, card] : queue;
    setQueue(q);
    reset();
    if (pos + 1 >= q.length) {
      setDone(true);
      refreshAll();
    } else setPos(pos + 1);
  };
  const removeDeck = () =>
    Alert.alert('Desteyi sil', `“${title}” ve tüm kartları silinecek. Bu işlem geri alınamaz.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Sil',
        style: 'destructive',
        onPress: async () => {
          try {
            await studyApi.deleteDeck(id);
            refreshAll();
            router.back();
          } catch (e) {
            Alert.alert('Deste silinemedi', e instanceof Error ? e.message : '');
          }
        },
      },
    ]);

  const frontStyle = useAnimatedStyle(() => ({ transform: [{ perspective: 1000 }, { rotateY: `${interpolate(flip.value, [0, 1], [0, 180])}deg` }], opacity: flip.value < 0.5 ? 1 : 0 }));
  const backStyle = useAnimatedStyle(() => ({ transform: [{ perspective: 1000 }, { rotateY: `${interpolate(flip.value, [0, 1], [180, 360])}deg` }], opacity: flip.value >= 0.5 ? 1 : 0 }));

  const speak = (t: string) => {
    Speech.stop();
    if (t) speakText(t, { language: 'tr-TR', rate });
  };

  if (!queue) {
    return (
      <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
        <ActivityIndicator color={palette.nar} style={{ marginTop: 80 }} />
      </SafeAreaView>
    );
  }

  // Tekrar zamanı gelen kart yoksa ya da oturum bittiyse.
  if (done || !card) {
    const r = result.current;
    const empty = !done;
    const nextLabel = dueLabel(stats.data?.nextDueAt);
    return (
      <SafeAreaView style={[styles.root, styles.doneWrap, { backgroundColor: colors.background }]}>
        <Text variant="h1" align="center">
          {empty ? 'Bugünlük bu kadar' : mode === 'review' ? 'Tekrar bitti 🎉' : 'Deste bitti 🎉'}
        </Text>
        <Text tone="secondary" align="center">
          {empty
            ? all
              ? 'Bugün tekrar zamanı gelen kart yok.'
              : `Bu destede bugün tekrar edilecek kart yok.${nextLabel ? ` Sonraki tekrar ${nextLabel}.` : ''}`
            : mode === 'review'
              ? `${r.up} kart bir üst kutuya geçti${r.reset ? `, ${r.reset} kart yeniden 1. kutuda` : ''}. Bildiğin kartlar daha seyrek, zorlandıkların daha sık karşına çıkacak.`
              : `${unique} kartın hepsini gözden geçirdin.`}
        </Text>
        {!all && stats.data ? (
          <View style={[styles.boxes, { borderColor: colors.border }]}>
            {stats.data.boxCounts.map((n, i) => (
              <View key={i} style={styles.box}>
                <Text variant="h3">{n}</Text>
                <Text variant="caption" tone="secondary">
                  {i + 1}. kutu
                </Text>
              </View>
            ))}
          </View>
        ) : null}
        {!all ? <Button title="Tüm kartları çalış" variant={empty ? 'primary' : 'secondary'} onPress={() => start('free')} style={{ alignSelf: 'stretch' }} /> : null}
        <Button title="Kapat" variant="ghost" onPress={() => router.back()} style={{ alignSelf: 'stretch' }} />
        {!all ? (
          <Button title="Desteyi sil" variant="ghost" icon={<IconTrash size={18} color={palette.nar} />} onPress={removeDeck} style={{ alignSelf: 'stretch' }} />
        ) : null}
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
            <Text variant="body" style={card.back.length > 280 ? { fontSize: 16, lineHeight: 23 } : { fontSize: 19, lineHeight: 28 }}>
              {card.back || 'Bu kartın tanımı metinden bulunamadı.'}
            </Text>
            <Text variant="caption" tone="secondary">
              Kaynak: {all ? (due.data?.find((c) => c.cardId === card.id)?.deckTitle ?? '') : title}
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
      ) : needsReview ? (
        <Pressable accessibilityRole="button" onPress={() => router.push({ pathname: '/kart-duzenle', params: { deckId: card.deckId, cardId: card.id } })} style={[styles.review, { backgroundColor: colors.border }]}>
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
            {title}
          </Text>
          <Text variant="caption" tone="secondary" align="center">
            {mode === 'review' ? 'Tekrar · ' : ''}Kart {Math.min(pos + 1, queue.length)} / {queue.length}
          </Text>
        </View>
        {!all && deck.data ? (
          <IconButton label="Desteyi paylaş" onPress={() => setShare({ type: 2, id, title, meta: `Bilgi kartı destesi · ${deck.data!.cards.length} kart` })}>
            <IconShare size={20} strokeWidth={1.75} color={colors.text} />
          </IconButton>
        ) : null}
        <IconButton label="Kartı düzenle" onPress={() => router.push({ pathname: '/kart-duzenle', params: { deckId: card.deckId, cardId: card.id } })}>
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
  boxes: { flexDirection: 'row', borderWidth: 1, borderRadius: radius.card, paddingVertical: spacing.md },
  box: { flex: 1, alignItems: 'center', gap: 2 },
});
