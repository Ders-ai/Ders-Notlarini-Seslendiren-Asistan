import { IconPlus, IconSearch, IconX } from '@tabler/icons-react-native';
import { useState } from 'react';
import { ActivityIndicator, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useDocuments } from '@/api/documents';
import { Card, Chip, IconButton, Input, Segmented, TAB_BAR_SPACE, Text } from '@/components/ui';
import { DeleteSheet } from '@/features/documents/DeleteSheet';
import { DocumentCard } from '@/features/documents/DocumentCard';
import { UploadSheet } from '@/features/documents/UploadSheet';
import { useDebounced } from '@/lib/useDebounced';
import { palette, spacing, useTheme } from '@/theme';

type Tab = 'belgeler' | 'desteler' | 'testler';
type Filter = 'all' | 'listening' | 'new';

/** 2.3 · Kitaplık · Belgeler. Arama 300 ms gecikmeli, aşağı çekince yenilenir. */
export default function LibraryScreen() {
  const { colors } = useTheme();
  const [tab, setTab] = useState<Tab>('belgeler');
  const [filter, setFilter] = useState<Filter>('all');
  const [searching, setSearching] = useState(false);
  const [query, setQuery] = useState('');
  const search = useDebounced(query, 300);
  const [upload, setUpload] = useState(false);
  const [toDelete, setToDelete] = useState<{ id: string; title: string } | null>(null);
  const docs = useDocuments(search);

  const list = (docs.data ?? []).filter((d) =>
    filter === 'all' ? true : filter === 'new' ? Date.now() - new Date(d.createdAt).getTime() < 2 * 86_400_000 : d.status === 'Ready',
  );

  return (
    <SafeAreaView edges={['top', 'left', 'right']} style={[styles.root, { backgroundColor: colors.background }]}>
      <ScrollView
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={docs.isRefetching} onRefresh={() => void docs.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}
        keyboardShouldPersistTaps="handled"
      >
        <View style={styles.head}>
          <Text variant="h1">Kitaplık</Text>
          <View style={styles.actions}>
            <IconButton label={searching ? 'Aramayı kapat' : 'Ara'} onPress={() => (setSearching(!searching), setQuery(''))}>
              {searching ? <IconX size={20} strokeWidth={1.75} color={colors.text} /> : <IconSearch size={20} strokeWidth={1.75} color={colors.text} />}
            </IconButton>
            <Pressable accessibilityRole="button" accessibilityLabel="Not yükle" onPress={() => setUpload(true)} style={[styles.add, { backgroundColor: colors.primary }]}>
              <IconPlus size={22} strokeWidth={2} color={colors.onPrimary} />
            </Pressable>
          </View>
        </View>

        {searching ? <Input value={query} onChangeText={setQuery} placeholder="Belge ara" autoFocus icon={<IconSearch size={18} color={colors.textSecondary} />} /> : null}

        <Segmented
          options={[
            { key: 'belgeler', label: 'Belgeler' },
            { key: 'desteler', label: 'Desteler' },
            { key: 'testler', label: 'Testler' },
          ]}
          value={tab}
          onChange={setTab}
        />

        {tab === 'belgeler' ? (
          <>
            <View style={styles.chips}>
              <Chip label={`Tümü · ${docs.data?.length ?? 0}`} active={filter === 'all'} onPress={() => setFilter('all')} />
              <Chip label="Dinleniyor" active={filter === 'listening'} onPress={() => setFilter('listening')} />
              <Chip label="Yeni" active={filter === 'new'} onPress={() => setFilter('new')} />
            </View>

            {docs.isLoading ? <ActivityIndicator color={palette.nar} style={{ marginTop: spacing.xl }} /> : null}
            {docs.isError ? (
              <Card>
                <Text tone="accent">Belgeler yüklenemedi. Aşağı çekip tekrar dene.</Text>
              </Card>
            ) : null}
            {!docs.isLoading && list.length === 0 && !docs.isError ? (
              <Card>
                <Text variant="label">{search ? 'Sonuç bulunamadı' : 'Henüz belge yok'}</Text>
                <Text variant="caption" tone="secondary">
                  {search ? 'Başka bir kelimeyle ara.' : 'Sağ üstteki + ile ilk ders notunu yükle.'}
                </Text>
              </Card>
            ) : null}

            {list.map((d) => (
              <DocumentCard key={d.id} doc={d} progress={d.id === 'vy5' ? 0.62 : d.status === 'Ready' ? 0 : undefined} onMore={() => setToDelete({ id: d.id, title: d.title })} />
            ))}
          </>
        ) : (
          <Card>
            <Text variant="label">{tab === 'desteler' ? 'Desteler' : 'Testler'} sırada</Text>
            <Text variant="caption" tone="secondary">
              Figma: Bölüm 4 · {tab === 'desteler' ? '4.1' : '4.9'}
            </Text>
          </Card>
        )}
      </ScrollView>

      <UploadSheet visible={upload} onClose={() => setUpload(false)} />
      <DeleteSheet doc={toDelete} onClose={() => setToDelete(null)} />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  content: { paddingHorizontal: spacing.xl, paddingTop: spacing.md, paddingBottom: TAB_BAR_SPACE, gap: spacing.lg },
  head: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  actions: { flexDirection: 'row', gap: spacing.sm },
  add: { width: 46, height: 46, borderRadius: 23, alignItems: 'center', justifyContent: 'center' },
  chips: { flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' },
});
