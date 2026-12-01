import { IconChevronLeft } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { KeyboardAvoidingView, Platform, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { socialApi } from '@/api/social';
import { Button, CodeInput, IconButton, Text } from '@/components/ui';
import { spacing, useTheme } from '@/theme';

/** 5.8 · Kodla gruba katıl (8 karakter, harf ve rakam). */
export default function JoinGroupScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [code, setCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const join = async () => {
    setBusy(true);
    setError(null);
    try {
      const g = await socialApi.join(code);
      qc.invalidateQueries({ queryKey: ['groups'] });
      router.replace({ pathname: '/grup/[id]', params: { id: g.id } });
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Gruba katılınamadı.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
      </View>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={styles.body}>
        <View style={{ gap: spacing.sm }}>
          <Text variant="h1">Gruba katıl</Text>
          <Text tone="secondary">Arkadaşının paylaştığı 8 karakterlik kodu gir.</Text>
        </View>
        <CodeInput value={code} onChange={(v) => (setCode(v), setError(null))} length={8} alphanumeric error={!!error} />
        {error ? (
          <Text variant="caption" tone="accent" accessibilityLiveRegion="polite">
            {error}
          </Text>
        ) : null}
        <View style={{ flex: 1 }} />
        <Button title="Gruba katıl" loading={busy} disabled={code.length !== 8} onPress={join} />
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { flex: 1, padding: spacing.xl, gap: spacing.lg },
});
