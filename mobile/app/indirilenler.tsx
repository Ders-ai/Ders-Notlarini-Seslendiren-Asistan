import { IconChevronLeft, IconCloudDownload, IconHeadphones, IconInfoCircle, IconTrash, IconWifi } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useEffect } from 'react';
import { ActivityIndicator, Alert, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { DOWNLOAD_QUOTA_MB, takeDownloadError, usersApi, useDownloads, type DownloadItem } from '@/api/users';
import { Card, IconBox, IconButton, Notice, ProgressBar, Text, Toggle } from '@/components/ui';
import { Row, Section } from '@/features/settings/Rows';
import { useSettingsStore } from '@/store/settings';
import { fonts, palette, spacing, useTheme } from '@/theme';

/** 6.6 · İndirilen sesler (FG-9, 8. hafta çevrimdışı dinleme). Şimdilik örnek veriyle; indirme altyapısı 8. haftada bağlanacak. */
export default function DownloadsScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const q = useDownloads();
  const { wifiOnly, setWifiOnly } = useSettingsStore();
  const list = q.data ?? [];
  const used = list.filter((d) => d.progress == null).reduce((a, d) => a + d.sizeMb, 0);

  // Arka planda biten bir indirme bozuk ya da yarım kaldıysa bir kez haber ver.
  useEffect(() => {
    const err = takeDownloadError();
    if (err) Alert.alert('İndirme tamamlanamadı', err);
  }, [q.data]);

  const remove = (d: DownloadItem) =>
    Alert.alert(d.title, d.progress != null ? 'İndirme iptal edilsin mi?' : 'Bu ses cihazdan silinsin mi? İnternet varken tekrar dinleyebilirsin.', [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: d.progress != null ? 'İptal et' : 'Sil',
        style: 'destructive',
        onPress: async () => (await usersApi.removeDownload(d.id), qc.invalidateQueries({ queryKey: ['downloads'] })),
      },
    ]);

  const removeAll = () =>
    Alert.alert('Tümünü sil', 'İndirilen tüm sesler cihazdan silinecek.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Tümünü sil', style: 'destructive', onPress: async () => (await usersApi.removeAllDownloads(), qc.invalidateQueries({ queryKey: ['downloads'] })) },
    ]);

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="h3" style={{ flex: 1 }}>
          İndirilen sesler
        </Text>
        {list.some((d) => d.progress == null) ? (
          <IconButton label="Tümünü sil" onPress={removeAll}>
            <IconTrash size={20} strokeWidth={1.75} color={colors.text} />
          </IconButton>
        ) : null}
      </View>
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body}>
        <Card style={{ gap: spacing.md }}>
          <View style={styles.storeHead}>
            <IconBox size={44} tone="accent">
              <IconCloudDownload size={20} strokeWidth={1.75} color={palette.nar} />
            </IconBox>
            <View style={{ flex: 1 }}>
              <Text variant="label">Çevrimdışı dinleme</Text>
              <Text variant="caption" tone="secondary">
                Cihazda kullanılan
              </Text>
            </View>
            <Text style={{ fontFamily: fonts.semibold, fontSize: 15, color: colors.text }}>
              {used} MB <Text variant="caption" tone="secondary">/ {DOWNLOAD_QUOTA_MB} MB</Text>
            </Text>
          </View>
          <ProgressBar value={used / DOWNLOAD_QUOTA_MB} />
        </Card>

        <Section>
          <Row icon={IconWifi} title="Yalnızca Wi-Fi ile indir" right={<Toggle value={wifiOnly} onValueChange={setWifiOnly} accessibilityLabel="Yalnızca Wi-Fi ile indir" />} last />
        </Section>

        <Text variant="overline" tone="secondary">
          BÖLÜMLER · {list.length}
        </Text>
        {q.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
        {!q.isLoading && list.length === 0 ? (
          <Card>
            <Text variant="label">İndirilmiş ses yok</Text>
            <Text variant="caption" tone="secondary">
              Bir bölümün menüsünden "Sesi indir"i seçince internetsiz dinleyebilirsin.
            </Text>
          </Card>
        ) : null}
        {list.map((d) => (
          <View key={d.id} style={styles.item}>
            <IconBox size={44}>
              {d.progress != null ? <ActivityIndicator color={palette.nar} /> : <IconHeadphones size={20} strokeWidth={1.75} color={colors.text} />}
            </IconBox>
            <View style={{ flex: 1, gap: 4 }}>
              <Text variant="label" numberOfLines={1}>
                {d.title}
              </Text>
              {d.progress != null ? (
                <>
                  <Text variant="caption" tone="accent">
                    İndiriliyor · %{Math.round(d.progress * 100)}
                  </Text>
                  <ProgressBar value={d.progress} height={4} />
                </>
              ) : (
                <Text variant="caption" tone="secondary">
                  {d.subject} · {d.progress != null && !d.sizeMb ? 'ses hazırlanıyor…' : `${d.minutes} dk · ${d.sizeMb} MB`}
                </Text>
              )}
            </View>
            <Pressable accessibilityRole="button" accessibilityLabel={`${d.title} ${d.progress != null ? 'indirmesini iptal et' : 'sil'}`} hitSlop={8} onPress={() => remove(d)} style={styles.del}>
              <IconTrash size={18} strokeWidth={1.75} color={colors.textSecondary} />
            </Pressable>
          </View>
        ))}
        <Notice icon={<IconInfoCircle size={18} color={colors.textSecondary} />}>Çevrimdışı dinleme konumu bağlantı gelince eşitlenir.</Notice>
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.lg },
  storeHead: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  item: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 60 },
  del: { width: 40, height: 40, alignItems: 'center', justifyContent: 'center' },
});
