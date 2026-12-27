import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../app/providers/ThemeProvider';
import { passwordRules } from '../../features/auth/passwordRules';
import { AppText } from '../ui/AppText';

export function PasswordRequirements({ password, submitted = false }: { password: string; submitted?: boolean }) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <View style={{ borderColor: theme.colors.border, borderRadius: theme.radius.md, borderWidth: 1, gap: theme.spacing.xs, padding: theme.spacing.md }}>
      <AppText variant="label">{t('auth.passwordRequirements')}</AppText>
      {passwordRules(password).map((rule) => (
        <AppText
          accessibilityLabel={`${t(`auth.passwordRules.${rule.key}`)}: ${rule.met ? t('auth.passwordRuleMet') : t('auth.passwordRuleNotMet')}`}
          key={rule.key}
          tone={rule.met ? 'accent' : submitted ? 'danger' : 'muted'}
          variant="caption"
        >
          {`${rule.met ? '✓' : '○'} ${t(`auth.passwordRules.${rule.key}`)}`}
        </AppText>
      ))}
    </View>
  );
}
