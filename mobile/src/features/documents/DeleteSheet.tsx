import { IconInfoCircle, IconTrash } from '@tabler/icons-react-native';
import { StyleSheet, View } from 'react-native';

import { useDeleteDocument } from '@/api/documents';
import { Button, IconBox, Notice, Sheet, Text } from '@/components/ui';
import { palette, spacing, useTheme } from '@/theme';

/** 2.9 · Belgeyi sil — bağlı ses, özet, deste ve testler de kaldırılır. */
export function DeleteSheet({ doc, onClose, onDeleted }: { doc: { id: string; title: string } | null; onClose: () => void; onDeleted?: () => void }) {
  const { colors } = useTheme();
  const del = useDeleteDocument();
  return (
    <Sheet visible={!!doc} onClose={onClose}>
      <View style={styles.center}>
        <IconBox size={64} tone="accent">
          <IconTrash size={28} strokeWidth={1.75} color={palette.nar} />
        </IconBox>
        <Text variant="h2" align="center">
          Belge silinsin mi?
        </Text>
        <Text tone="secondary" align="center">
          <Text variant="bodyStrong">{doc?.title}</Text> ile birlikte sesleri, özetleri ve bu belgeden üretilen desteler ve testler de silinir.
        </Text>
      </View>
      <Notice icon={<IconInfoCircle size={18} strokeWidth={1.75} color={colors.text} />}>
        <Text variant="caption">Paylaştığın içerikler arkadaşlarının akışından da kalkar.</Text>
      </Notice>
      <Button
        title="Belgeyi sil"
        variant="danger"
        loading={del.isPending}
        onPress={() =>
          doc &&
          del.mutate(doc.id, {
            onSuccess: () => {
              onClose();
              onDeleted?.();
            },
          })
        }
      />
      <Button title="Vazgeç" variant="ghost" onPress={onClose} />
    </Sheet>
  );
}

const styles = StyleSheet.create({ center: { alignItems: 'center', gap: spacing.md } });
