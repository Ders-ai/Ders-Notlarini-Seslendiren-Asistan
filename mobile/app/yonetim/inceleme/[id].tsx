import { IconBan, IconExternalLink } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { ActivityIndicator, Alert, KeyboardAvoidingView, Platform, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { adminApi, useReportGroups } from '@/api/admin';
import { contentLabel } from '@/api/social';
import { Avatar, Button, Card, Input, Text } from '@/components/ui';
import { AdminHeader } from '@/features/admin/AdminHeader';
import { PRIVACY_LABEL } from '@/features/settings/PrivacySheet';
import { palette, radius, spacing, useTheme } from '@/theme';

/** 7.3 · İçerik inceleme (PUT admin/reports/{id}). Karar gerekçesi zorunlu, denetim kaydına yazılır ve sonradan değiştirilemez. */
export default function ReviewScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const qc = useQueryClient();
  const q = useReportGroups();
  const g = q.data?.find((x) => x.sharedContentId === id);
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState<3 | 4 | null>(null);
  const closed = (g?.status ?? 0) >= 2;

  // İnceleme ekranı açılınca "Açık" şikâyetler "İncelemede"ye geçer (iki yönetici aynı işi yapmasın).
  useEffect(() => {
    if (g && g.status === 0) void adminApi.startReview(g).then(() => qc.invalidateQueries({ queryKey: ['admin', 'reports'] }));
  }, [g?.sharedContentId]); // eslint-disable-line react-hooks/exhaustive-deps

  if (!g)
    return (
      <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
        <AdminHeader title="İçerik inceleme" />
        {q.isLoading ? <ActivityIndicator color={palette.nar} style={{ marginTop: 60 }} /> : <Text align="center">Şikâyet bulunamadı.</Text>}
      </SafeAreaView>
    );

  const decide = (decision: 3 | 4) => {
    const go = async () => {
      setBusy(decision);
      try {
        await adminApi.decide(g, decision, note.trim());
        qc.invalidateQueries({ queryKey: ['admin'] });
        router.back();
      } catch (e) {
        Alert.alert('Kaydedilemedi', e instanceof Error ? e.message : '');
      } finally {
        setBusy(null);
      }
    };
    if (decision === 3)
      Alert.alert('İçeriği kaldır', `“${g.title}” akıştan kaldırılacak ve sahibine bildirilecek.`, [
        { text: 'Vazgeç', style: 'cancel' },
        { text: 'Kaldır', style: 'destructive', onPress: go },
      ]);
    else void go();
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <AdminHeader title="İçerik inceleme" />
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
          <Card style={{ gap: spacing.md }}>
            <View style={[styles.tag, { backgroundColor: colors.border }]}>
              <Text variant="caption">
                {contentLabel(g.contentType)} · {PRIVACY_LABEL[g.visibility]}
              </Text>
            </View>
            <Text variant="h2">{g.title}</Text>
            <View style={styles.owner}>
              <Avatar name={g.ownerName} size={40} />
              <Pressable accessibilityRole="button" style={{ flex: 1 }} onPress={() => g.ownerId && router.push({ pathname: '/yonetim/askiya-al', params: { userId: g.ownerId } })}>
                <Text variant="label">{g.ownerName}</Text>
                <Text variant="caption" tone={g.priorViolations ? 'accent' : 'secondary'}>
                  {g.priorViolations ? `${g.priorViolations} önceki ihlal` : 'Önceki ihlal yok'}
                </Text>
              </Pressable>
              <Pressable
                accessibilityRole="button"
                hitSlop={8}
                onPress={() => Alert.alert(g.title, 'İçerik önizlemesi sunucudaki paylaşım bağlandığında açılacak.')}
                style={styles.open}
              >
                <Text variant="label" tone="accent">
                  İçeriği aç
                </Text>
                <IconExternalLink size={14} color={palette.nar} />
              </Pressable>
            </View>
          </Card>

          <Card style={{ gap: spacing.sm }}>
            <Text variant="label">Şikâyet nedenleri ({g.count})</Text>
            {g.reasons.map((r) => (
              <View key={r.reason} style={styles.reason}>
                <Text style={{ flex: 1 }}>{r.reason}</Text>
                <View style={[styles.n, { backgroundColor: colors.border }]}>
                  <Text variant="caption">{r.count}</Text>
                </View>
              </View>
            ))}
            {g.notes.map((n) => (
              <Text key={n} variant="caption" tone="secondary">
                “{n}”
              </Text>
            ))}
          </Card>

          {closed ? (
            <Card>
              <Text variant="label">{g.status === 3 ? 'İçerik kaldırıldı' : 'Şikâyet reddedildi'}</Text>
              <Text variant="caption" tone="secondary">
                Karar denetim kaydına yazıldı ve değiştirilemez.
              </Text>
            </Card>
          ) : (
            <Input label="Karar gerekçesi" placeholder="Denetim kaydına yazılır (zorunlu)" value={note} onChangeText={setNote} multiline maxLength={500} style={{ minHeight: 90, textAlignVertical: 'top' }} />
          )}
          <Text variant="caption" tone="secondary">
            Reddedilirse otomatik gizlenen içerik yeniden yayına alınır. Her karar denetim kaydına yazılır; sonradan düzenlenemez.
          </Text>
        </ScrollView>
        {!closed ? (
          <View style={styles.footer}>
            <View style={styles.row}>
              <Button title="Şikâyeti reddet" variant="secondary" loading={busy === 4} disabled={note.trim().length < 5 || !!busy} onPress={() => decide(4)} style={{ flex: 1 }} />
              <Button title="İçeriği kaldır" variant="danger" loading={busy === 3} disabled={note.trim().length < 5 || !!busy} onPress={() => decide(3)} style={{ flex: 1 }} />
            </View>
            <Pressable accessibilityRole="button" onPress={() => g.ownerId && router.push({ pathname: '/yonetim/askiya-al', params: { userId: g.ownerId } })} style={styles.suspend}>
              <IconBan size={16} color={colors.text} />
              <Text variant="label">Kullanıcıyı askıya al</Text>
            </Pressable>
          </View>
        ) : null}
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xl, gap: spacing.md },
  tag: { alignSelf: 'flex-start', paddingHorizontal: spacing.md, height: 26, borderRadius: radius.chip, justifyContent: 'center' },
  owner: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  open: { flexDirection: 'row', alignItems: 'center', gap: 4, minHeight: 44 },
  reason: { flexDirection: 'row', alignItems: 'center', minHeight: 32 },
  n: { minWidth: 26, height: 26, borderRadius: 13, alignItems: 'center', justifyContent: 'center', paddingHorizontal: 6 },
  footer: { paddingHorizontal: spacing.xl, paddingBottom: spacing.lg, paddingTop: spacing.sm, gap: spacing.xs },
  row: { flexDirection: 'row', gap: spacing.sm },
  suspend: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 6, minHeight: 44 },
});
