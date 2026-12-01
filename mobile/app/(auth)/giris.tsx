import { IconClock, IconMail } from '@tabler/icons-react-native';
import { Link, router } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ApiError } from '@/api/auth';
import { LogoMark } from '@/components/brand/Logo';
import { Button, Input, Notice, PasswordInput, Screen, Text } from '@/components/ui';
import { isEmail } from '@/lib/validation';
import { useAuthStore } from '@/store/auth';
import { spacing, useTheme } from '@/theme';

/** 1.3 Giriş · 1.4 hata durumları. Hatalı girişte tek mesaj gösterilir (kayıtlı e-postalar sızmasın). */
export default function LoginScreen() {
  const { colors } = useTheme();
  const signIn = useAuthStore((s) => s.signIn);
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
      await signIn(email, password);
      // Oturum açılınca korumalı ekranlar (sekmeler) kendiliğinden açılır.
    } catch (e) {
      const err = e instanceof ApiError ? e : null;
      if (err?.kind === 'rateLimited') {
        setLimited(err.message);
        setTimeout(() => setLimited(null), 60_000);
      }
      else setError(err?.kind === 'network' ? err.message : 'E-posta veya şifre hatalı.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <View style={styles.head}>
        <LogoMark size={52} />
        <Text variant="h1">Tekrar hoş geldin</Text>
        <Text tone="secondary">Kaldığın yerden dinlemeye devam et.</Text>
      </View>

      <Input
        label="E-posta"
        value={email}
        onChangeText={(t) => {
          setEmail(t);
          setError(null);
        }}
        keyboardType="email-address"
        autoCapitalize="none"
        autoComplete="email"
        textContentType="emailAddress"
        placeholder="ornek@firat.edu.tr"
        error={error ? ' ' : undefined}
        icon={<IconMail size={18} strokeWidth={1.75} color={colors.textSecondary} />}
      />
      <PasswordInput
        label="Şifre"
        value={password}
        onChangeText={(t) => {
          setPassword(t);
          setError(null);
        }}
        autoComplete="current-password"
        textContentType="password"
        placeholder="••••••••"
        error={error ?? undefined}
        returnKeyType="go"
        onSubmitEditing={() => canSubmit && submit()}
      />

      <Link href="/sifre-sifirla" asChild>
        <Pressable accessibilityRole="link" style={styles.forgot} hitSlop={8}>
          <Text variant="label">Şifremi unuttum</Text>
        </Pressable>
      </Link>

      <Button title="Giriş yap" onPress={submit} loading={loading} disabled={!canSubmit || !!limited} />

      {limited ? (
        <Notice icon={<IconClock size={18} strokeWidth={1.75} color={colors.text} />}>
          <Text variant="caption">{limited}</Text>
        </Notice>
      ) : null}

      <View style={styles.spacer} />

      <View style={styles.footer}>
        <Text tone="secondary">Hesabın yok mu? </Text>
        <Pressable accessibilityRole="link" onPress={() => router.push('/kayit')} hitSlop={8}>
          <Text variant="label" tone="accent">
            Kayıt ol
          </Text>
        </Pressable>
      </View>
      <Pressable accessibilityRole="link" onPress={() => router.push('/yonetici-giris')} hitSlop={8} style={styles.admin}>
        <Text variant="caption" tone="secondary">
          Yönetici girişi
        </Text>
      </Pressable>
    </Screen>
  );
}

const styles = StyleSheet.create({
  content: { flexGrow: 1, paddingTop: spacing.xl },
  head: { gap: spacing.sm, marginBottom: spacing.sm },
  forgot: { alignSelf: 'flex-end', paddingVertical: spacing.xs },
  spacer: { flex: 1, minHeight: spacing.xl },
  footer: { flexDirection: 'row', justifyContent: 'center', paddingBottom: spacing.sm },
  admin: { alignSelf: 'center', minHeight: 44, justifyContent: 'center', paddingBottom: spacing.sm },
});
