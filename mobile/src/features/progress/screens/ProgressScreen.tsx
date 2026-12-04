import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { errorText } from '../../../services/api/problem';
import { useDashboard, useFitnessProfile, useMeasurements, usePrograms, useRecords, useSessions } from '../../fitness/api/queries';
import { ProgressHeader } from '../components/ProgressHeader';
import { ProgressLoadingSkeleton } from '../components/ProgressLoadingSkeleton';
import { ProgressTabSelector } from '../components/ProgressTabSelector';
import { completedSessions, type ProgressTab } from '../progressMath';
import { BodyTab } from '../tabs/BodyTab';
import { OverviewTab } from '../tabs/OverviewTab';
import { RecordsTab } from '../tabs/RecordsTab';
import { WorkoutsTab } from '../tabs/WorkoutsTab';

export function ProgressScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const [tab, setTab] = useState<ProgressTab>('overview');
  const dashboard = useDashboard();
  const measurements = useMeasurements();
  const records = useRecords();
  const programs = usePrograms();
  const sessions = useSessions(1);
  const profile = useFitnessProfile();

  const program = programs.data?.items[0] ?? null;
  const sessionItems = useMemo(
    () => completedSessions(sessions.data?.items ?? []),
    [sessions.data?.items],
  );
  const allSessionItems = sessions.data?.items ?? [];
  const measurementItems = measurements.data?.items ?? [];
  const recordItems = records.data ?? [];

  const loading = dashboard.isLoading || measurements.isLoading || records.isLoading || programs.isLoading || sessions.isLoading;
  const error = dashboard.error ?? measurements.error ?? records.error ?? programs.error ?? sessions.error;

  const tabs = [
    { id: 'overview' as const, label: t('journey.tabOverview') },
    { id: 'workouts' as const, label: t('journey.tabWorkouts') },
    { id: 'body' as const, label: t('journey.tabBody') },
    { id: 'records' as const, label: t('journey.tabRecords') },
  ];

  return (
    <ScreenState
      error={error ? errorText(error, t('common.offline')) : null}
      loading={false}
      onRetry={() => {
        void dashboard.refetch();
        void measurements.refetch();
        void records.refetch();
        void programs.refetch();
        void sessions.refetch();
        void profile.refetch();
      }}
    >
      <ScrollView contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.xl, paddingBottom: theme.spacing.xl * 2 }}>
        <ProgressHeader subtitle={t('journey.progressSubtitle')} title={t('journey.progressTitle')} />
        <ProgressTabSelector onChange={setTab} options={tabs} value={tab} />
        {loading ? (
          <ProgressLoadingSkeleton />
        ) : (
          <View style={{ gap: theme.spacing.md }}>
            {tab === 'overview' ? (
              <OverviewTab
                dashboard={dashboard.data}
                measurements={measurementItems}
                program={program}
                sessionTotalCount={sessions.data?.totalCount ?? sessionItems.length}
                sessions={allSessionItems}
              />
            ) : null}
            {tab === 'workouts' ? (
              <WorkoutsTab
                program={program}
                sessionTotalCount={sessions.data?.totalCount ?? sessionItems.length}
                sessions={allSessionItems}
              />
            ) : null}
            {tab === 'body' ? (
              <BodyTab height={profile.data?.height ?? null} measurements={measurementItems} />
            ) : null}
            {tab === 'records' ? <RecordsTab records={recordItems} /> : null}
          </View>
        )}
      </ScrollView>
    </ScreenState>
  );
}
