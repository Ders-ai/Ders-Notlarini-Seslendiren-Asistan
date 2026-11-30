import { IconChevronLeft } from '@tabler/icons-react-native';
import { router } from 'expo-router';

import { useTheme } from '@/theme';
import { IconButton } from './IconButton';

export function BackButton({ onPress }: { onPress?: () => void }) {
  const { colors } = useTheme();
  return (
    <IconButton label="Geri" onPress={onPress ?? (() => (router.canGoBack() ? router.back() : router.replace('/giris')))}>
      <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
    </IconButton>
  );
}
