import { IconCheck, IconClipboardList, IconLock, IconLogout } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Alert, KeyboardAvoidingView, Platform, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { adminApi, SUSPEND_OPTIONS, useAdminUser } from '@/api/admin';
import { Avatar, Button, Card, Chip, Input, Text } from '@/components/ui';
import { AdminHeader } from '@/features/admin/AdminHeader';
import { palette, spacing, useTheme } from '@/theme';

/** 7.4 · Kullanıcıyı askıya al (PUT admin/users/{id}/status). Askıdaki kullanıcı için "Askıyı kaldır" gösterilir. */
export default function SuspendScreen() {
  const { userId } = useLocalSearchParams<{ userId: string }>();
  const { colors } = useTheme();
  const qc = useQueryClient();
  const u = useAdminUser(userId);
  const [days, setDays] = useState<number | null>(7);
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);

  if (!u.data)
    return (
      <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
        <AdminHeader title="Askıya al" />
        <ActivityIndicator color={palette.nar} style={{ marginTop: 60 }} />
      </SafeAreaView>
    );
  const d = u.data;
  const label = SUSPEND_OPTIONS.find((o) => o.days === days)?.label ?? '';

  const submit = async (suspend: boolean) => {
    setBusy(true);
    try {
      await adminApi.setStatus(d.id, suspend, suspend ? days : null, reason.trim());
      qc.invalidateQueries({ queryKey: ['admin'] });
      router.back();
    } catch (e) {
      Alert.alert('Kaydedilemedi', e instanceof Error ? e.message : '');
    } finally {
      setBusy(false);
    }
  };

  const confirm = () =>
    d.role === 'Admin'
      ? Alert.alert('Yapılamaz', 'Yönetici hesapları askıya alınamaz.')
      : Alert.alert(`${label} askıya al`, `${d.fullName} ${days ? `${label} boyunca` : 'süresiz olarak'} giriş yapamayacak.`, [
          { text: 'Vazgeç', style: 'cancel' },
          { text: 'Askıya al', style: 'destructive', onPress: () => void submit(true) },
        ]);

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <AdminHeader title={d.suspended ? 'Askıyı kaldır' : 'Askıya al'} />
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView overScrollMode="never" contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
          <Card style={styles.user}>
            <Avatar name={d.fullName} size={48} />
            <View style={{ flex: 1 }}>
              <Text variant="label">{d.fullName}</Text>
              <Text variant="caption" tone="secondary">
                {d.removedContents} kaldırılmış içerik · {d.reports} şikâyet
              </Text>
              {d.suspended ? (
                <Text variant="caption" tone="accent">
                  Askıda{d.suspendedUntil ? ` · ${new Date(d.suspendedUntil).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long' })} tarihine kadar` : ' · süresiz'}
                </Text>
              ) : null}
            </View>
          </Card>

          {!d.suspended ? (
            <>
              <Text variant="overline" tone="secondary">
                SÜRE
              </Text>
              <View style={styles.chips}>
                {SUSPEND_OPTIONS.map((o) => (
                  <Chip key={o.label} label={o.label} active={days === o.days} onPress={() => setDays(o.days)} />
                ))}
              </View>
            </>
          ) : null}

          <Input label="Gerekçe" placeholder="Denetim kaydına yazılır (zorunlu)" value={reason} onChangeText={setReason} multiline maxLength={500} style={{ minHeight: 90, textAlignVertical: 'top' }} />

          {!d.suspended ? (
            <Card style={{ gap: spacing.md }}>
              {[
                { i: IconLogout, t: 'Tüm oturumları kapatılır' },
                { i: IconLock, t: days ? 'Süre dolana kadar giriş yapamaz' : 'Askı kaldırılana kadar giriş yapamaz' },
                { i: IconClipboardList, t: 'İşlem denetim kaydına yazılır' },
              ].map((x) => (
                <View key={x.t} style={styles.fact}>
                  <x.i size={18} strokeWidth={1.75} color={colors.textSecondary} />
                  <Text variant="caption">{x.t}</Text>
                </View>
              ))}
            </Card>
          ) : null}
        </ScrollView>
        <View style={styles.footer}>
          {d.suspended ? (
            <Button title="Askıyı kaldır" icon={<IconCheck size={18} color={colors.onPrimary} />} loading={busy} disabled={reason.trim().length < 5} onPress={() => void submit(false)} />
          ) : (
            <Button title={`${label} askıya al`} variant="danger" loading={busy} disabled={reason.trim().length < 5} onPress={confirm} />
          )}
        </View>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xl, gap: spacing.md },
  user: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  chips: { flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' },
  fact: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  footer: { paddingHorizontal: spacing.xl, paddingBottom: spacing.lg, paddingTop: spacing.sm },
});
