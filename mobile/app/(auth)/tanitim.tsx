import { router } from 'expo-router';
import { useRef, useState } from 'react';
import { FlatList, Pressable, StyleSheet, useWindowDimensions, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { VoiceCloud } from '@/components/brand/VoiceCloud';
import { Button, Text } from '@/components/ui';
import { flags } from '@/lib/flags';
import { palette, spacing, useTheme } from '@/theme';

/** 1.2 · Tanıtım — 3 sayfa, yalnızca ilk açılışta. */
const PAGES = [
  { title: 'Notunu yükle,\nsesli dinle', body: 'PDF veya Word ders notunu yükle; DersAI başlıklara ayırsın, doğal Türkçe sesle okusun.' },
  { title: 'Özet, kart ve\ntestle çalış', body: 'Her bölümden kısa, orta ya da detaylı sesli özet; bilgi kartları ve metne dayalı testler.' },
  { title: 'Arkadaşlarınla\npaylaş', body: 'Özetlerini, destelerini ve testlerini arkadaşlarınla ya da çalışma grubunla paylaş.' },
];

export default function OnboardingScreen() {
  const { colors } = useTheme();
  const { width, height } = useWindowDimensions();
  const [index, setIndex] = useState(0);
  const list = useRef<FlatList>(null);
  const cloud = Math.min(width * 0.62, height * 0.3, 260);

  const finish = async () => {
    await flags.setOnboardingSeen();
    router.replace('/giris');
  };

  const next = () => (index < PAGES.length - 1 ? list.current?.scrollToIndex({ index: index + 1 }) : finish());

  const onViewable = useRef(({ viewableItems }: { viewableItems: { index?: number | null }[] }) => {
    if (viewableItems[0]?.index != null) setIndex(viewableItems[0].index);
  }).current;

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.top}>
        <Pressable accessibilityRole="button" onPress={finish} hitSlop={12}>
          <Text variant="label">Atla</Text>
        </Pressable>
      </View>

      <FlatList
        ref={list}
        data={PAGES}
        horizontal
        pagingEnabled
        bounces={false}
        showsHorizontalScrollIndicator={false}
        keyExtractor={(p) => p.title}
        onViewableItemsChanged={onViewable}
        viewabilityConfig={{ itemVisiblePercentThreshold: 60 }}
        renderItem={({ item, index: i }) => (
          <View style={[styles.page, { width }]}>
            <VoiceCloud size={cloud} mode={index === 0 ? 'speak' : 'calm'} />
            <Text variant="caption" tone="secondary" style={styles.step}>
              {i + 1} / {PAGES.length}
            </Text>
            <Text variant="h1" align="center">
              {item.title}
            </Text>
            <Text tone="secondary" align="center" style={styles.body}>
              {item.body}
            </Text>
          </View>
        )}
      />

      <View style={styles.bottom}>
        <View style={styles.dots} accessibilityLabel={`Sayfa ${index + 1} / ${PAGES.length}`}>
          {PAGES.map((p, i) => (
            <View key={p.title} style={[styles.dot, i === index ? styles.dotActive : { backgroundColor: colors.border }]} />
          ))}
        </View>
        <Button title={index < PAGES.length - 1 ? 'Devam et  →' : 'Başla'} onPress={next} style={{ alignSelf: 'stretch' }} />
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  top: { alignItems: 'flex-end', paddingHorizontal: spacing.xl, paddingTop: spacing.sm, minHeight: 44, justifyContent: 'center' },
  page: { alignItems: 'center', justifyContent: 'center', paddingHorizontal: spacing.xxl, gap: spacing.md },
  step: { marginTop: spacing.lg },
  body: { maxWidth: 320 },
  bottom: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xl, gap: spacing.xl, alignItems: 'center' },
  dots: { flexDirection: 'row', gap: 6 },
  dot: { width: 8, height: 8, borderRadius: 4 },
  dotActive: { width: 24, backgroundColor: palette.nar },
});
