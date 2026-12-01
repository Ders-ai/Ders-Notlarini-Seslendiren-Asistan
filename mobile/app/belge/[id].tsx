import { IconAlertCircle, IconCheck, IconChevronLeft, IconDots, IconPlayerPlayFilled, IconRefresh } from '@tabler/icons-react-native';
import { router, useLocalSearchParams } from 'expo-router';
import { useMemo, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useDocument, useReprocessDocument } from '@/api/documents';
import { VoiceCloud } from '@/components/brand/VoiceCloud';
import { Button, Card, IconBox, IconButton, ProgressBar, Text } from '@/components/ui';
import { DeleteSheet } from '@/features/documents/DeleteSheet';
import { SectionActionsSheet } from '@/features/documents/SectionActionsSheet';
import { MiniPlayer } from '@/features/player/MiniPlayer';
import type { DocumentDetailDto, SectionNodeDto } from '@/types/api';
import { palette, radius, spacing, useTheme } from '@/theme';

/** Dakikada okunan karakter (TTS ~ 150 kelime/dk). Süre tahmini için. */
const CHARS_PER_MIN = 900;

type Flat = { node: SectionNodeDto; group: string };

function flatten(sections: SectionNodeDto[]): Flat[] {
  const out: Flat[] = [];
  for (const s of sections) {
    if (s.children.length === 0) out.push({ node: s, group: s.title });
    for (const c of s.children) out.push({ node: c, group: s.title });
  }
  return out;
}

/** 2.6 Belge hazırlanıyor · 2.7 Konu akışı · hata durumu. */
export default function DocumentScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const q = useDocument(id);
  const [del, setDel] = useState(false);
  const doc = q.data;

  const header = (
    <View style={styles.header}>
      <IconButton label="Geri" onPress={() => router.back()}>
        <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
      </IconButton>
      <View style={styles.headerText}>
        <Text variant="label" numberOfLines={1} align="center">
          {doc?.title ?? ''}
        </Text>
        <Text variant="caption" tone="secondary" align="center">
          {doc ? subtitle(doc) : ''}
        </Text>
      </View>
      <IconButton label="Belge seçenekleri" onPress={() => setDel(true)}>
        <IconDots size={20} color={colors.text} />
      </IconButton>
    </View>
  );

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      {header}
      {!doc ? (
        <ActivityIndicator color={palette.nar} style={{ marginTop: 80 }} />
      ) : doc.status === 'Ready' ? (
        <TopicFlow doc={doc} />
      ) : doc.status === 'Failed' ? (
        <Failed doc={doc} />
      ) : (
        <Preparing />
      )}
      <DeleteSheet doc={del && doc ? { id: doc.id, title: doc.title } : null} onClose={() => setDel(false)} onDeleted={() => router.back()} />
    </SafeAreaView>
  );
}

function subtitle(d: DocumentDetailDto) {
  if (d.status !== 'Ready') return `${d.fileType}${d.pageCount ? ` · ${d.pageCount} sayfa` : ''}`;
  const n = flatten(d.sections).length;
  const min = d.characterCount ? Math.round(d.characterCount / CHARS_PER_MIN) : n * 5;
  return `${n} bölüm · ${min} dk`;
}

/** 2.6 · Belge hazırlanıyor — durum birkaç saniyede bir sorgulanır. */
function Preparing() {
  const { colors } = useTheme();
  const steps = [
    { t: 'Dosya yüklendi', s: 'done' },
    { t: 'Metin çıkarılıyor', s: 'active' },
    { t: 'Konu ağacı oluşturuluyor', s: 'todo' },
  ] as const;
  return (
    <ScrollView contentContainerStyle={styles.center}>
      <VoiceCloud size={170} mode="calm" />
      <Text variant="h2" align="center">
        Belgen hazırlanıyor
      </Text>
      <Text tone="secondary" align="center" style={{ maxWidth: 300 }}>
        Metni çıkarıyor ve başlıklara göre konu ağacını oluşturuyoruz.
      </Text>
      <Card style={styles.steps}>
        {steps.map((st) => (
          <View key={st.t} style={styles.step}>
            <View
              style={[
                styles.stepDot,
                st.s === 'done' && { backgroundColor: colors.primary, borderColor: colors.primary },
                st.s === 'active' && { borderColor: palette.nar, borderWidth: 2 },
                st.s === 'todo' && { borderColor: colors.border },
              ]}
            >
              {st.s === 'done' ? <IconCheck size={14} strokeWidth={2.5} color={colors.onPrimary} /> : null}
              {st.s === 'active' ? <View style={styles.activeDot} /> : null}
            </View>
            <Text variant="body" tone={st.s === 'todo' ? 'secondary' : 'default'} style={{ flex: 1 }}>
              {st.t}
            </Text>
            {st.s === 'active' ? <ActivityIndicator size="small" color={palette.nar} /> : null}
          </View>
        ))}
      </Card>
      <Text variant="caption" tone="secondary" align="center">
        Bu ekrandan çıkabilirsin; işleme arka planda sürer.
      </Text>
      <Button title="Kitaplığa dön" variant="secondary" onPress={() => router.back()} style={{ alignSelf: 'stretch' }} />
    </ScrollView>
  );
}

function Failed({ doc }: { doc: DocumentDetailDto }) {
  const re = useReprocessDocument();
  const { colors } = useTheme();
  return (
    <ScrollView contentContainerStyle={styles.center}>
      <IconBox size={64} tone="accent">
        <IconAlertCircle size={30} strokeWidth={1.75} color={palette.nar} />
      </IconBox>
      <Text variant="h2" align="center">
        Belge işlenemedi
      </Text>
      <Text tone="secondary" align="center">
        {doc.errorMessage ?? 'Beklenmeyen bir hata oluştu.'} Taranmış (fotoğraf) PDF'ler desteklenmez.
      </Text>
      <Button title="Yeniden işle" icon={<IconRefresh size={18} color={colors.onPrimary} />} loading={re.isPending} onPress={() => re.mutate(doc.id)} style={{ alignSelf: 'stretch' }} />
    </ScrollView>
  );
}

/** 2.7 · Konu akışı — başlık hiyerarşisi dikey akış; bölüme dokununca bölüm işlemleri açılır. */
function TopicFlow({ doc }: { doc: DocumentDetailDto }) {
  const { colors } = useTheme();
  const flat = useMemo(() => flatten(doc.sections), [doc.sections]);
  const [selected, setSelected] = useState<Flat | null>(null);
  // Örnek veri: Veri Yapıları belgesinde 3.2'de kalınmış. Gerçekte GET documents/{id}/progress'ten gelecek.
  const current = doc.id === 'vy5' ? Math.max(0, flat.findIndex((f) => f.node.title.startsWith('3.2'))) : -1;
  const doneCount = Math.max(0, current);
  let lastGroup = '';

  return (
    <>
      <ScrollView contentContainerStyle={styles.flow}>
        <View style={styles.flowHead}>
          <Text variant="h1">Konu akışı</Text>
          <Text variant="label" tone="accent">
            {doneCount} / {flat.length}
          </Text>
        </View>
        <ProgressBar value={flat.length ? doneCount / flat.length : 0} />

        {flat.map((f, i) => {
          const showGroup = f.group !== lastGroup && f.node.title !== f.group;
          lastGroup = f.group;
          const state = i < current ? 'done' : i === current ? 'current' : 'next';
          return (
            <View key={f.node.id} style={{ gap: spacing.sm }}>
              {showGroup ? (
                <Text variant="overline" tone="secondary" style={{ marginTop: spacing.sm }}>
                  {f.group.toLocaleUpperCase('tr')}
                </Text>
              ) : null}
              {state === 'current' ? (
                <Pressable
                  accessibilityRole="button"
                  onPress={() =>
                    router.push({ pathname: '/oynatici', params: { docId: doc.id, sectionId: f.node.id, docTitle: doc.title, position: String(i + 1), count: String(flat.length) } })
                  }
                >
                  <View style={[styles.current, { borderColor: palette.nar, backgroundColor: colors.surface }]}>
                    <Text variant="overline" tone="accent">
                      ŞİMDİ DİNLENİYOR
                    </Text>
                    <Text variant="h3">{f.node.title.replace(/^[\d.]+\s*/, '')}</Text>
                    <View style={styles.currentRow}>
                      <Text variant="caption" tone="secondary">
                        04:12 / 11:38
                      </Text>
                      <View style={[styles.resume, { backgroundColor: colors.primary }]}>
                        <IconPlayerPlayFilled size={14} color={colors.onPrimary} />
                        <Text variant="caption" style={{ color: colors.onPrimary }}>
                          Devam et
                        </Text>
                      </View>
                    </View>
                  </View>
                </Pressable>
              ) : (
                <Pressable accessibilityRole="button" onPress={() => setSelected(f)} style={styles.item}>
                  <View
                    style={[
                      styles.check,
                      state === 'done' ? { backgroundColor: colors.primary, borderColor: colors.primary } : { borderColor: colors.border },
                    ]}
                  >
                    {state === 'done' ? <IconCheck size={14} strokeWidth={2.5} color={colors.onPrimary} /> : null}
                  </View>
                  <View style={{ flex: 1 }}>
                    <Text variant="body">{f.node.title}</Text>
                    {state === 'next' && i === current + 1 ? (
                      <Text variant="caption" tone="secondary">
                        Sırada
                      </Text>
                    ) : null}
                  </View>
                </Pressable>
              )}
            </View>
          );
        })}
      </ScrollView>
      <SectionActionsSheet
        docId={doc.id}
        docTitle={doc.title}
        section={
          selected
            ? {
                id: selected.node.id,
                title: selected.node.title.replace(/^[\d.]+\s*/, ''),
                label: `BÖLÜM ${selected.node.title.match(/^[\d.]+/)?.[0] ?? ''}`.trim(),
                position: flat.indexOf(selected) + 1,
                count: flat.length,
              }
            : null
        }
        onClose={() => setSelected(null)}
      />
      <MiniPlayer docId={doc.id} docTitle={doc.title} />
    </>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  headerText: { flex: 1 },
  center: { padding: spacing.xl, alignItems: 'center', gap: spacing.lg },
  steps: { alignSelf: 'stretch', gap: spacing.lg },
  step: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  stepDot: { width: 26, height: 26, borderRadius: 13, borderWidth: 1.5, alignItems: 'center', justifyContent: 'center' },
  activeDot: { width: 10, height: 10, borderRadius: 5, backgroundColor: palette.nar },
  flow: { paddingHorizontal: spacing.xl, paddingBottom: 120, gap: spacing.md },
  flowHead: { flexDirection: 'row', alignItems: 'baseline', justifyContent: 'space-between', marginTop: spacing.sm },
  item: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 48 },
  check: { width: 28, height: 28, borderRadius: 14, borderWidth: 1.5, alignItems: 'center', justifyContent: 'center' },
  current: { borderWidth: 1.5, borderRadius: radius.card, padding: spacing.lg, gap: spacing.xs, marginLeft: 40 },
  currentRow: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', marginTop: spacing.sm },
  resume: { flexDirection: 'row', alignItems: 'center', gap: 6, paddingHorizontal: spacing.md, height: 34, borderRadius: radius.chip },
});
