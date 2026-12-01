import { IconCamera, IconCheck, IconCircle, IconKey, IconLogout, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useEffect, useState } from 'react';
import { ActivityIndicator, Alert, KeyboardAvoidingView, Platform, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { usersApi, useProfileExtra } from '@/api/users';
import { Avatar, Button, IconButton, Input, PasswordInput, Sheet, Text } from '@/components/ui';
import { Row, Section } from '@/features/settings/Rows';
import { isStrongPassword, passwordRules } from '@/lib/validation';
import { useAuthStore } from '@/store/auth';
import { palette, spacing, useTheme } from '@/theme';

/** 6.5 · Profili düzenle (PUT /users/me). E-posta giriş kimliği olduğu için buradan değiştirilmez. */
export default function EditProfileScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const { user, setUser, signOut } = useAuthStore();
  const extra = useProfileExtra();
  const [name, setName] = useState(user?.fullName ?? '');
  const [uni, setUni] = useState('');
  const [busy, setBusy] = useState(false);
  const [pw, setPw] = useState(false);

  useEffect(() => {
    if (extra.data) setUni(extra.data.university);
  }, [extra.data]);

  const nameError = name.trim().length < 2 ? 'Ad soyad en az 2 karakter olmalı.' : undefined;
  const dirty = name.trim() !== user?.fullName || uni.trim() !== (extra.data?.university ?? '');

  const save = async () => {
    if (!user || nameError) return;
    setBusy(true);
    try {
      const u = await usersApi.updateProfile(user, name, uni);
      await setUser(u);
      qc.invalidateQueries({ queryKey: ['profileExtra'] });
      router.back();
    } catch (e) {
      Alert.alert('Kaydedilemedi', e instanceof Error ? e.message : '');
    } finally {
      setBusy(false);
    }
  };

  const logout = () =>
    Alert.alert('Çıkış yap', 'Bu cihazdaki oturumun kapatılacak.', [
      { text: 'Vazgeç', style: 'cancel' },
      { text: 'Çıkış yap', style: 'destructive', onPress: () => (qc.clear(), void signOut()) },
    ]);

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Kapat" onPress={() => router.back()}>
          <IconX size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="label" align="center" style={{ flex: 1 }}>
          Profili düzenle
        </Text>
        <Pressable accessibilityRole="button" disabled={!dirty || !!nameError || busy} onPress={save} hitSlop={8} style={styles.save}>
          {busy ? (
            <ActivityIndicator color={palette.nar} />
          ) : (
            <Text variant="label" tone={dirty && !nameError ? 'accent' : 'secondary'}>
              Kaydet
            </Text>
          )}
        </Pressable>
      </View>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
          <View style={styles.photo}>
            <Avatar name={name || '?'} size={96} />
            <Pressable
              accessibilityRole="button"
              onPress={() => Alert.alert('Fotoğrafı değiştir', 'Profil fotoğrafı yükleme, sunucu tarafı hazır olunca açılacak.')}
              style={styles.photoBtn}
            >
              <IconCamera size={16} color={palette.nar} />
              <Text variant="label" tone="accent">
                Fotoğrafı değiştir
              </Text>
            </Pressable>
          </View>
          <Input label="Ad soyad" value={name} onChangeText={setName} autoComplete="name" textContentType="name" maxLength={100} error={name ? nameError : undefined} />
          <Input label="E-posta" value={user?.email} editable={false} style={{ color: colors.textSecondary }} />
          <Input label="Üniversite" value={uni} onChangeText={setUni} placeholder="Örn. Fırat Üniversitesi" maxLength={120} />
          <Section>
            <Row icon={IconKey} title="Şifreyi değiştir" onPress={() => setPw(true)} last />
          </Section>
          <Button title="Çıkış yap" variant="secondary" icon={<IconLogout size={18} strokeWidth={1.75} color={palette.nar} />} onPress={logout} />
        </ScrollView>
      </KeyboardAvoidingView>
      <ChangePasswordSheet visible={pw} onClose={() => setPw(false)} />
    </SafeAreaView>
  );
}

function ChangePasswordSheet({ visible, onClose }: { visible: boolean; onClose: () => void }) {
  const { colors } = useTheme();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [error, setError] = useState<string | undefined>();
  const [busy, setBusy] = useState(false);

  const close = () => (setCurrent(''), setNext(''), setError(undefined), onClose());

  const submit = async () => {
    setBusy(true);
    setError(undefined);
    try {
      await usersApi.changePassword(current, next);
      close();
      Alert.alert('Şifren değişti', 'Diğer cihazlarda yeniden giriş yapman gerekebilir.');
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Şifre değiştirilemedi.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Sheet visible={visible} onClose={close}>
      <Text variant="h2">Şifreyi değiştir</Text>
      <PasswordInput label="Mevcut şifre" value={current} onChangeText={(v) => (setCurrent(v), setError(undefined))} error={error} autoComplete="current-password" />
      <PasswordInput label="Yeni şifre" value={next} onChangeText={setNext} autoComplete="new-password" textContentType="newPassword" />
      <View style={{ gap: 6 }}>
        {passwordRules.map((r) => {
          const ok = r.test(next);
          return (
            <View key={r.key} style={styles.rule}>
              {ok ? <IconCheck size={16} color={palette.nar} /> : <IconCircle size={16} color={colors.textSecondary} />}
              <Text variant="caption" tone={ok ? 'default' : 'secondary'}>
                {r.label}
              </Text>
            </View>
          );
        })}
      </View>
      <Button title="Şifreyi güncelle" loading={busy} disabled={!current || !isStrongPassword(next)} onPress={submit} />
    </Sheet>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  save: { minWidth: 56, height: 44, alignItems: 'flex-end', justifyContent: 'center' },
  body: { padding: spacing.xl, gap: spacing.lg },
  photo: { alignItems: 'center', gap: spacing.sm },
  photoBtn: { flexDirection: 'row', alignItems: 'center', gap: 6, minHeight: 44 },
  rule: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
});
