import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Platform, Pressable, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import {
  getPurchaseCoordinatorSnapshot,
  initializeBilling,
  isBillingAvailable,
  isCheckoutLaunchInProgress,
  markCheckoutStarted,
  openSubscriptionManagement,
  resetPurchaseUi,
  restorePurchasesForCurrentUser,
  startPlanCheckout,
  subscribePurchaseCoordinator,
  syncCatalogueProducts,
  type PurchaseCoordinatorSnapshot,
  type PurchaseUiPhase,
} from '../../../services/billing';
import { useSessionStore } from '../../../store/sessionStore';
import { listPersonalPlans, selectPersonalPlan } from '../api/licenses.api';
import {
  availableSubscriptionPeriods,
  enrichPlansWithPlayPrices,
  type BillingPeriodFilter,
  type PricedPersonalPlan,
} from '../api/personalPlanPricing';

export function PersonalPlansScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const tenantId = useSessionStore((state) => state.currentTenant?.id ?? '');
  const userId = useSessionStore((state) => state.user?.id ?? '');
  const client = useQueryClient();
  const [period, setPeriod] = useState<BillingPeriodFilter>('monthly');
  const [checkout, setCheckout] = useState<PurchaseCoordinatorSnapshot>(() => getPurchaseCoordinatorSnapshot());
  const [actionError, setActionError] = useState<string | null>(null);
  const [selectedPlanId, setSelectedPlanId] = useState<string | null>(null);

  const plans = useQuery({
    queryKey: ['tenant', tenantId, 'personal-plans'],
    queryFn: ({ signal }) => listPersonalPlans(signal),
    enabled: Boolean(tenantId),
  });
  const playCatalog = useQuery({
    queryKey: ['tenant', tenantId, 'personal-plans', 'play-products', plans.dataUpdatedAt],
    enabled: Boolean(tenantId) && plans.isSuccess,
    retry: false,
    queryFn: async () => {
      await initializeBilling();
      return syncCatalogueProducts(plans.data ?? []);
    },
  });

  const selectFree = useMutation({
    mutationFn: selectPersonalPlan,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['tenant', tenantId, 'personal-plans'] });
      await client.invalidateQueries({ queryKey: ['tenant', tenantId, 'features'] });
    },
  });

  const restore = useMutation({
    mutationFn: restorePurchasesForCurrentUser,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['tenant', tenantId, 'personal-plans'] });
      await client.invalidateQueries({ queryKey: ['tenant', tenantId, 'features'] });
    },
  });

  useEffect(() => {
    void initializeBilling();
    return subscribePurchaseCoordinator(setCheckout);
  }, []);

  useEffect(() => {
    if (checkout.phase === 'success') {
      void client.invalidateQueries({ queryKey: ['tenant', tenantId, 'personal-plans'] });
      void client.invalidateQueries({ queryKey: ['tenant', tenantId, 'features'] });
    }
  }, [checkout.phase, client, tenantId]);

  const priced = enrichPlansWithPlayPrices(plans.data ?? [], playCatalog.data ?? []);
  const subscriptionPeriods = availableSubscriptionPeriods(priced);
  useEffect(() => {
    if (subscriptionPeriods.length > 0 && !subscriptionPeriods.includes(period)) {
      setPeriod(subscriptionPeriods[0]);
    }
  }, [period, subscriptionPeriods]);

  const freePlans = priced.filter((plan) => plan.purchaseType === 'Free');
  const oneTimePlans = priced.filter((plan) => plan.purchaseType === 'OneTime');
  const subscriptionPlans = priced.filter((plan) => {
    if (plan.purchaseType !== 'Subscription') {
      return false;
    }
    if (subscriptionPeriods.length <= 1) {
      return true;
    }
    return plan.billingPeriod === period || plan.billingPeriod === 'other';
  });
  const currentSubscription = priced.find((plan) => plan.current && plan.purchaseType === 'Subscription');
  const busy = isPurchaseBusy(checkout.phase) || isCheckoutLaunchInProgress() || selectFree.isPending || restore.isPending;
  const billingReady = Platform.OS === 'android' && isBillingAvailable();

  const statusMessage = useMemo(() => {
    if (actionError) {
      return actionError;
    }
    if (checkout.phase === 'cancelled') {
      return t('licensing.purchaseCancelled');
    }
    if (checkout.message) {
      return checkout.message;
    }
    if (playCatalog.isLoading) {
      return t('licensing.loadingPlayProducts');
    }
    if (Platform.OS === 'android' && !billingReady && playCatalog.isFetched) {
      return t('licensing.billingUnavailable');
    }
    return null;
  }, [actionError, billingReady, checkout.message, checkout.phase, playCatalog.isFetched, playCatalog.isLoading, t]);

  async function onPurchase(plan: PricedPersonalPlan) {
    setActionError(null);
    setSelectedPlanId(plan.id);
    resetPurchaseUi();
    if (plan.purchaseType === 'Free') {
      selectFree.mutate(plan.id);
      return;
    }
    const result = await startPlanCheckout({
      plan,
      memberUserId: userId,
      tenantId,
      products: playCatalog.data ?? [],
    });
    if (!result.ok) {
      setActionError(result.message);
      return;
    }
    markCheckoutStarted(result.workflow);
  }

  return (
    <ScreenState
      empty={plans.isSuccess && priced.length === 0}
      emptyBody={t('licensing.empty')}
      emptyTitle={t('licensing.catalogueTitle')}
      error={plans.isError ? errorText(plans.error, t('common.offline')) : null}
      loading={plans.isLoading}
      onRetry={() => void plans.refetch()}
    >
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
        <AppText variant="title">{t('licensing.catalogueTitle')}</AppText>
        <AppText tone="muted">{t('licensing.catalogueBody')}</AppText>
        {statusMessage ? (
          <AppText
            accessibilityRole="alert"
            tone={checkout.phase === 'failed' || actionError ? 'danger' : checkout.phase === 'success' ? 'accent' : 'muted'}
          >
            {statusMessage}
          </AppText>
        ) : null}

        {subscriptionPeriods.length > 1 ? (
          <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
            {subscriptionPeriods.map((item) => (
              <PeriodChip
                key={item}
                active={period === item}
                label={item === 'yearly' ? t('licensing.yearly') : t('licensing.monthly')}
                onPress={() => setPeriod(item)}
              />
            ))}
          </View>
        ) : null}

        {[...freePlans, ...subscriptionPlans, ...oneTimePlans].map((plan) => (
          <PlanCard
            key={plan.id}
            billingReady={billingReady}
            busy={busy}
            phase={checkout.phase}
            playLoading={playCatalog.isLoading}
            selected={selectedPlanId === plan.id}
            plan={plan}
            onPay={() => void onPurchase(plan)}
          />
        ))}

        <AppButton
          label={t('licensing.restorePurchases')}
          loading={restore.isPending}
          onPress={() => {
            setActionError(null);
            restore.mutate(undefined, {
              onError: (error) => setActionError(errorText(error, t('common.offline'))),
            });
          }}
          variant="secondary"
        />
        {currentSubscription?.googlePlayProductId ? (
          <AppButton
            label={t('licensing.manageSubscription')}
            onPress={() => void openSubscriptionManagement(currentSubscription.googlePlayProductId)}
            variant="secondary"
          />
        ) : null}
      </ScrollView>
    </ScreenState>
  );
}

function PlanCard({
  plan,
  busy,
  billingReady,
  playLoading,
  phase,
  selected,
  onPay,
}: {
  plan: PricedPersonalPlan;
  busy: boolean;
  billingReady: boolean;
  playLoading: boolean;
  phase: PurchaseUiPhase;
  selected: boolean;
  onPay: () => void;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const popular = plan.recommended;
  const isFree = plan.purchaseType === 'Free';
  const priceLabel = isFree
    ? t('licensing.free')
    : plan.playPriceAvailable && plan.playDisplayPrice
      ? `${plan.playDisplayPrice}${plan.playPeriodLabel ?? ''}`
      : null;

  const purchaseDisabled = !isFree && (
    !billingReady
    || playLoading
    || plan.playUnavailable
    || plan.offerMismatch
    || busy
    || plan.current
  );

  const buttonLabel = plan.current
    ? t('licensing.current')
    : selected && phase === 'verifying'
      ? t('licensing.verifyingPurchase')
      : selected && phase === 'pending_payment'
        ? t('licensing.paymentPending')
        : selected && phase === 'purchasing'
          ? t('licensing.purchaseInProgress')
          : priceLabel && !isFree
            ? `${t('licensing.pay')} · ${priceLabel}`
            : t('licensing.pay');

  return (
    <AppCard style={popular || selected ? { borderColor: theme.colors.accent, borderWidth: 2 } : undefined}>
      <View style={{ gap: theme.spacing.sm }}>
        <View style={{ alignItems: 'flex-start', flexDirection: 'row', justifyContent: 'space-between', gap: theme.spacing.sm }}>
          <AppText style={{ flex: 1 }} variant="label">{plan.name}</AppText>
          {plan.current ? <AppText tone="accent" variant="caption">{t('licensing.current')}</AppText> : null}
          {popular && !plan.current ? (
            <View
              style={{
                backgroundColor: theme.colors.accent,
                borderRadius: theme.radius.pill,
                paddingHorizontal: theme.spacing.sm,
                paddingVertical: theme.spacing.xs,
              }}
            >
              <AppText style={{ color: theme.colors.onAccent }} variant="caption">
                {plan.badgeText?.trim() || t('licensing.mostPopular')}
              </AppText>
            </View>
          ) : null}
        </View>
        {priceLabel ? <AppText>{priceLabel}</AppText> : null}
        {!isFree && playLoading ? <AppText tone="muted">{t('licensing.loadingPlayProducts')}</AppText> : null}
        {!isFree && !playLoading && plan.offerMismatch ? <AppText tone="danger">{t('licensing.offerMismatch')}</AppText> : null}
        {!isFree && !playLoading && plan.playUnavailable && !plan.offerMismatch ? (
          <AppText tone="muted">{t('licensing.playPriceUnavailable')}</AppText>
        ) : null}
        {!plan.current ? (
          <AppButton disabled={purchaseDisabled} label={buttonLabel} loading={busy && selected} onPress={onPay} />
        ) : null}
      </View>
    </AppCard>
  );
}

function PeriodChip({ active, label, onPress }: { active: boolean; label: string; onPress: () => void }) {
  const theme = useTheme();
  return (
    <Pressable
      onPress={onPress}
      style={{
        backgroundColor: active ? theme.colors.accent : theme.colors.surface,
        borderColor: theme.colors.border,
        borderRadius: theme.radius.pill,
        borderWidth: 1,
        paddingHorizontal: theme.spacing.md,
        paddingVertical: theme.spacing.sm,
      }}
    >
      <AppText style={active ? { color: theme.colors.onAccent } : undefined} variant="caption">
        {label}
      </AppText>
    </Pressable>
  );
}

function isPurchaseBusy(phase: PurchaseUiPhase): boolean {
  return phase === 'purchasing'
    || phase === 'verifying'
    || phase === 'pending_payment'
    || phase === 'awaiting_acknowledgement'
    || phase === 'restore_in_progress';
}
