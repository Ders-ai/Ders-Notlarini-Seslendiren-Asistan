import { IconClock, IconMail, IconShieldLock } from '@tabler/icons-react-native';
import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { ApiError } from '@/api/auth';
import { BackButton, Button, IconBox, Input, Notice, PasswordInput, Screen, Text } from '@/components/ui';
import { isEmail } from '@/lib/validation';
import { useAuthStore } from '@/store/auth';
import { palette, spacing, useTheme } from '@/theme';

/**
 * Yönetici girişi (Bölüm 7). Öğrenci girişinden ayrıdır: rolü Admin olmayan hesap kabul edilmez,
 * girişten sonra uygulama yalnızca Yönetim Paneli olarak açılır. Asıl koruma sunucudaki AdminOnly politikasıdır.
 */
export default function AdminLoginScreen() {
  const { colors } = useTheme();
  const signInAdmin = useAuthStore((s) => s.signInAdmin);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [limited, setLimited] = useState<string | null>(null);
  const canSubmit = isEmail(email) && password.length > 0 && !loading;

  const submit = async () => {
    setLoading(true);
    setError(null);
    try {
      await signInAdmin(email, password);
    } catch (e) {
      const err = e instanceof ApiError ? e : null;
      if (err?.kind === 'rateLimited') {
        setLimited(err.message);
        setTimeout(() => setLimited(null), 60_000);
      } else if (err?.message === 'Bu hesabın yönetici yetkisi yok.') setError(err.message);
      else setError(err?.kind === 'network' ? err.message : 'E-posta veya şifre hatalı.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <BackButton />
      <View style={styles.head}>
        <IconBox size={56} tone="accent">
          <IconShieldLock size={26} strokeWidth={1.75} color={palette.nar} />
        </IconBox>
        <Text variant="h1">Yönetici girişi</Text>
        <Text tone="secondary">Yalnızca yönetici yetkisi olan hesaplar girebilir. Giriş yapınca Yönetim Paneli açılır.</Text>
      </View>
      <Input
        label="E-posta"
        value={email}
        onChangeText={(t) => (setEmail(t), setError(null))}
        keyboardType="email-address"
        autoCapitalize="none"
        autoComplete="email"
        textContentType="emailAddress"
        error={error ? ' ' : undefined}
        icon={<IconMail size={18} strokeWidth={1.75} color={colors.textSecondary} />}
      />
      <PasswordInput
        label="Şifre"
        value={password}
        onChangeText={(t) => (setPassword(t), setError(null))}
        autoComplete="current-password"
        textContentType="password"
        error={error ?? undefined}
        returnKeyType="go"
        onSubmitEditing={() => canSubmit && submit()}
      />
      <Button title="Panele giriş yap" onPress={submit} loading={loading} disabled={!canSubmit || !!limited} />
      {limited ? (
        <Notice icon={<IconClock size={18} strokeWidth={1.75} color={colors.text} />}>
          <Text variant="caption">{limited}</Text>
        </Notice>
      ) : null}
      <View style={{ flex: 1 }} />
      <Text variant="caption" tone="secondary" align="center" style={{ paddingBottom: spacing.lg }}>
        Yapılan her işlem denetim kaydına yazılır.
      </Text>
    </Screen>
  );
}

const styles = StyleSheet.create({
  content: { flexGrow: 1, paddingTop: spacing.md },
  head: { gap: spacing.sm, marginBottom: spacing.sm, marginTop: spacing.md },
});
