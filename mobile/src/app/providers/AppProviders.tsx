import { QueryClientProvider } from '@tanstack/react-query';
import { useEffect, type ReactNode } from 'react';
import { AppState, type AppStateStatus } from 'react-native';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { registerSessionBridge, restoreSession } from '../../services/auth/session';
import {
  configurePurchaseCoordinator,
  handlePurchaseError,
  handlePurchaseUpdate,
  initializeBilling,
  reconcileOutstandingPurchases,
  setBillingListeners,
} from '../../services/billing';
import { startPushListeners, subscribePushNotifications } from '../../services/push/pushBridge';
import { readPreferences } from '../../services/storage/preferences';
import { usePreferencesStore } from '../../store/preferencesStore';
import { useSessionStore } from '../../store/sessionStore';
import { notificationSummaryKey } from '../../features/notifications/api/queries';
import { communicationSummaryKey, communicationUnreadKey } from '../../features/communications/api/queries';
import { tenantKey } from '../../features/fitness/api/keys';
import { bindQueryLifecycle } from './queryLifecycle';
import { queryClient } from './queryClient';
import { RealtimeProvider } from '../../features/chat/realtime';
import { ThemeProvider } from './ThemeProvider';

registerSessionBridge();

configurePurchaseCoordinator({
  getSession: () => {
    const state = useSessionStore.getState();
    return {
      userId: state.user?.id ?? null,
      tenantId: state.currentTenant?.id ?? null,
      authenticated: state.status === 'authenticated',
    };
  },
  onEntitlementChanged: () => {
    const tenantId = useSessionStore.getState().currentTenant?.id;
    if (!tenantId) {
      return;
    }
    void queryClient.invalidateQueries({ queryKey: ['tenant', tenantId, 'personal-plans'] });
    void queryClient.invalidateQueries({ queryKey: ['tenant', tenantId, 'features'] });
  },
});

export function AppProviders({ children }: { children: ReactNode }) {
  const hydrate = usePreferencesStore((state) => state.hydrate);
  const sessionStatus = useSessionStore((state) => state.status);
  const userId = useSessionStore((state) => state.user?.id);

  useEffect(() => {
    void readPreferences().then(hydrate);
    void restoreSession();
  }, [hydrate]);

  useEffect(() => bindQueryLifecycle(), []);

  useEffect(() => {
    void startPushListeners();
  }, []);

  useEffect(() => {
    setBillingListeners({
      onPurchase: (purchase) => {
        void handlePurchaseUpdate(purchase);
      },
      onPurchaseError: (error) => {
        void handlePurchaseError(error);
      },
    });
    void initializeBilling();
  }, []);

  useEffect(() => {
    if (sessionStatus !== 'authenticated' || !userId) {
      return;
    }
    void reconcileOutstandingPurchases();
  }, [sessionStatus, userId]);

  useEffect(() => {
    const onChange = (next: AppStateStatus) => {
      if (next !== 'active') {
        return;
      }
      if (useSessionStore.getState().status !== 'authenticated') {
        return;
      }
      // Resume path: ensure billing is up, then reconcile available purchases + pending workflows.
      void (async () => {
        await initializeBilling();
        await reconcileOutstandingPurchases();
      })();
    };
    const sub = AppState.addEventListener('change', onChange);
    return () => sub.remove();
  }, []);

  useEffect(() => {
    return subscribePushNotifications((payload) => {
      const tenantId = useSessionStore.getState().currentTenant?.id;
      if (!tenantId || (payload.tenantId && payload.tenantId !== tenantId)) {
        return;
      }

      void queryClient.invalidateQueries({ queryKey: notificationSummaryKey(tenantId) });
      void queryClient.invalidateQueries({ queryKey: tenantKey(tenantId, 'notifications') });
      if (payload.communicationId) {
        void queryClient.invalidateQueries({ queryKey: communicationUnreadKey(tenantId) });
        void queryClient.invalidateQueries({ queryKey: communicationSummaryKey(tenantId) });
        void queryClient.invalidateQueries({ queryKey: tenantKey(tenantId, 'member-communications') });
      }
    });
  }, []);

  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>
        <ThemeProvider>
          <RealtimeProvider>{children}</RealtimeProvider>
        </ThemeProvider>
      </QueryClientProvider>
    </SafeAreaProvider>
  );
}
