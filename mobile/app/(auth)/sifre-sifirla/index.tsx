import { IconKey, IconMail } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { StyleSheet } from 'react-native';

import { authApi } from '@/api/auth';
import { BackButton, Button, IconBox, Input, Screen, StepFooter, Text } from '@/components/ui';
import { isEmail } from '@/lib/validation';
import { spacing, useTheme } from '@/theme';

/** 1.6 · Şifremi unuttum — e-posta. Kayıtlı olmayan adres yazılsa da aynı yanıt gösterilir. */
export default function ForgotEmailScreen() {
  const { colors } = useTheme();
  const [email, setEmail] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    setLoading(true);
    setError(null);
    try {
      await authApi.forgotPassword(email.trim());
      router.push({ pathname: '/sifre-sifirla/kod', params: { email: email.trim() } });
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Beklenmeyen bir hata oluştu.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <BackButton />
      <IconBox size={56}>
        <IconKey size={24} strokeWidth={1.75} color={colors.text} />
      </IconBox>
      <Text variant="h1">Şifreni sıfırla</Text>
      <Text tone="secondary">E-posta adresini yaz, sana 6 haneli bir kod gönderelim.</Text>
      <Input
        label="E-posta"
        value={email}
        onChangeText={setEmail}
        keyboardType="email-address"
        autoCapitalize="none"
        autoComplete="email"
        placeholder="ornek@firat.edu.tr"
        error={error ?? undefined}
        icon={<IconMail size={18} strokeWidth={1.75} color={colors.textSecondary} />}
        returnKeyType="send"
        onSubmitEditing={() => isEmail(email) && submit()}
      />
      <Button title="Kod gönder" onPress={submit} loading={loading} disabled={!isEmail(email)} />
      <StepFooter step={1} total={3} />
    </Screen>
  );
}

const styles = StyleSheet.create({ content: { flexGrow: 1, gap: spacing.lg } });
