import { IconBell, IconFileText, IconFlame, IconHeadphones, IconListTree, IconPlayerPlayFilled, IconPlus, IconStack2, IconTarget, IconUpload } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';
import { useQueryClient } from '@tanstack/react-query';

import { useUnreadCount } from '@/api/social';
import { documentsApi, useDocuments } from '@/api/documents';
import { flatten } from '@/features/documents/flatten';
import { VoiceCloud } from '@/components/brand/VoiceCloud';
import { Button, Card, IconBox, ProgressBar, Screen, Text } from '@/components/ui';
import { UploadSheet } from '@/features/documents/UploadSheet';
import { useAuthStore } from '@/store/auth';
import { palette, radius, spacing, useTheme } from '@/theme';

const today = () => new Date().toLocaleDateString('tr-TR', { weekday: 'long', day: 'numeric', month: 'long' }).replace(/^\w/, (c) => c.toLocaleUpperCase('tr'));
const initials = (n?: string) => (n ?? '').split(' ').filter(Boolean).slice(0, 2).map((p) => p[0]?.toLocaleUpperCase('tr')).join('') || 'D';

/** 2.1 · Bugün (ana ekran) · 2.2 · Bugün · ilk kullanım */
export default function TodayScreen() {
  const { colors, dark } = useTheme();
  const user = useAuthStore((s) => s.user);
  const docs = useDocuments();
  const unread = useUnreadCount();
  const [upload, setUpload] = useState(false);
  const firstName = user?.fullName.split(' ')[0] ?? '';
  const list = docs.data ?? [];
  const empty = docs.isSuccess && list.length === 0;
  const continueDoc = list.find((d) => d.id === 'vy5') ?? list.find((d) => d.status === 'Ready');
  const qc = useQueryClient();
  const [opening, setOpening] = useState(false);
  /** Oynat düğmesi konu akışını atlayıp doğrudan oynatıcıyı (ses bulutu) açar. */
  const listen = async () => {
    if (!continueDoc) return;
    setOpening(true);
    try {
      const doc = await qc.fetchQuery({ queryKey: ['document', continueDoc.id], queryFn: () => documentsApi.get(continueDoc.id) });
      const flat = flatten(doc.sections);
      const i = Math.max(0, flat.findIndex((f) => f.node.title.includes('İkili Arama Ağaçları')));
      const f = flat[i];
      if (!f) return router.push({ pathname: '/belge/[id]', params: { id: continueDoc.id } });
      router.push({ pathname: '/oynatici', params: { docId: doc.id, sectionId: f.node.id, docTitle: doc.title, position: String(i + 1), count: String(flat.length) } });
    } finally {
      setOpening(false);
    }
  };

  return (
    <Screen withTabBar>
      <View style={styles.header}>
        <View style={[styles.avatar, { backgroundColor: colors.border }]}>
          <Text variant="label" tone="accent">
            {initials(user?.fullName)}
          </Text>
        </View>
        <View style={{ flex: 1 }}>
          <Text variant="caption" tone="secondary">
            Merhaba {firstName}
          </Text>
          <Text variant="h3">{today()}</Text>
        </View>
        <Pressable accessibilityRole="button" accessibilityLabel={`Bildirimler${unread ? `, ${unread} okunmamış` : ''}`} onPress={() => router.push('/bildirimler')} style={[styles.circle, { backgroundColor: colors.surface, borderColor: colors.border }]}>
          <IconBell size={22} strokeWidth={1.75} color={colors.text} />
          {unread ? (
            <View style={styles.badge}>
              <Text style={styles.badgeText}>{unread}</Text>
            </View>
          ) : null}
        </Pressable>
      </View>

      {empty ? (
        <>
          <Card style={styles.emptyCard}>
            <VoiceCloud size={150} mode="calm" />
            <Text variant="h2" align="center">
              İlk ders notunu yükle
            </Text>
            <Text tone="secondary" align="center">
              PDF ya da Word dosyanı yükle; başlıklara ayıralım ve sesli okuyalım.
            </Text>
            <Button title="Not yükle" icon={<IconUpload size={18} color={colors.onPrimary} />} onPress={() => setUpload(true)} style={{ alignSelf: 'stretch' }} />
          </Card>
          <Text variant="overline" tone="secondary">
            DİNLEMEYE 3 ADIMDA BAŞLA
          </Text>
          <View style={styles.stepsRow}>
            {[
              { i: IconUpload, t: '1 · Yükle' },
              { i: IconListTree, t: '2 · Bölüm' },
              { i: IconHeadphones, t: '3 · Dinle' },
            ].map((s) => (
              <Card key={s.t} style={styles.stepCard}>
                <s.i size={22} strokeWidth={1.75} color={colors.text} />
                <Text variant="caption">{s.t}</Text>
              </Card>
            ))}
          </View>
        </>
      ) : (
        <>
          {continueDoc ? (
            <Pressable accessibilityRole="button" onPress={() => router.push({ pathname: '/belge/[id]', params: { id: continueDoc.id } })}>
              <View style={[styles.continue, { backgroundColor: colors.inverse }]}>
                <Text variant="overline" style={{ color: dark ? palette.nar : colors.onInverseSecondary }}>
                  DEVAM ET
                </Text>
                <Text variant="h2" style={{ color: colors.onInverse }}>
                  İkili Arama Ağaçları
                </Text>
                <Text variant="caption" style={{ color: colors.onInverseSecondary }}>
                  {continueDoc.title.split(' – ')[0]} · 7 dk kaldı
                </Text>
                <View style={styles.continueRow}>
                  <View style={{ flex: 1 }}>
                    <ProgressBar value={0.62} />
                  </View>
                  <Pressable
                    accessibilityRole="button"
                    accessibilityLabel="Kaldığın yerden dinle"
                    hitSlop={8}
                    disabled={opening}
                    onPress={listen}
                    style={[styles.play, { backgroundColor: palette.nar }]}
                  >
                    {opening ? <ActivityIndicator color={palette.beyaz} /> : <IconPlayerPlayFilled size={22} color={palette.beyaz} />}
                  </Pressable>
                </View>
              </View>
            </Pressable>
          ) : null}

          <View style={styles.grid}>
            <Card style={styles.tile}>
              <IconFlame size={22} strokeWidth={1.75} color={colors.accent} />
              <Text variant="h3">5 gün</Text>
              <Text variant="caption" tone="secondary">
                çalışma serisi
              </Text>
            </Card>
            <Card style={styles.tile}>
              <IconStack2 size={22} strokeWidth={1.75} color={colors.text} />
              <Text variant="h3">12 kart</Text>
              <Text variant="caption" tone="secondary">
                bugün tekrar
              </Text>
              <ProgressBar value={0.3} height={4} />
            </Card>
            <Card style={styles.tile}>
              <IconTarget size={22} strokeWidth={1.75} color={colors.text} />
              <Text variant="h3">%80</Text>
              <Text variant="caption" tone="secondary">
                son test
              </Text>
            </Card>
            <Pressable accessibilityRole="button" onPress={() => setUpload(true)} style={[styles.tile, styles.upload, { backgroundColor: colors.border }]}>
              <IconBox size={40}>
                <IconPlus size={22} color={colors.text} />
              </IconBox>
              <Text variant="label">Not yükle</Text>
            </Pressable>
          </View>

          <Text variant="h3">Son belgeler</Text>
          {list.slice(0, 3).map((d) => (
            <Pressable key={d.id} accessibilityRole="button" onPress={() => router.push({ pathname: '/belge/[id]', params: { id: d.id } })} style={styles.recent}>
              <IconBox size={40}>
                <IconFileText size={18} strokeWidth={1.75} color={colors.textSecondary} />
              </IconBox>
              <Text variant="body" numberOfLines={1} style={{ flex: 1 }}>
                {d.title}
              </Text>
            </Pressable>
          ))}
        </>
      )}

      <UploadSheet visible={upload} onClose={() => setUpload(false)} />
    </Screen>
  );
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  avatar: { width: 46, height: 46, borderRadius: 23, alignItems: 'center', justifyContent: 'center' },
  circle: { width: 46, height: 46, borderRadius: 23, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  badge: { position: 'absolute', top: -2, right: -2, minWidth: 18, height: 18, borderRadius: 9, backgroundColor: palette.nar, alignItems: 'center', justifyContent: 'center', paddingHorizontal: 4 },
  badgeText: { color: palette.beyaz, fontSize: 11, fontWeight: '700' },
  continue: { borderRadius: radius.card, padding: spacing.xl, gap: spacing.xs },
  continueRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.lg, marginTop: spacing.md },
  play: { width: 52, height: 52, borderRadius: 26, alignItems: 'center', justifyContent: 'center' },
  grid: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.md },
  tile: { width: '47%', flexGrow: 1, minHeight: 132, gap: spacing.xs, justifyContent: 'flex-end' },
  upload: { borderRadius: radius.card, alignItems: 'center', justifyContent: 'center', padding: spacing.lg },
  recent: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 48 },
  emptyCard: { alignItems: 'center', gap: spacing.md, paddingVertical: spacing.xl },
  stepsRow: { flexDirection: 'row', gap: spacing.md },
  stepCard: { flex: 1, alignItems: 'center', gap: spacing.sm, paddingVertical: spacing.lg },
});
