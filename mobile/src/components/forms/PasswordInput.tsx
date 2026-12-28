import { useState } from 'react';
import { Pressable, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import Svg, { Circle, Path } from 'react-native-svg';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppTextInput } from '../ui/AppTextInput';
import type { TextInputProps } from 'react-native';

type PasswordInputProps = Omit<TextInputProps, 'secureTextEntry'> & {
  invalid?: boolean;
};

export function PasswordInput({ invalid = false, style, ...rest }: PasswordInputProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const [visible, setVisible] = useState(false);

  return (
    <View>
      <AppTextInput
        {...rest}
        autoCapitalize={rest.autoCapitalize ?? 'none'}
        autoCorrect={false}
        invalid={invalid}
        secureTextEntry={!visible}
        style={[{ paddingRight: theme.spacing.xl + theme.control.minTouch }, style]}
      />
      <Pressable
        accessibilityLabel={visible ? t('auth.hidePassword') : t('auth.showPassword')}
        accessibilityRole="button"
        onPress={() => setVisible((current) => !current)}
        style={{
          alignItems: 'center',
          bottom: 0,
          justifyContent: 'center',
          minHeight: theme.control.minTouch,
          minWidth: theme.control.minTouch,
          position: 'absolute',
          right: 0,
          top: 0,
        }}
      >
        {visible ? <EyeOffIcon color={theme.colors.muted} /> : <EyeIcon color={theme.colors.muted} />}
      </Pressable>
    </View>
  );
}

function EyeIcon({ color }: { color: string }) {
  return (
    <Svg fill="none" height={20} viewBox="0 0 24 24" width={20}>
      <Path d="M2.5 12s3.5-7 9.5-7 9.5 7 9.5 7-3.5 7-9.5 7-9.5-7-9.5-7Z" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.75} />
      <Circle cx="12" cy="12" r="3" stroke={color} strokeWidth={1.75} />
    </Svg>
  );
}

function EyeOffIcon({ color }: { color: string }) {
  return (
    <Svg fill="none" height={20} viewBox="0 0 24 24" width={20}>
      <Path d="M3 3l18 18" stroke={color} strokeLinecap="round" strokeWidth={1.75} />
      <Path d="M10.6 10.6A3 3 0 0 0 12 15a3 3 0 0 0 2.4-1.2" stroke={color} strokeLinecap="round" strokeWidth={1.75} />
      <Path d="M9.9 5.2A10.8 10.8 0 0 1 12 5c6 0 9.5 7 9.5 7a16.7 16.7 0 0 1-3.2 3.8" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.75} />
      <Path d="M6.1 6.1C3.9 7.8 2.5 12 2.5 12s3.5 7 9.5 7c1.4 0 2.7-.3 3.9-.8" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.75} />
    </Svg>
  );
}
