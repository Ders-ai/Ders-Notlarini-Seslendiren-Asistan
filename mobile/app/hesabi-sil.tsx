import { IconTrash, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { usersApi } from '@/api/users';
import { BackButton, Button, Card, IconBox, PasswordInput, Text } from '@/components/ui';
import { useAuthStore } from '@/store/auth';
import { palette, spacing, useTheme } from '@/theme';

const ITEMS = ['Tüm belgeler ve sesler', 'Özetler, desteler ve testler', 'Paylaşımlar ve grup üyelikleri', 'Profil bilgileri ve oturumlar'];

/** 6.4 · Hesabı sil (KVKK). Şifreyle onaylanır; geri alınamaz. */
export default function DeleteAccountScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const clearSession = useAuthStore((s) => s.clearSession);
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | undefined>();
  const [busy, setBusy] = useState(false);

  const remove = async () => {
    setBusy(true);
    setError(undefined);
    try {
      await usersApi.deleteAccount(password);
      qc.clear();
      await clearSession();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Hesap silinemedi.');
      setBusy(false);
    }
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <BackButton />
      </View>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView overScrollMode="never" contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
          <IconBox size={56} tone="accent">
            <IconTrash size={26} strokeWidth={1.75} color={palette.nar} />
          </IconBox>
          <Text variant="h1">Hesabını silmek üzeresin</Text>
          <Text tone="secondary">KVKK kapsamında aşağıdakiler kalıcı olarak silinir:</Text>
          <Card style={{ gap: spacing.md }}>
            {ITEMS.map((t) => (
              <View key={t} style={styles.item}>
                <IconX size={18} strokeWidth={2} color={palette.nar} />
                <Text>{t}</Text>
              </View>
            ))}
          </Card>
          <PasswordInput label="Onaylamak için şifreni gir" value={password} onChangeText={(v) => (setPassword(v), setError(undefined))} error={error} autoComplete="current-password" />
        </ScrollView>
        <View style={styles.footer}>
          <Button title="Hesabımı kalıcı olarak sil" variant="danger" loading={busy} disabled={password.length < 8} onPress={remove} />
          <Button title="Vazgeç" variant="ghost" onPress={() => router.back()} />
        </View>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { padding: spacing.xl, gap: spacing.lg },
  item: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  footer: { paddingHorizontal: spacing.xl, paddingBottom: spacing.lg, gap: spacing.xs },
});
