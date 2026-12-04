import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { listPersonalPlans, selectPersonalPlan } from '../api/licenses.api';

export function PersonalPlansScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const tenantId = useSessionStore((state) => state.currentTenant?.id ?? '');
  const client = useQueryClient();
  const plans = useQuery({
    queryKey: ['tenant', tenantId, 'personal-plans'],
    queryFn: ({ signal }) => listPersonalPlans(signal),
    enabled: Boolean(tenantId),
  });
  const select = useMutation({
    mutationFn: selectPersonalPlan,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['tenant', tenantId, 'personal-plans'] });
      await client.invalidateQueries({ queryKey: ['tenant', tenantId, 'features'] });
    },
  });

  return (
    <ScreenState
      empty={plans.isSuccess && (plans.data?.length ?? 0) === 0}
      emptyBody={t('licensing.empty')}
      emptyTitle={t('licensing.catalogueTitle')}
      error={plans.isError ? errorText(plans.error, t('common.offline')) : null}
      loading={plans.isLoading}
      onRetry={() => void plans.refetch()}
    >
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
        <AppText variant="title">{t('licensing.catalogueTitle')}</AppText>
        <AppText tone="muted">{t('licensing.catalogueBody')}</AppText>
        {select.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(select.error, t('common.offline'))}</AppText> : null}
        {(plans.data ?? []).map((plan) => (
          <AppCard key={plan.id}>
            <View style={{ gap: theme.spacing.xs }}>
              <AppText variant="label">{plan.name}</AppText>
              {plan.current ? <AppText tone="accent">{t('licensing.current')}</AppText> : null}
              {plan.recommended ? <AppText tone="accent">{plan.badgeText || t('licensing.recommended')}</AppText> : null}
              {plan.description ? <AppText tone="muted">{plan.description}</AppText> : null}
              <AppText>{plan.purchaseType === 'Free' ? t('licensing.free') : t('licensing.paid')}</AppText>
              {plan.validityDays ? <AppText tone="muted">{plan.validityDays} days</AppText> : null}
              <AppText variant="label">{t('licensing.features')}</AppText>
              {plan.features.map((feature) => <AppText key={feature.code}>{feature.name}</AppText>)}
              {plan.purchaseType === 'Free' && !plan.current ? (
                <AppButton label={t('licensing.select')} loading={select.isPending} onPress={() => select.mutate(plan.id)} />
              ) : null}
              {plan.purchaseType !== 'Free' ? <AppText tone="muted">{t('licensing.purchasePending')}</AppText> : null}
            </View>
          </AppCard>
        ))}
      </ScrollView>
    </ScreenState>
  );
}
