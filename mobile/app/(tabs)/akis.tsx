import { IconBell } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import * as Speech from 'expo-speech';
import { router } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, ActionSheetIOS, Alert, FlatList, Platform, Pressable, RefreshControl, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { feedItemSpeechText, socialApi, useFeed, useUnreadCount, type FeedFilter, type FeedItemDto } from '@/api/social';
import { Card, Chip, TAB_BAR_SPACE, Text } from '@/components/ui';
import { FeedCard } from '@/features/social/FeedCard';
import { usePlayerStore } from '@/store/player';
import { speakText } from '@/lib/speak';
import { fonts, palette, spacing, useTheme } from '@/theme';

const FILTERS: { key: FeedFilter; label: string }[] = [
  { key: 'all', label: 'Tümü' },
  { key: 'friends', label: 'Arkadaşlar' },
  { key: 'groups', label: 'Gruplarım' },
  { key: 'public', label: 'Herkese açık' },
];

/** 5.2 · Akış. Sayfalama imleç (cursor) ile, aşağı kaydırdıkça devamı yüklenir. */
export default function FeedScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [filter, setFilter] = useState<FeedFilter>('all');
  const [speaking, setSpeaking] = useState<string | null>(null);
  const rate = usePlayerStore((s) => s.rate);
  const feed = useFeed(filter);
  const unread = useUnreadCount();
  const items = feed.data?.pages.flatMap((p) => p.items) ?? [];

  useEffect(() => () => void Speech.stop(), []);

  const add = useCallback(
    async (item: FeedItemDto) => {
      try {
        const r = await socialApi.copy(item.shareId);
        qc.invalidateQueries({ queryKey: [item.contentType === 2 ? 'decks' : item.contentType === 3 ? 'quizzes' : 'documents'] });
        Alert.alert('Eklendi', r.message);
      } catch (e) {
        Alert.alert('Eklenemedi', e instanceof Error ? e.message : '');
        throw e;
      }
    },
    [qc],
  );

  const listen = useCallback((it: FeedItemDto) => {
    Speech.stop();
    if (speaking === it.shareId) return setSpeaking(null);
    setSpeaking(it.shareId);
    feedItemSpeechText(it)
      .then((text) => speakText(text, { language: 'tr-TR', rate, onDone: () => setSpeaking(null), onStopped: () => setSpeaking(null) }))
      .catch(() => {
        setSpeaking(null);
        Alert.alert('Dinlenemedi', 'İçerik alınamadı. Bağlantınızı kontrol edip tekrar deneyin.');
      });
  }, [speaking, rate]);

  const more = useCallback((it: FeedItemDto) => {
    const report = () => router.push({ pathname: '/sikayet', params: { shareId: it.shareId, title: it.title, owner: it.owner.displayName } });
    if (Platform.OS === 'ios')
      ActionSheetIOS.showActionSheetWithOptions({ options: ['İçeriği şikâyet et', 'Vazgeç'], destructiveButtonIndex: 0, cancelButtonIndex: 1 }, (i) => i === 0 && report());
    else Alert.alert(it.title, undefined, [{ text: 'İçeriği şikâyet et', style: 'destructive', onPress: report }, { text: 'Vazgeç', style: 'cancel' }]);
  }, []);

  return (
    <SafeAreaView edges={['top', 'left', 'right']} style={[styles.root, { backgroundColor: colors.background }]}>
      <FlatList overScrollMode="never"
        data={items}
        keyExtractor={(i) => i.shareId}
        initialNumToRender={4}
        maxToRenderPerBatch={4}
        windowSize={7}
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={feed.isRefetching && !feed.isFetchingNextPage} onRefresh={() => void feed.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}
        onEndReachedThreshold={0.4}
        onEndReached={() => feed.hasNextPage && !feed.isFetchingNextPage && void feed.fetchNextPage()}
        ListHeaderComponent={
          <View style={{ gap: spacing.lg }}>
            <View style={styles.head}>
              <Text variant="h1">Akış</Text>
              <Pressable
                accessibilityRole="button"
                accessibilityLabel={`Bildirimler${unread ? `, ${unread} okunmamış` : ''}`}
                onPress={() => router.push('/bildirimler')}
                style={[styles.bell, { backgroundColor: colors.surface, borderColor: colors.border }]}
              >
                <IconBell size={22} strokeWidth={1.75} color={colors.text} />
                {unread ? (
                  <View style={styles.badge}>
                    <Text style={styles.badgeText}>{unread}</Text>
                  </View>
                ) : null}
              </Pressable>
            </View>
            {/* Dar ekranda yan yana sığmazsa alt satıra geçer; hiçbir filtre ekran dışında kalmaz. */}
            <View style={styles.chips}>
              {FILTERS.map((f) => (
                <Chip key={f.key} label={f.label} active={filter === f.key} onPress={() => setFilter(f.key)} />
              ))}
            </View>
            {feed.isLoading ? <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} /> : null}
            {feed.isError ? (
              <Card>
                <Text tone="accent">Akış yüklenemedi. Aşağı çekip tekrar dene.</Text>
              </Card>
            ) : null}
          </View>
        }
        ItemSeparatorComponent={() => <View style={{ height: spacing.md }} />}
        renderItem={({ item }) => <FeedCard item={item} onListen={listen} onMore={more} onAdd={add} />}
        ListEmptyComponent={
          !feed.isLoading && !feed.isError ? (
            <Card>
              <Text variant="label">Burada henüz bir şey yok</Text>
              <Text variant="caption" tone="secondary">
                Arkadaş ekledikçe ya da gruplara katıldıkça paylaşımlar burada görünür.
              </Text>
            </Card>
          ) : undefined
        }
        ListFooterComponent={feed.isFetchingNextPage ? <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.lg }} /> : undefined}
      />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  content: { paddingHorizontal: spacing.xl, paddingTop: spacing.md, paddingBottom: TAB_BAR_SPACE, gap: spacing.lg },
  head: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  bell: { width: 48, height: 48, borderRadius: 24, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  badge: { position: 'absolute', top: -2, right: -2, minWidth: 20, height: 20, borderRadius: 10, paddingHorizontal: 5, backgroundColor: palette.nar, alignItems: 'center', justifyContent: 'center' },
  badgeText: { fontFamily: fonts.bold, fontSize: 11, color: palette.beyaz },
  chips: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
});
