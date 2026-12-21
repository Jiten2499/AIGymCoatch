import type { NavigationProp } from '@react-navigation/native';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from 'react-native';
import type { AppStackParamList } from '../../app/navigation/types';
import { useSessionStore } from '../../store/sessionStore';
import { useWorkspaceProfile } from '../profile/workspaceProfile.queries';
import { useFitnessAssessment, useSaveFitnessAssessment } from './api/assessment.queries';
import { emptyDraft, fromAssessment, toPayload, type SaveFlags } from './draft';
import type { AssessmentDraft } from './types';
import { applyWorkspaceBasics } from './workspaceBasics';
import { issuesFor, stepForIssue, stepIndex, storedStepForFlow, type AssessmentIssue, type FlowId } from './wizard';

type Options = {
  flow: FlowId;
  steps: readonly string[];
  navigation: NavigationProp<AppStackParamList>;
  onCompleteNavigate?: () => void;
};

export function useAssessmentWizard({ flow, steps, navigation, onCompleteNavigate }: Options) {
  const { t } = useTranslation();
  const tenantId = useSessionStore((state) => state.currentTenant?.id ?? '');
  const assessment = useFitnessAssessment();
  const workspace = useWorkspaceProfile();
  const save = useSaveFitnessAssessment();
  const [draft, setDraft] = useState<AssessmentDraft>(emptyDraft);
  const [step, setStep] = useState(steps[0] ?? 'review');
  const [issues, setIssues] = useState<AssessmentIssue[]>([]);
  const [hydrated, setHydrated] = useState(false);
  const [done, setDone] = useState(false);
  const [returnToReview, setReturnToReview] = useState(false);
  const draftRef = useRef(draft);
  const hasRecord = useRef(false);
  const revision = useRef(0);
  const dirty = useRef(false);
  const inFlight = useRef(false);
  const queuedSubmit = useRef(false);
  const queuedTarget = useRef<{ step: string; flags: SaveFlags } | null>(null);
  const submitting = useRef(false);
  draftRef.current = draft;

  useEffect(() => {
    setHydrated(false);
    hasRecord.current = false;
    setDraft(emptyDraft());
    setStep(steps[0] ?? 'review');
  }, [steps, tenantId]);

  useEffect(() => {
    if (hydrated || assessment.isLoading || workspace.isLoading) {
      return;
    }
    const base = assessment.data ? fromAssessment(assessment.data) : emptyDraft();
    if (assessment.data) {
      hasRecord.current = true;
      const completed = flow === 'workout' ? assessment.data.workoutCompleted ?? assessment.data.isCompleted : assessment.data.nutritionCompleted ?? assessment.data.isCompleted;
      setStep(completed ? 'review' : (steps[0] ?? 'review'));
    }
    setDraft(applyWorkspaceBasics(base, workspace.data));
    setHydrated(true);
  }, [assessment.data, assessment.isLoading, flow, hydrated, steps, workspace.data, workspace.isLoading]);

  useEffect(() => {
    return navigation.addListener('beforeRemove', (event) => {
      if (!dirty.current || done) {
        return;
      }
      event.preventDefault();
      Alert.alert(t('assessment.leaveTitle'), t('assessment.leaveBody'), [
        { text: t('assessment.stay'), style: 'cancel' },
        { text: t('assessment.leave'), style: 'destructive', onPress: () => navigation.dispatch(event.data.action) },
      ]);
    });
  }, [done, navigation, t]);

  const patch = (updater: (current: AssessmentDraft) => AssessmentDraft) => {
    dirty.current = true;
    revision.current += 1;
    setIssues([]);
    setDraft(updater);
  };

  const flush = (targetStep: string, flags: SaveFlags) => {
    const submit = flags.submit === true || flags.submitWorkout === true || flags.submitNutrition === true;
    if (submit) {
      submitting.current = true;
    }
    inFlight.current = true;
    const rev = revision.current;
    const index = Math.max(0, steps.indexOf(targetStep));
    const body = toPayload({ ...draftRef.current, currentStep: storedStepForFlow(flow, index, submit) }, flags);
    save.mutate({ body, create: !hasRecord.current }, {
      onSuccess: () => {
        hasRecord.current = true;
        inFlight.current = false;
        if (revision.current === rev) {
          dirty.current = false;
        }
        if (submit) {
          setDone(true);
          return;
        }
        const queued = queuedTarget.current;
        queuedTarget.current = null;
        queuedSubmit.current = false;
        if (queued) {
          flush(queued.step, queued.flags);
        }
      },
      onError: () => {
        inFlight.current = false;
        queuedTarget.current = null;
        queuedSubmit.current = false;
        submitting.current = false;
      },
    });
  };

  const persist = (targetStep: string, flags: SaveFlags) => {
    const submit = flags.submit === true || flags.submitWorkout === true || flags.submitNutrition === true;
    if (submit && (submitting.current || queuedSubmit.current)) {
      return;
    }
    if (inFlight.current) {
      queuedSubmit.current = submit;
      queuedTarget.current = { step: targetStep, flags };
      return;
    }
    flush(targetStep, flags);
  };

  const goForward = () => {
    const scope = step === 'review' ? 'submit' : step;
    const found = issuesFor(flow, scope, draftRef.current);
    if (found.length > 0) {
      setIssues(found);
      const next = stepForIssue(flow, found[0]?.field ?? '');
      if (next !== 'review') {
        if (step === 'review') {
          setReturnToReview(true);
        }
        setStep(next);
      }
      return;
    }
    const completeFlags: SaveFlags = flow === 'workout' ? { submitWorkout: true } : { submitNutrition: true };
    if (returnToReview) {
      setReturnToReview(false);
      setStep('review');
      persist('review', {});
      return;
    }
    if (step === 'review') {
      persist('review', completeFlags);
      return;
    }
    const next = steps[stepIndex(steps, step) + 1];
    if (next) {
      setStep(next);
      persist(next, {});
    }
  };

  return {
    assessment,
    save,
    draft,
    step,
    setStep,
    issues,
    hydrated,
    done,
    returnToReview,
    setReturnToReview,
    patch,
    goForward,
    finish: () => {
      if (onCompleteNavigate) {
        onCompleteNavigate();
        return;
      }
      navigation.goBack();
    },
    editor: { draft, issues, patch },
  };
}
