using LifeFitAI.Application.Abstractions.Persistence;
using LifeFitAI.Domain.Email;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Domain.Storage;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<UserAccount> Users => Set<UserAccount>();

    public DbSet<TenantMember> TenantMembers => Set<TenantMember>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserType> UserTypes => Set<UserType>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<RoleResourceScope> RoleResourceScopes => Set<RoleResourceScope>();

    public DbSet<UserPermissionOverride> UserPermissionOverrides => Set<UserPermissionOverride>();

    public DbSet<UserResourceScope> UserResourceScopes => Set<UserResourceScope>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<Subscription> Subscriptions => Set<Subscription>();

    public DbSet<SubscriptionSeat> SubscriptionSeats => Set<SubscriptionSeat>();

    public DbSet<PlanDefinition> Plans => Set<PlanDefinition>();

    public DbSet<FeatureDefinition> FeatureDefinitions => Set<FeatureDefinition>();

    public DbSet<PlanFeature> PlanFeatures => Set<PlanFeature>();

    public DbSet<LifeFitAI.Domain.Billing.GooglePlayPurchase> GooglePlayPurchases => Set<LifeFitAI.Domain.Billing.GooglePlayPurchase>();

    public DbSet<LifeFitAI.Domain.Billing.GooglePlayTransaction> GooglePlayTransactions => Set<LifeFitAI.Domain.Billing.GooglePlayTransaction>();

    public DbSet<LifeFitAI.Domain.Billing.GooglePlayPurchaseIntent> GooglePlayPurchaseIntents => Set<LifeFitAI.Domain.Billing.GooglePlayPurchaseIntent>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    public DbSet<TenantSignup> TenantSignups => Set<TenantSignup>();

    public DbSet<SignupVerificationToken> SignupVerificationTokens => Set<SignupVerificationToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<StaffProfile> StaffProfiles => Set<StaffProfile>();

    public DbSet<StaffBranchAccess> StaffBranchAccess => Set<StaffBranchAccess>();

    public DbSet<StaffCompensation> StaffCompensation => Set<StaffCompensation>();

    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();

    public DbSet<PayrollLine> PayrollLines => Set<PayrollLine>();

    public DbSet<PayrollAdjustment> PayrollAdjustments => Set<PayrollAdjustment>();

    public DbSet<PayrollPayment> PayrollPayments => Set<PayrollPayment>();

    public DbSet<StaffLeaveRequest> StaffLeaveRequests => Set<StaffLeaveRequest>();

    public DbSet<TrainerProfile> TrainerProfiles => Set<TrainerProfile>();

    public DbSet<TrainerMemberAssignment> TrainerMemberAssignments => Set<TrainerMemberAssignment>();

    public DbSet<TrainerTarget> TrainerTargets => Set<TrainerTarget>();

    public DbSet<TrainerIncentiveRule> TrainerIncentiveRules => Set<TrainerIncentiveRule>();

    public DbSet<TrainerCommissionRule> TrainerCommissionRules => Set<TrainerCommissionRule>();

    public DbSet<TrainerPerformanceIncentive> TrainerPerformanceIncentives => Set<TrainerPerformanceIncentive>();

    public DbSet<TrainerCompensationCalculation> TrainerCompensationCalculations => Set<TrainerCompensationCalculation>();

    public DbSet<TrainerRewardSettings> TrainerRewardSettings => Set<TrainerRewardSettings>();

    public DbSet<TrainerTargetDefinition> TrainerTargetDefinitions => Set<TrainerTargetDefinition>();

    public DbSet<TrainerTargetAssignment> TrainerTargetAssignments => Set<TrainerTargetAssignment>();

    public DbSet<TrainerRewardTransaction> TrainerRewardTransactions => Set<TrainerRewardTransaction>();

    public DbSet<MemberProfile> MemberProfiles => Set<MemberProfile>();

    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();

    public DbSet<PtPackage> PtPackages => Set<PtPackage>();

    public DbSet<MemberPtAssignment> MemberPtAssignments => Set<MemberPtAssignment>();

    public DbSet<MemberPtPayment> MemberPtPayments => Set<MemberPtPayment>();

    public DbSet<PtSession> PtSessions => Set<PtSession>();

    public DbSet<PtSessionExercise> PtSessionExercises => Set<PtSessionExercise>();

    public DbSet<PtSessionConsumption> PtSessionConsumptions => Set<PtSessionConsumption>();

    public DbSet<GymMembership> GymMemberships => Set<GymMembership>();

    public DbSet<MembershipHistoryEntry> MembershipHistory => Set<MembershipHistoryEntry>();

    public DbSet<MembershipFreeze> MembershipFreezes => Set<MembershipFreeze>();

    public DbSet<Lead> Leads => Set<Lead>();

    public DbSet<LeadFollowUp> LeadFollowUps => Set<LeadFollowUp>();

    public DbSet<LeadTrial> LeadTrials => Set<LeadTrial>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<TenantBusinessConfig> TenantBusinessConfigs => Set<TenantBusinessConfig>();

    public DbSet<MemberCategory> MemberCategories => Set<MemberCategory>();

    public DbSet<DiscountRule> DiscountRules => Set<DiscountRule>();

    public DbSet<CrmLeadSource> CrmLeadSources => Set<CrmLeadSource>();

    public DbSet<CrmLostReason> CrmLostReasons => Set<CrmLostReason>();

    public DbSet<Communication> Communications => Set<Communication>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<SystemJobDefinition> SystemJobDefinitions => Set<SystemJobDefinition>();

    public DbSet<MembershipExpiryReminder> MembershipExpiryReminders => Set<MembershipExpiryReminder>();

    public DbSet<CommunicationAudienceMember> CommunicationAudienceMembers => Set<CommunicationAudienceMember>();

    public DbSet<CommunicationRead> CommunicationReads => Set<CommunicationRead>();

    public DbSet<CommunicationAudienceTarget> CommunicationAudienceTargets => Set<CommunicationAudienceTarget>();

    public DbSet<CommunicationRecipient> CommunicationRecipients => Set<CommunicationRecipient>();

    public DbSet<MembershipPayment> MembershipPayments => Set<MembershipPayment>();

    public DbSet<LedgerAccount> LedgerAccounts => Set<LedgerAccount>();

    public DbSet<FinancialAccount> FinancialAccounts => Set<FinancialAccount>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();

    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();

    public DbSet<QrCheckInToken> QrCheckInTokens => Set<QrCheckInToken>();

    public DbSet<Exercise> Exercises => Set<Exercise>();

    public DbSet<ExerciseMedia> ExerciseMedia => Set<ExerciseMedia>();

    public DbSet<ExerciseAlias> ExerciseAliases => Set<ExerciseAlias>();

    public DbSet<ExerciseMuscleTarget> ExerciseMuscleTargets => Set<ExerciseMuscleTarget>();

    public DbSet<ExerciseDefaultPrescription> ExerciseDefaultPrescriptions => Set<ExerciseDefaultPrescription>();

    public DbSet<FitnessProfile> FitnessProfiles => Set<FitnessProfile>();

    public DbSet<FitnessAssessment> FitnessAssessments => Set<FitnessAssessment>();

    public DbSet<FitnessGoal> FitnessGoals => Set<FitnessGoal>();

    public DbSet<BodyMeasurement> BodyMeasurements => Set<BodyMeasurement>();

    public DbSet<MemberProgressAssessment> MemberProgressAssessments => Set<MemberProgressAssessment>();

    public DbSet<MemberProgressPhoto> MemberProgressPhotos => Set<MemberProgressPhoto>();

    public DbSet<BodyScanRecord> BodyScanRecords => Set<BodyScanRecord>();

    public DbSet<WorkoutProgram> WorkoutPrograms => Set<WorkoutProgram>();

    public DbSet<WorkoutProgramDay> WorkoutProgramDays => Set<WorkoutProgramDay>();

    public DbSet<WorkoutProgramExercise> WorkoutProgramExercises => Set<WorkoutProgramExercise>();

    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();

    public DbSet<WorkoutSessionExercise> WorkoutSessionExercises => Set<WorkoutSessionExercise>();

    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();

    public DbSet<WorkoutReview> WorkoutReviews => Set<WorkoutReview>();

    public DbSet<NutritionProfile> NutritionProfiles => Set<NutritionProfile>();

    public DbSet<NutritionGoalHistory> NutritionGoalHistories => Set<NutritionGoalHistory>();

    public DbSet<NutritionLog> NutritionLogs => Set<NutritionLog>();

    public DbSet<MealPlanTemplate> MealPlanTemplates => Set<MealPlanTemplate>();

    public DbSet<MealPlanTemplateMeal> MealPlanTemplateMeals => Set<MealPlanTemplateMeal>();

    public DbSet<MealPlanTemplateItem> MealPlanTemplateItems => Set<MealPlanTemplateItem>();

    public DbSet<MealPlan> MealPlans => Set<MealPlan>();

    public DbSet<PlannedMeal> PlannedMeals => Set<PlannedMeal>();

    public DbSet<PlannedMealItem> PlannedMealItems => Set<PlannedMealItem>();

    public DbSet<MealPlanShoppingItem> MealPlanShoppingItems => Set<MealPlanShoppingItem>();

    public DbSet<WaterLog> WaterLogs => Set<WaterLog>();

    public DbSet<NutritionHabit> NutritionHabits => Set<NutritionHabit>();

    public DbSet<NutritionHabitLog> NutritionHabitLogs => Set<NutritionHabitLog>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();

    public DbSet<RecipeFavorite> RecipeFavorites => Set<RecipeFavorite>();

    public DbSet<FoodCatalogueItem> Foods => Set<FoodCatalogueItem>();

    public DbSet<FoodAlias> FoodAliases => Set<FoodAlias>();

    public DbSet<AiConversation> AiConversations => Set<AiConversation>();

    public DbSet<AiMessage> AiMessages => Set<AiMessage>();

    public DbSet<AiUsageRecord> AiUsageRecords => Set<AiUsageRecord>();

    public DbSet<Challenge> Challenges => Set<Challenge>();

    public DbSet<ChallengeParticipant> ChallengeParticipants => Set<ChallengeParticipant>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<LifeFitAI.Domain.Platform.PushDevice> PushDevices => Set<LifeFitAI.Domain.Platform.PushDevice>();

    public DbSet<LifeFitAI.Domain.Platform.PushDelivery> PushDeliveries => Set<LifeFitAI.Domain.Platform.PushDelivery>();

    public DbSet<LifeFitAI.Domain.Platform.NotificationPreference> NotificationPreferences => Set<LifeFitAI.Domain.Platform.NotificationPreference>();

    public DbSet<LifeFitAI.Domain.Chat.ChatPermissionRule> ChatPermissionRules => Set<LifeFitAI.Domain.Chat.ChatPermissionRule>();

    public DbSet<LifeFitAI.Domain.Chat.ChatConversation> ChatConversations => Set<LifeFitAI.Domain.Chat.ChatConversation>();

    public DbSet<LifeFitAI.Domain.Chat.ChatParticipant> ChatParticipants => Set<LifeFitAI.Domain.Chat.ChatParticipant>();

    public DbSet<LifeFitAI.Domain.Chat.ChatMessage> ChatMessages => Set<LifeFitAI.Domain.Chat.ChatMessage>();

    public DbSet<LifeFitAI.Domain.Chat.ChatAttachment> ChatAttachments => Set<LifeFitAI.Domain.Chat.ChatAttachment>();

    public DbSet<LifeFitAI.Domain.Community.CommunityPost> CommunityPosts => Set<LifeFitAI.Domain.Community.CommunityPost>();

    public DbSet<LifeFitAI.Domain.Community.CommunityPostMedia> CommunityPostMedia => Set<LifeFitAI.Domain.Community.CommunityPostMedia>();

    public DbSet<LifeFitAI.Domain.Community.CommunityPostLike> CommunityPostLikes => Set<LifeFitAI.Domain.Community.CommunityPostLike>();

    public DbSet<LifeFitAI.Domain.Community.CommunityPostComment> CommunityPostComments => Set<LifeFitAI.Domain.Community.CommunityPostComment>();

    public DbSet<LifeFitAI.Domain.Community.CommunityFollow> CommunityFollows => Set<LifeFitAI.Domain.Community.CommunityFollow>();

    public DbSet<LifeFitAI.Domain.Community.CommunityReport> CommunityReports => Set<LifeFitAI.Domain.Community.CommunityReport>();

    public DbSet<LifeFitAI.Domain.Community.CommunityBlock> CommunityBlocks => Set<LifeFitAI.Domain.Community.CommunityBlock>();

    public DbSet<LlmConnection> LlmConnections => Set<LlmConnection>();

    public DbSet<LlmModel> LlmModels => Set<LlmModel>();

    public DbSet<EmailProviderConfiguration> EmailProviderConfigurations => Set<EmailProviderConfiguration>();

    public DbSet<EmailDeliveryLog> EmailDeliveryLogs => Set<EmailDeliveryLog>();

    public DbSet<LifeFitAI.Domain.Sms.SmsDeliveryLog> SmsDeliveryLogs => Set<LifeFitAI.Domain.Sms.SmsDeliveryLog>();

    public DbSet<LifeFitAI.Domain.Sms.PhoneVerificationChallenge> PhoneVerificationChallenges => Set<LifeFitAI.Domain.Sms.PhoneVerificationChallenge>();

    public DbSet<LifeFitAI.Domain.Sms.SmsProviderConfiguration> SmsProviderConfigurations => Set<LifeFitAI.Domain.Sms.SmsProviderConfiguration>();

    public DbSet<TenantStorageConnection> TenantStorageConnections => Set<TenantStorageConnection>();

    public DbSet<PlatformStorageConnection> PlatformStorageConnections => Set<PlatformStorageConnection>();

    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();

    public DbSet<StorageOAuthState> StorageOAuthStates => Set<StorageOAuthState>();

    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();

    public DbSet<GrowFitBuild> GrowFitBuilds => Set<GrowFitBuild>();

    public DbSet<GrowFitReleaseSetting> GrowFitReleaseSettings => Set<GrowFitReleaseSetting>();

    public DbSet<GrowFitUploadSession> GrowFitUploadSessions => Set<GrowFitUploadSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        CommunitySql.Configure(modelBuilder);
    }
}
