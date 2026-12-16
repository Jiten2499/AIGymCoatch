import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import * as ImagePicker from 'expo-image-picker';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, Pressable, ScrollView, TextInput, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { captionLimit, canPublish, clearDraft, readDraft, writeDraft } from '../communityRules';
import { useCreatePost, useShareOptions, useUpdatePost } from '../api/queries';
import { CommunityIcon } from '../components/CommunityIcons';

type Props = NativeStackScreenProps<AppStackParamList, 'CommunityCompose'>;
const kinds = [
  { type: 'Workout', icon: 'dumbbell' },
  { type: 'PersonalRecord', icon: 'trophy' },
  { type: 'Achievement', icon: 'target' },
  { type: 'General', icon: 'pencil' },
] as const;

export function CommunityComposeScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const { t } = useTranslation();
  const draftKey = route.params.postId ?? route.params.sessionId ?? route.params.exerciseId ?? route.params.achievementKey ?? 'general';
  const [caption, setCaption] = useState(readDraft(draftKey));
  const [postType, setPostType] = useState(route.params.postType ?? (route.params.sessionId ? 'Workout' : 'General'));
  const [sessionId, setSessionId] = useState(route.params.sessionId);
  const [exerciseId, setExerciseId] = useState(route.params.exerciseId);
  const [achievementKey, setAchievementKey] = useState(route.params.achievementKey);
  const [share, setShare] = useState({ name: true, duration: true, exercises: true, sets: true, muscles: true });
  const [photo, setPhoto] = useState<{ uri: string; fileName: string; contentType: string } | null>(null);
  const [progress, setProgress] = useState<number | null>(null);
  const [pickerOpen, setPickerOpen] = useState(false);
  const options = useShareOptions();
  const create = useCreatePost();
  const update = useUpdatePost();
  const editing = Boolean(route.params.postId);
  const attachment = postType === 'Workout' && sessionId ? 'workout' : postType === 'PersonalRecord' && exerciseId ? 'record' : postType === 'Achievement' && achievementKey ? 'achievement' : 'none';
  const session = options.data?.sessions.find((item) => item.id === sessionId);
  const record = options.data?.records.find((item) => item.exerciseId === exerciseId);
  const achievement = options.data?.achievements.find((item) => item.key === achievementKey);
  const ready = canPublish(caption, editing ? 'workout' : attachment);

  useEffect(() => {
    navigation.setOptions({ title: editing ? t('community.edit') : t('community.create') });
  }, [editing, navigation, t]);

  async function pickPhoto() {
    const permission = await ImagePicker.requestMediaLibraryPermissionsAsync();
    if (!permission.granted) {
      return;
    }
    const result = await ImagePicker.launchImageLibraryAsync({ mediaTypes: ['images'], quality: 0.8 });
    const asset = result.assets?.[0];
    if (!result.canceled && asset) {
      setPhoto({ uri: asset.uri, fileName: asset.fileName ?? 'workout.jpg', contentType: asset.mimeType ?? 'image/jpeg' });
    }
  }

  async function publish() {
    if (!ready) {
      return;
    }
    try {
      if (route.params.postId) {
        await update.mutateAsync({ id: route.params.postId, caption: caption.trim() });
      } else {
        await create.mutateAsync({
          postType,
          caption: caption.trim(),
          workoutSessionId: postType === 'Workout' ? sessionId : undefined,
          exerciseId: postType === 'PersonalRecord' ? exerciseId : undefined,
          achievementKey: postType === 'Achievement' ? achievementKey : undefined,
          shareName: share.name,
          shareDuration: share.duration,
          shareExercises: share.exercises,
          shareSets: share.sets,
          shareMuscles: share.muscles,
          clientRequestId: `c${Date.now().toString(36)}`,
          photo: photo ?? undefined,
          onProgress: setProgress,
        });
      }
      clearDraft(draftKey);
      Alert.alert(t('community.posted'));
      navigation.navigate('Tabs', { screen: 'Community' });
    } catch (error) {
      Alert.alert(errorText(error, t('common.offline')));
    }
  }

  const attachmentLabel = postType === 'Workout'
    ? (session?.name ?? t('community.addSession'))
    : postType === 'PersonalRecord'
      ? (record ? `${record.exerciseName} ${record.weight ?? ''}×${record.reps ?? ''}` : t('community.addRecord'))
      : (achievement?.title ?? t('community.addMilestone'));

  return (
    <ScreenState error={options.isError ? errorText(options.error, t('common.offline')) : null} loading={options.isLoading && !editing} onRetry={() => void options.refetch()}>
      <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.lg }} keyboardShouldPersistTaps="handled">
          {!editing ? (
            <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
              {kinds.map((item) => {
                const selected = postType === item.type;
                const color = selected ? theme.colors.onAccent : theme.colors.text;
                return (
                  <Pressable key={item.type} onPress={() => { setPostType(item.type); setPickerOpen(false); }} style={{ alignItems: 'center', backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted, borderRadius: theme.radius.md, flex: 1, gap: 6, paddingVertical: theme.spacing.md }}>
                    <CommunityIcon color={color} name={item.icon} size={22} />
                    <AppText style={{ color }} variant="caption">{t(`community.type.${item.type}`)}</AppText>
                  </Pressable>
                );
              })}
            </View>
          ) : null}
          <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.lg, minHeight: 140, padding: theme.spacing.md }}>
            <TextInput
              multiline
              onChangeText={(value) => {
                setCaption(value);
                writeDraft(draftKey, value);
              }}
              placeholder={t('community.composePlaceholder')}
              placeholderTextColor={theme.colors.muted}
              style={{ color: theme.colors.text, fontSize: theme.typography.body.fontSize, minHeight: 96, textAlignVertical: 'top' }}
              value={caption}
            />
            <AppText style={{ textAlign: 'right' }} tone="muted" variant="caption">{caption.trim().length}/{captionLimit}</AppText>
          </View>
          {!editing && postType !== 'General' ? (
            <Pressable onPress={() => setPickerOpen((open) => !open)} style={rowStyle(theme.colors.surface, theme.colors.border, theme.radius.lg)}>
              <View style={{ alignItems: 'center', backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.sm, height: 36, justifyContent: 'center', width: 36 }}>
                <CommunityIcon color={theme.colors.text} name={postType === 'Workout' ? 'dumbbell' : postType === 'PersonalRecord' ? 'trophy' : 'target'} />
              </View>
              <AppText style={{ flex: 1 }}>{attachmentLabel}</AppText>
              <CommunityIcon color={theme.colors.muted} name="chevron" size={16} />
            </Pressable>
          ) : null}
          {pickerOpen && postType === 'Workout' ? options.data?.sessions.map((item) => (
            <Pressable key={item.id} onPress={() => { setSessionId(item.id); setPickerOpen(false); }} style={rowStyle(theme.colors.surfaceMuted, theme.colors.border, theme.radius.md)}>
              <AppText>{item.name}</AppText>
            </Pressable>
          )) : null}
          {pickerOpen && postType === 'PersonalRecord' ? options.data?.records.map((item) => (
            <Pressable key={item.exerciseId} onPress={() => { setExerciseId(item.exerciseId); setPickerOpen(false); }} style={rowStyle(theme.colors.surfaceMuted, theme.colors.border, theme.radius.md)}>
              <AppText>{item.exerciseName} {item.weight ?? ''}×{item.reps ?? ''}</AppText>
            </Pressable>
          )) : null}
          {pickerOpen && postType === 'Achievement' ? options.data?.achievements.map((item) => (
            <Pressable key={item.key} onPress={() => { setAchievementKey(item.key); setPickerOpen(false); }} style={rowStyle(theme.colors.surfaceMuted, theme.colors.border, theme.radius.md)}>
              <AppText>{item.title}</AppText>
            </Pressable>
          )) : null}
          {postType === 'Workout' && session ? (
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
              {(['name', 'duration', 'exercises', 'sets', 'muscles'] as const).map((flag) => (
                <Pressable key={flag} onPress={() => setShare((current) => ({ ...current, [flag]: !current[flag] }))} style={{ backgroundColor: share[flag] ? theme.colors.accent : theme.colors.surfaceMuted, borderRadius: theme.radius.pill, paddingHorizontal: theme.spacing.md, paddingVertical: theme.spacing.xs }}>
                  <AppText style={{ color: share[flag] ? theme.colors.onAccent : theme.colors.text }} variant="caption">{t(`community.shareFlag.${flag}`)}</AppText>
                </Pressable>
              ))}
              <Pressable onPress={() => setSessionId(undefined)}><AppText tone="muted" variant="caption">{t('community.removeWorkout')}</AppText></Pressable>
            </View>
          ) : null}
          {!editing ? (
            <View style={rowStyle(theme.colors.surface, theme.colors.border, theme.radius.lg)}>
              <Pressable onPress={() => void pickPhoto()} style={{ alignItems: 'center', flex: 1, flexDirection: 'row', gap: 12 }}>
                <View style={{ alignItems: 'center', backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.sm, height: 36, justifyContent: 'center', width: 36 }}>
                  <CommunityIcon color={theme.colors.text} name="image" />
                </View>
                <AppText style={{ flex: 1 }}>{photo ? `${photo.fileName}${progress != null ? ` ${Math.round(progress * 100)}%` : ''}` : t('community.addPhotoRow')}</AppText>
              </Pressable>
              {photo ? <Pressable hitSlop={8} onPress={() => setPhoto(null)}><AppText tone="muted" variant="caption">{t('community.removePhoto')}</AppText></Pressable> : <CommunityIcon color={theme.colors.muted} name="chevron" size={16} />}
            </View>
          ) : null}
          <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
            <AppText tone="muted">{t('community.shareToLabel')}</AppText>
            <View style={{ alignItems: 'center', backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, flexDirection: 'row', gap: theme.spacing.sm, paddingHorizontal: theme.spacing.md, paddingVertical: theme.spacing.sm }}>
              <AppText variant="label">{t('community.gymCommunity')}</AppText>
              <View style={{ transform: [{ rotate: '90deg' }] }}>
                <CommunityIcon color={theme.colors.muted} name="chevron" size={14} />
              </View>
            </View>
          </View>
        </ScrollView>
        <View style={{ paddingBottom: Math.max(insets.bottom, theme.spacing.lg), paddingHorizontal: theme.spacing.lg, paddingTop: theme.spacing.md }}>
          <AppButton disabled={!ready} label={t('community.post')} loading={create.isPending || update.isPending} onPress={() => void publish()} />
        </View>
      </View>
    </ScreenState>
  );
}

function rowStyle(backgroundColor: string, borderColor: string, borderRadius: number) {
  return { alignItems: 'center' as const, backgroundColor, borderColor, borderRadius, borderWidth: 1, flexDirection: 'row' as const, gap: 12, padding: 12 };
}
