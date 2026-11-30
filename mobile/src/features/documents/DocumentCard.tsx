import { IconDots, IconFileText, IconRefresh } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { Pressable, StyleSheet, View } from 'react-native';

import { useReprocessDocument } from '@/api/documents';
import { Card, IconBox, ProgressBar, Text } from '@/components/ui';
import type { DocumentListItemDto } from '@/types/api';
import { palette, radius, spacing, useTheme } from '@/theme';

/** Kitaplıktaki belge kartı (2.3). Durum: hazır / işleniyor / hata. */
export function DocumentCard({ doc, progress, onMore }: { doc: DocumentListItemDto; progress?: number; onMore: () => void }) {
  const { colors } = useTheme();
  const reprocess = useReprocessDocument();
  const busy = doc.status === 'Processing' || doc.status === 'Uploaded';

  return (
    <Pressable accessibilityRole="button" accessibilityLabel={doc.title} onPress={() => router.push({ pathname: '/belge/[id]', params: { id: doc.id } })}>
      <Card style={styles.card}>
        <View style={styles.row}>
          <IconBox size={44}>
            <IconFileText size={20} strokeWidth={1.75} color={colors.textSecondary} />
          </IconBox>
          <View style={{ flex: 1 }}>
            <Text variant="label" numberOfLines={1}>
              {doc.title}
            </Text>
            <Text variant="caption" tone="secondary">
              {doc.fileType}
              {doc.status === 'Ready' ? ' · hazır' : ''}
            </Text>
          </View>
          <Pressable accessibilityRole="button" accessibilityLabel="Belge seçenekleri" hitSlop={12} onPress={onMore}>
            <IconDots size={20} color={colors.textSecondary} />
          </Pressable>
        </View>

        {doc.status === 'Ready' && progress != null ? (
          <View style={styles.row}>
            <View style={{ flex: 1 }}>
              <ProgressBar value={progress} />
            </View>
            <Text variant="caption" tone="secondary">
              %{Math.round(progress * 100)}
            </Text>
          </View>
        ) : null}

        {busy ? (
          <View style={styles.row}>
            <View style={[styles.pill, { backgroundColor: colors.border }]}>
              <View style={[styles.dot, { backgroundColor: colors.textSecondary }]} />
              <Text variant="caption">İşleniyor</Text>
            </View>
            <Text variant="caption" tone="secondary">
              Konu ağacı oluşturuluyor…
            </Text>
          </View>
        ) : null}

        {doc.status === 'Failed' ? (
          <View style={[styles.row, { justifyContent: 'space-between' }]}>
            <View style={[styles.pill, { backgroundColor: colors.border }]}>
              <View style={[styles.dot, { backgroundColor: palette.nar }]} />
              <Text variant="caption" tone="accent">
                Metin bulunamadı
              </Text>
            </View>
            <Pressable accessibilityRole="button" hitSlop={10} onPress={() => reprocess.mutate(doc.id)} style={styles.retry}>
              <IconRefresh size={16} strokeWidth={1.75} color={colors.text} />
              <Text variant="label">{reprocess.isPending ? 'Gönderiliyor…' : 'Yeniden işle'}</Text>
            </Pressable>
          </View>
        ) : null}
      </Card>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  card: { gap: spacing.md },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  pill: { flexDirection: 'row', alignItems: 'center', gap: 6, paddingHorizontal: spacing.md, height: 28, borderRadius: radius.chip },
  dot: { width: 7, height: 7, borderRadius: 4 },
  retry: { flexDirection: 'row', alignItems: 'center', gap: 6 },
});
