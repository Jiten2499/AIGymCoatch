import { useQuery } from '@tanstack/react-query';
import { useCallback, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Platform, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import {
  getBillingDiagnosticSnapshot,
  initializeBilling,
  reconcileOutstandingPurchases,
  syncCatalogueProducts,
  type BillingDiagnosticSnapshot,
} from '../../../services/billing';
import { useSessionStore } from '../../../store/sessionStore';
import { listPersonalPlans } from '../api/licenses.api';

export function BillingDiagnosticsScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const tenantId = useSessionStore((state) => state.currentTenant?.id ?? '');
  const [snapshot, setSnapshot] = useState<BillingDiagnosticSnapshot>(() => getBillingDiagnosticSnapshot());
  const [busy, setBusy] = useState(false);

  const plans = useQuery({
    queryKey: ['tenant', tenantId, 'personal-plans', 'billing-diagnostics'],
    queryFn: ({ signal }) => listPersonalPlans(signal),
    enabled: Boolean(tenantId),
  });

  const refresh = useCallback(async () => {
    setBusy(true);
    try {
      await initializeBilling();
      if (plans.data) {
        await syncCatalogueProducts(plans.data);
      }
      await reconcileOutstandingPurchases();
    } catch {
      // Snapshot captures lastError.
    } finally {
      setSnapshot(getBillingDiagnosticSnapshot());
      setBusy(false);
    }
  }, [plans.data]);

  if (typeof __DEV__ === 'undefined' || !__DEV__) {
    return (
      <View style={{ padding: theme.spacing.xl }}>
        <AppText>{t('licensing.billingDiagnosticsHidden')}</AppText>
      </View>
    );
  }

  return (
    <ScreenState
      error={plans.isError ? errorText(plans.error, t('common.offline')) : null}
      loading={plans.isLoading}
      onRetry={() => void plans.refetch()}
    >
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
        <AppText variant="title">{t('licensing.billingDiagnosticsTitle')}</AppText>
        <AppText tone="muted">{t('licensing.billingDiagnosticsBody')}</AppText>
        <AppButton label={t('licensing.billingRefresh')} loading={busy} onPress={() => void refresh()} />
        <AppCard>
          <Row label="Platform" value={Platform.OS} />
          <Row label="Connection" value={snapshot.connectionState} />
          <Row label="Billing available" value={String(snapshot.billingAvailable)} />
          <Row label="Mapped one-time" value={String(snapshot.mappedOneTimeCount)} />
          <Row label="Mapped subscriptions" value={String(snapshot.mappedSubscriptionCount)} />
          <Row label="Queried one-time" value={String(snapshot.queriedOneTimeCount)} />
          <Row label="Queried subscriptions" value={String(snapshot.queriedSubscriptionCount)} />
          <Row label="Checkout phase" value={snapshot.checkoutPhase ?? 'none'} />
          <Row label="Workflow status" value={snapshot.checkoutWorkflowStatus ?? 'none'} />
          <Row label="Purchase intent id" value={snapshot.purchaseIntentId ?? 'none'} />
          <Row label="Last verify outcome" value={snapshot.lastVerifyOutcome ?? 'none'} />
          <Row label="Last verify state" value={snapshot.lastVerifyState ?? 'none'} />
          <Row label="Pending purchases" value={String(snapshot.pendingPurchaseCount)} />
          <Row label="Last reconcile" value={snapshot.lastReconcileSummary ?? 'none'} />
          <Row label="Last error" value={snapshot.lastError ?? 'none'} />
          <Row
            label="Last purchase event"
            value={snapshot.lastPurchaseEvent
              ? `${snapshot.lastPurchaseEvent.productId} · ${snapshot.lastPurchaseEvent.purchaseState}`
              : 'none'}
          />
          <Row
            label="Last purchase error"
            value={snapshot.lastPurchaseError
              ? `${snapshot.lastPurchaseError.code}: ${snapshot.lastPurchaseError.message}`
              : 'none'}
          />
        </AppCard>
        {snapshot.products.map((product) => (
          <AppCard key={`${product.kind}:${product.productId}`}>
            <AppText variant="label">{product.productId}</AppText>
            <Row label="Type" value={product.kind} />
            <Row label="Title" value={product.title} />
            <Row label="Price" value={product.displayPrice} />
            <Row label="Currency" value={product.currency ?? 'n/a'} />
            <Row label="Period" value={product.periodLabel ?? 'n/a'} />
            {product.offers.map((offer) => (
              <View key={offer.id} style={{ gap: theme.spacing.xs, marginTop: theme.spacing.sm }}>
                <AppText tone="muted">Offer {offer.id}</AppText>
                <Row label="Base plan" value={offer.basePlanId ?? 'n/a'} />
                <Row label="Offer price" value={offer.displayPrice} />
                <Row label="Offer token present" value={offer.offerToken ? 'yes' : 'no'} />
              </View>
            ))}
          </AppCard>
        ))}
      </ScrollView>
    </ScreenState>
  );
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <View>
      <AppText tone="muted" variant="caption">{label}</AppText>
      <AppText>{value}</AppText>
    </View>
  );
}
