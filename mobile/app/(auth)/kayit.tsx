import { IconCircle, IconCircleCheck, IconMail, IconUser } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { Linking, StyleSheet, View } from 'react-native';

import { ApiError } from '@/api/auth';
import { BackButton, Button, Checkbox, Input, PasswordInput, Screen, Text } from '@/components/ui';
import { isEmail, isStrongPassword, passwordRules } from '@/lib/validation';
import { useAuthStore } from '@/store/auth';
import { spacing, useTheme } from '@/theme';

/** KVKK aydınlatma metninin yayınlanacağı adres (yayından önce kesinleşecek). */
const KVKK_URL = 'https://github.com/Ders-ai/Ders-Notlarini-Seslendiren-Asistan';

/** 1.5 · Kayıt ol — şifre kuralları yazarken anlık işaretlenir, kurallar ve KVKK onayı sağlanınca buton açılır. */
export default function RegisterScreen() {
  const { colors } = useTheme();
  const signUp = useAuthStore((s) => s.signUp);
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [kvkk, setKvkk] = useState(false);
  const [loading, setLoading] = useState(false);
  const [emailError, setEmailError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  const valid = name.trim().length >= 2 && isEmail(email) && isStrongPassword(password) && kvkk;

  const submit = async () => {
    setLoading(true);
    setFormError(null);
    try {
      // Oturum açılınca koruma kuralları ana ekrana geçirir; bildirim izni ekranını oradan sekmeler açar.
      await signUp(name, email, password);
    } catch (e) {
      const err = e instanceof ApiError ? e : null;
      if (err?.kind === 'conflict') setEmailError(err.message);
      else setFormError(err?.message ?? 'Beklenmeyen bir hata oluştu.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']} contentStyle={styles.content}>
      <BackButton />
      <Text variant="h1">Hesap oluştur</Text>

      <Input
        label="Ad soyad"
        value={name}
        onChangeText={setName}
        autoComplete="name"
        textContentType="name"
        placeholder="Adın ve soyadın"
        icon={<IconUser size={18} strokeWidth={1.75} color={colors.textSecondary} />}
      />
      <Input
        label="E-posta"
        value={email}
        onChangeText={(t) => {
          setEmail(t);
          setEmailError(null);
        }}
        onBlur={() => email && !isEmail(email) && setEmailError('Geçerli bir e-posta adresi gir.')}
        keyboardType="email-address"
        autoCapitalize="none"
        autoComplete="email"
        textContentType="emailAddress"
        placeholder="ornek@firat.edu.tr"
        error={emailError ?? undefined}
        icon={<IconMail size={18} strokeWidth={1.75} color={colors.textSecondary} />}
      />
      <PasswordInput label="Şifre" value={password} onChangeText={setPassword} autoComplete="new-password" textContentType="newPassword" placeholder="••••••••" />

      <View style={styles.rules} accessibilityLabel="Şifre kuralları">
        {passwordRules.map((r) => {
          const ok = r.test(password);
          const Icon = ok ? IconCircleCheck : IconCircle;
          return (
            <View key={r.key} style={styles.rule} accessibilityState={{ checked: ok }}>
              <Icon size={16} strokeWidth={1.75} color={ok ? colors.text : colors.textSecondary} />
              <Text variant="caption" tone={ok ? 'default' : 'secondary'}>
                {r.label}
              </Text>
            </View>
          );
        })}
      </View>

      <Checkbox checked={kvkk} onChange={setKvkk} label="KVKK Aydınlatma Metni'ni okudum, kabul ediyorum">
        <Text variant="caption">
          <Text variant="caption" style={{ fontWeight: '700' }} onPress={() => Linking.openURL(KVKK_URL)}>
            KVKK Aydınlatma Metni
          </Text>
          'ni okudum, kabul ediyorum.
        </Text>
      </Checkbox>

      {formError ? (
        <Text variant="caption" tone="accent">
          {formError}
        </Text>
      ) : null}

      <Button title="Kayıt ol" onPress={submit} loading={loading} disabled={!valid} />
    </Screen>
  );
}

const styles = StyleSheet.create({
  content: { paddingBottom: spacing.xxl },
  rules: { gap: spacing.xs, marginTop: -spacing.xs },
  rule: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
});
