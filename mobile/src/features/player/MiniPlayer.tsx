import { IconPlayerPauseFilled, IconPlayerPlayFilled } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { Pressable, StyleSheet, View } from 'react-native';

import { VoiceCloud } from '@/components/brand/VoiceCloud';
import { Text } from '@/components/ui';
import { VOICES } from '@/api/learning';
import { mmss } from '@/lib/sentences';
import { playerTotal, usePlayerStore } from '@/store/player';
import { palette, spacing, useTheme } from '@/theme';

/** Konu akışının altındaki küçük oynatıcı (2.7). Dokununca tam oynatıcı açılır. */
export function MiniPlayer({ docId, docTitle }: { docId: string; docTitle: string }) {
  const { colors } = useTheme();
  const p = usePlayerStore();
  const total = usePlayerStore(playerTotal);
  if (p.docId !== docId || !p.sectionId) return null;
  const voice = VOICES.find((v) => v.id === p.voiceId)?.name ?? 'Emel';

  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel="Oynatıcıyı aç"
      onPress={() => router.push({ pathname: '/oynatici', params: { docId, sectionId: p.sectionId!, docTitle } })}
      style={[styles.bar, { backgroundColor: colors.surfaceSolid, borderColor: colors.border }]}
    >
      <VoiceCloud size={48} dots={80} mode={p.playing ? 'speak' : 'calm'} />
      <View style={{ flex: 1 }}>
        <Text variant="label" numberOfLines={1}>
          {p.title}
        </Text>
        <Text variant="caption" tone="secondary">
          {voice} · {mmss(p.elapsed)} / {mmss(total)}
        </Text>
      </View>
      <Pressable accessibilityRole="button" accessibilityLabel={p.playing ? 'Duraklat' : 'Oynat'} onPress={p.toggle} style={styles.play}>
        {p.playing ? <IconPlayerPauseFilled size={20} color={palette.beyaz} /> : <IconPlayerPlayFilled size={20} color={palette.beyaz} />}
      </Pressable>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  bar: { position: 'absolute', left: spacing.md, right: spacing.md, bottom: spacing.xl, flexDirection: 'row', alignItems: 'center', gap: spacing.md, borderWidth: 1, borderRadius: 28, padding: spacing.sm, paddingRight: spacing.md },
  play: { width: 48, height: 48, borderRadius: 24, backgroundColor: palette.nar, alignItems: 'center', justifyContent: 'center' },
});
