import { IconEye, IconEyeOff, IconLock } from '@tabler/icons-react-native';
import { useState } from 'react';
import { Pressable } from 'react-native';

import { useTheme } from '@/theme';
import { Input, type InputProps } from './Input';

export function PasswordInput(props: Omit<InputProps, 'secureTextEntry' | 'icon' | 'right'>) {
  const { colors } = useTheme();
  const [visible, setVisible] = useState(false);
  const Eye = visible ? IconEyeOff : IconEye;
  return (
    <Input
      {...props}
      secureTextEntry={!visible}
      autoCapitalize="none"
      autoCorrect={false}
      icon={<IconLock size={18} strokeWidth={1.75} color={colors.textSecondary} />}
      right={
        <Pressable accessibilityRole="button" accessibilityLabel={visible ? 'Şifreyi gizle' : 'Şifreyi göster'} hitSlop={12} onPress={() => setVisible((v) => !v)}>
          <Eye size={20} strokeWidth={1.75} color={colors.textSecondary} />
        </Pressable>
      }
    />
  );
}
