export type CommunityWorkoutCard = {
  name: string | null;
  durationSeconds: number | null;
  exerciseCount: number | null;
  setCount: number | null;
  muscles: string | null;
  completedAt: string | null;
};

export type CommunityAchievementCard = {
  key: string | null;
  title: string;
  description: string;
  achievedAt: string;
};

export type CommunityPost = {
  id: string;
  postType: string;
  caption: string | null;
  publishedAt: string;
  authorUserId: string;
  authorName: string;
  authorHasPhoto: boolean;
  gymName: string;
  likeCount: number;
  commentCount: number;
  likedByMe: boolean;
  mediaId: string | null;
  mediaContentType: string | null;
  workout: CommunityWorkoutCard | null;
  achievement: CommunityAchievementCard | null;
};

export type CommunityFeedPage = {
  items: CommunityPost[];
  nextCursor: string | null;
  unreadCount: number;
};

export type CommunityComment = {
  id: string;
  postId: string;
  authorUserId: string;
  authorName: string;
  authorHasPhoto: boolean;
  content: string;
  createdAt: string;
};

export type CommunityCommentPage = {
  items: CommunityComment[];
  nextCursor: string | null;
};

export type CommunityProfile = {
  userId: string;
  displayName: string;
  gymName: string;
  joinedAt: string | null;
  postCount: number;
  followerCount: number;
  followingCount: number;
  isSelf: boolean;
  isFollowing: boolean;
  isBlocked: boolean;
  hasPhoto: boolean;
};

export type CommunityMember = {
  userId: string;
  displayName: string;
  hasPhoto: boolean;
  isFollowing: boolean;
};

export type CommunityFollowing = {
  items: CommunityMember[];
  total: number;
};

export type CommunityShareOptions = {
  sessions: Array<{ id: string; name: string; completedAt: string; durationSeconds: number; exerciseCount: number; setCount: number; muscles: string }>;
  records: Array<{ exerciseId: string; exerciseName: string; weight: number | null; reps: number | null; achievedAt: string }>;
  achievements: Array<{ key: string; title: string; description: string; achievedAt: string }>;
};

export type CommunityNotification = {
  id: string;
  type: string;
  title: string;
  message: string;
  isRead: boolean;
  createdAt: string;
  referenceType: string | null;
  referenceId: string | null;
};

export type CommunityNotificationPage = {
  items: CommunityNotification[];
  nextCursor: string | null;
  unreadCount: number;
};

export type CommunityReport = {
  id: string;
  targetType: string;
  targetId: string;
  reason: string;
  description: string | null;
  status: string;
  createdAt: string;
  reporterUserId: string;
};

export type CreatePostInput = {
  postType: 'General' | 'Workout' | 'PersonalRecord' | 'Achievement';
  caption: string;
  workoutSessionId?: string;
  exerciseId?: string;
  achievementKey?: string;
  shareName: boolean;
  shareDuration: boolean;
  shareExercises: boolean;
  shareSets: boolean;
  shareMuscles: boolean;
  clientRequestId: string;
};
