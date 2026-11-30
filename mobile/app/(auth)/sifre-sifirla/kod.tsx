import { IconClock } from '@tabler/icons-react-native';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { authApi } from '@/api/auth';
import { BackButton, Button, CodeInput, Screen, StepFooter, Text } from '@/components/ui';
import { isResetCode } from '@/lib/validation';
import { spacing, useTheme } from '@/theme';

const VALID_SECONDS = 15 * 60;

const mmss = (s: number) => `${String(Math.floor(s / 60)).padStart(2, '0')}:${String(s % 60).padStart(2, '0')}`;

/** 1.7 · Şifremi unuttum — 6 haneli kod. Kod 15 dakika geçerli, 5 hatalı denemede iptal edilir (backend). */
export default function ForgotCodeScreen() {
  const { colors } = useTheme();
  const { email = '' } = useLocalSearchParams<{ email: string }>();
  const [code, setCode] = useState('');
  const [left, setLeft] = useState(VALID_SECONDS);
  const [sending, setSending] = useState(false);

  useEffect(() => {
    const t = setInterval(() => setLeft((s) => Math.max(0, s - 1)), 1000);
    return () => clearInterval(t);
  }, []);

  const resend = async () => {
    setSending(true);
    try {
      await authApi.forgotPassword(email);
      setLeft(VALID_SECONDS);
      setCode('');
    } finally {
      setSending(false);
    }
  };

  const expired = left === 0;

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <BackButton />
      <Text variant="h1">Kodu gir</Text>
      <Text tone="secondary">
        <Text variant="bodyStrong">{email}</Text> adresine gönderdiğimiz 6 haneli kodu yaz.
      </Text>

      <CodeInput value={code} onChange={setCode} error={expired} />

      <View style={styles.row}>
        <View style={styles.timer}>
          <IconClock size={16} strokeWidth={1.75} color={expired ? colors.accent : colors.textSecondary} />
          <Text variant="caption" tone={expired ? 'accent' : 'secondary'}>
            {expired ? 'Kodun süresi doldu' : `${mmss(left)} içinde geçersiz olur`}
          </Text>
        </View>
        <Pressable accessibilityRole="button" onPress={resend} disabled={sending} hitSlop={10}>
          <Text variant="label" tone="accent">
            {sending ? 'Gönderiliyor…' : 'Tekrar gönder'}
          </Text>
        </Pressable>
      </View>

      <Button
        title="Doğrula"
        disabled={!isResetCode(code) || expired}
        onPress={() => router.push({ pathname: '/sifre-sifirla/yeni', params: { email, code } })}
      />
      <Text variant="caption" tone="secondary">
        5 hatalı denemede kod iptal edilir.
      </Text>
      <StepFooter step={2} total={3} />
    </Screen>
  );
}

const styles = StyleSheet.create({
  content: { flexGrow: 1, gap: spacing.lg },
  row: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: spacing.md },
  timer: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, flexShrink: 1 },
});
