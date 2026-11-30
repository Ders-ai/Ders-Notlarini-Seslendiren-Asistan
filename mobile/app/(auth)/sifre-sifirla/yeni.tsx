import { IconCircleCheck } from '@tabler/icons-react-native';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { ApiError, authApi } from '@/api/auth';
import { BackButton, Button, PasswordInput, Screen, StepFooter, Text } from '@/components/ui';
import { isStrongPassword, passwordRules, passwordScore } from '@/lib/validation';
import { palette, spacing, useTheme } from '@/theme';

const LABELS = ['Çok zayıf şifre', 'Zayıf şifre', 'Orta şifre', 'İyi şifre', 'Güçlü şifre'];

/** 1.8 · Yeni şifre — kaydedilince tüm cihazlardaki oturumlar kapatılır (backend). */
export default function NewPasswordScreen() {
  const { colors } = useTheme();
  const { email = '', code = '' } = useLocalSearchParams<{ email: string; code: string }>();
  const [password, setPassword] = useState('');
  const [repeat, setRepeat] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  const score = passwordScore(password);
  const match = repeat.length > 0 && repeat === password;
  const missing = passwordRules.filter((r) => !r.test(password)).map((r) => r.label.toLowerCase());

  const submit = async () => {
    setLoading(true);
    setError(null);
    try {
      await authApi.resetPassword({ email, code, newPassword: password });
      setDone(true);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Beklenmeyen bir hata oluştu.');
    } finally {
      setLoading(false);
    }
  };

  if (done) {
    return (
      <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
        <View style={styles.done}>
          <IconCircleCheck size={56} strokeWidth={1.5} color={palette.nar} />
          <Text variant="h2" align="center">
            Şifren güncellendi
          </Text>
          <Text tone="secondary" align="center">
            Yeni şifrenle giriş yapabilirsin. Diğer cihazlardaki oturumların kapatıldı.
          </Text>
        </View>
        <Button title="Giriş yap" onPress={() => router.dismissTo('/giris')} />
      </Screen>
    );
  }

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <BackButton />
      <Text variant="h1">Yeni şifre belirle</Text>
      <Text tone="secondary">Güvenliğin için tüm cihazlardaki oturumların kapatılacak.</Text>

      <PasswordInput label="Yeni şifre" value={password} onChangeText={setPassword} autoComplete="new-password" textContentType="newPassword" error={error ?? undefined} />
      <View style={styles.meter} accessibilityLabel={LABELS[score]}>
        <View style={styles.bars}>
          {[0, 1, 2, 3].map((i) => (
            <View key={i} style={[styles.bar, { backgroundColor: i < score ? palette.nar : colors.border }]} />
          ))}
        </View>
        <Text variant="caption" tone={score === 4 ? 'default' : 'secondary'} style={score === 4 ? { fontWeight: '700' } : undefined}>
          {password ? (score === 4 ? LABELS[4] : `Eksik: ${missing.join(', ')}`) : ' '}
        </Text>
      </View>

      <PasswordInput
        label="Yeni şifre (tekrar)"
        value={repeat}
        onChangeText={setRepeat}
        autoComplete="new-password"
        error={repeat.length > 0 && !match ? 'Şifreler aynı değil.' : undefined}
      />

      <Button title="Şifreyi kaydet" onPress={submit} loading={loading} disabled={!isStrongPassword(password) || !match} />
      {error ? <Button title="Kodu yeniden gir" variant="ghost" onPress={() => router.back()} /> : null}
      <StepFooter step={3} total={3} />
    </Screen>
  );
}

const styles = StyleSheet.create({
  content: { flexGrow: 1, gap: spacing.lg },
  meter: { gap: spacing.xs, marginTop: -spacing.sm },
  bars: { flexDirection: 'row', gap: spacing.xs },
  bar: { flex: 1, height: 5, borderRadius: 3 },
  done: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: spacing.md },
});
