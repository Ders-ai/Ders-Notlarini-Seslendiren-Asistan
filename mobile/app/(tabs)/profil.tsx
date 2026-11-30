import { IconLogout } from '@tabler/icons-react-native';
import { StyleSheet, View } from 'react-native';

import { Button, Card, Screen, Text } from '@/components/ui';
import { useAuthStore } from '@/store/auth';
import { palette, spacing } from '@/theme';

/** 6.1 Profil — şimdilik geçici; çıkış (6.5) giriş akışını denemek için burada. */
export default function ProfileScreen() {
  const user = useAuthStore((s) => s.user);
  const signOut = useAuthStore((s) => s.signOut);
  return (
    <Screen withTabBar>
      <Text variant="h1">Profil</Text>
      <Card>
        <View style={styles.body}>
          <Text variant="label">{user?.fullName}</Text>
          <Text variant="caption" tone="secondary">
            {user?.email}
          </Text>
          <Text variant="caption" tone="secondary">
            Figma: Bölüm 6 · 6.1 Profil — sırada
          </Text>
        </View>
      </Card>
      <Button title="Çıkış yap" variant="secondary" icon={<IconLogout size={18} strokeWidth={1.75} color={palette.nar} />} onPress={signOut} />
    </Screen>
  );
}

const styles = StyleSheet.create({ body: { gap: spacing.xs } });
