import NetInfo from '@react-native-community/netinfo';
import { IconWifiOff } from '@tabler/icons-react-native';
import { onlineManager } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import Animated, { FadeInUp, FadeOutUp } from 'react-native-reanimated';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Text } from '@/components/ui';
import { palette, radius, spacing } from '@/theme';

// React Query internetin gelip gittiğini bilsin: bağlantı yokken istek denemez, gelince bekleyenleri yeniler.
onlineManager.setEventListener((setOnline) =>
  NetInfo.addEventListener((s) => setOnline(s.isConnected !== false && s.isInternetReachable !== false)),
);

/** İnternet yokken ekranın üstünde görünen uyarı. İndirilen sesler bu sırada çalmaya devam eder. */
export function OfflineBanner() {
  const insets = useSafeAreaInsets();
  const [offline, setOffline] = useState(false);

  useEffect(
    () => NetInfo.addEventListener((s) => setOffline(s.isConnected === false || s.isInternetReachable === false)),
    [],
  );

  if (!offline) return null;
  return (
    <Animated.View
      entering={FadeInUp}
      exiting={FadeOutUp}
      pointerEvents="none"
      accessibilityRole="alert"
      accessibilityLiveRegion="assertive"
      style={[styles.wrap, { top: insets.top + spacing.xs }]}
    >
      <View style={styles.banner}>
        <IconWifiOff size={16} color={palette.zemin} />
        <Text variant="caption" style={{ color: palette.zemin, flexShrink: 1 }} numberOfLines={2}>
          Çevrimdışısın. İndirdiğin sesleri dinleyebilirsin; bağlantı gelince her şey yenilenir.
        </Text>
      </View>
    </Animated.View>
  );
}

const styles = StyleSheet.create({
  wrap: { position: 'absolute', left: spacing.lg, right: spacing.lg, alignItems: 'center', zIndex: 100 },
  banner: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, backgroundColor: palette.ana, paddingHorizontal: spacing.lg, paddingVertical: spacing.sm, borderRadius: radius.chip, maxWidth: 560 },
});
