import { IconCheck, IconChevronLeft, IconInfoCircle } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Alert, KeyboardAvoidingView, Platform, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { DAILY_REPORT_LIMIT, REPORT_REASONS, socialApi } from '@/api/social';
import { Button, IconButton, Input, Notice, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

/** 5.3 · İçeriği şikâyet et. Günde en fazla 5 şikâyet; yöneticiler inceler (Bölüm 7). */
export default function ReportScreen() {
  const { shareId, title, owner } = useLocalSearchParams<{ shareId: string; title: string; owner: string }>();
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [reason, setReason] = useState<string | null>(null);
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);

  const send = async () => {
    if (!reason) return;
    setBusy(true);
    try {
      await socialApi.report(shareId, note.trim() ? `${reason}: ${note.trim()}` : reason);
      qc.invalidateQueries({ queryKey: ['feed'] });
      router.back();
      Alert.alert('Şikâyetin alındı', 'Yöneticiler inceleyip sonucu bildirim olarak iletecek.');
    } catch (e) {
      Alert.alert('Gönderilemedi', e instanceof Error ? e.message : '');
    } finally {
      setBusy(false);
    }
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Akışa dön" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="label" tone="secondary">
          Akış
        </Text>
      </View>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView overScrollMode="never" contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
          <View style={{ gap: 4 }}>
            <Text variant="h1">İçeriği şikâyet et</Text>
            <Text tone="secondary">
              {title} · {owner}
            </Text>
          </View>
          <View accessibilityRole="radiogroup" style={{ gap: spacing.sm }}>
            {REPORT_REASONS.map((r) => {
              const sel = reason === r;
              return (
                <Pressable
                  key={r}
                  accessibilityRole="radio"
                  accessibilityState={{ selected: sel }}
                  onPress={() => setReason(r)}
                  style={[styles.option, { backgroundColor: colors.surface, borderColor: sel ? palette.nar : colors.border, borderWidth: sel ? 1.5 : 1 }]}
                >
                  <Text variant="label" style={{ flex: 1 }}>
                    {r}
                  </Text>
                  <View style={[styles.radio, { borderColor: sel ? palette.nar : colors.border }, sel && { backgroundColor: palette.nar }]}>
                    {sel ? <IconCheck size={14} strokeWidth={2.5} color={palette.beyaz} /> : null}
                  </View>
                </Pressable>
              );
            })}
          </View>
          <Input label="Açıklama (isteğe bağlı)" value={note} onChangeText={setNote} multiline maxLength={500} style={{ minHeight: 90, textAlignVertical: 'top' }} />
          <Notice icon={<IconInfoCircle size={18} color={colors.textSecondary} />}>
            Günde en fazla {DAILY_REPORT_LIMIT} içerik şikâyet edebilirsin. Yöneticiler inceler.
          </Notice>
        </ScrollView>
        <View style={styles.footer}>
          <Button title="Şikâyeti gönder" variant="danger" loading={busy} disabled={!reason} onPress={send} />
        </View>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { padding: spacing.xl, gap: spacing.lg },
  option: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.lg, minHeight: 56, borderRadius: radius.input },
  radio: { width: 24, height: 24, borderRadius: 12, borderWidth: 1.5, alignItems: 'center', justifyContent: 'center' },
  footer: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xl, paddingTop: spacing.sm },
});
