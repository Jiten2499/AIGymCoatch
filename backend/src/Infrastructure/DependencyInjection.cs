using System.Text;
using LifeFitAI.Application.Abstractions.Persistence;
using LifeFitAI.Application.Ai;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Gym.Crm;
using LifeFitAI.Application.Gym.Configuration;
using LifeFitAI.Application.Gym.Communications;
using LifeFitAI.Application.Gym.Expenses;
using LifeFitAI.Application.Gym.Payments;
using LifeFitAI.Application.Gym.Approvals;
using LifeFitAI.Application.Gym.Ledger;
using LifeFitAI.Application.Gym.Dashboard;
using LifeFitAI.Application.Gym.Trainers;
using LifeFitAI.Application.Gym.Pt;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Sms;
using LifeFitAI.Application.Identity;
using LifeFitAI.Infrastructure.Sms;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Infrastructure.Ai;
using LifeFitAI.Infrastructure.Email;
using LifeFitAI.Infrastructure.Gym;
using LifeFitAI.Infrastructure.Platform;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Infrastructure.Persistence.Interceptors;
using LifeFitAI.Infrastructure.Security;
using Hangfire;
using Hangfire.SqlServer;
using LifeFitAI.Application.Platform.BackgroundJobs;
using LifeFitAI.Application.Platform.SystemJobs;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Infrastructure.Time;
using LifeFitAI.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure;

public static class DependencyInjection
{
    public const string SqlServerConnectionName = "SqlServer";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var connectionString = configuration.GetConnectionString(SqlServerConnectionName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:SqlServer' is not configured.");
        }

        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 bytes.");
        }

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<GymOptions>(configuration.GetSection(GymOptions.SectionName));
        services.Configure<PasswordOptions>(configuration.GetSection(PasswordOptions.SectionName));
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IPasswordPolicy, PasswordPolicy>();
        services.AddSingleton<ISecretTokenFactory, Sha256SecretTokenFactory>();
        services.AddSingleton<IAccessTokenFactory, JwtAccessTokenFactory>();
        services.AddSingleton<ITokenSettings, TokenSettings>();
        services.Configure<PublicAppEmailOptions>(configuration.GetSection(PublicAppEmailOptions.SectionName));
        services.Configure<LifeFitAI.Application.Sms.SmsOptions>(configuration.GetSection(LifeFitAI.Application.Sms.SmsOptions.SectionName));
        services.AddSingleton<IEmailSecretProtector, DataProtectionEmailSecretProtector>();
        services.AddScoped<IEmailConfigStore, EmailConfigStore>();
        services.AddScoped<IEmailDeliveryStore, EmailDeliveryStore>();
        services.AddScoped<IEmailConfigCache, MemoryEmailConfigCache>();
        services.AddSingleton<HostingerSmtpEmailProvider>();
        services.AddSingleton<IEmailProviderResolver, EmailProviderResolver>();
        services.AddSingleton<IEmailTemplateRenderer, EmailTemplateRenderer>();
        services.AddScoped<IEmailService, OutboxEmailService>();
        services.AddSingleton<IPublicAppLinks, PublicAppLinks>();
        services.AddScoped<IAccountActivationMailer, AccountActivationMailer>();
        services.AddScoped<IAccountReadyMailer, AccountReadyMailer>();
        services.AddScoped<ISignupMailer, SignupMailer>();
        services.AddScoped<ITenantProvisioningService, TenantProvisioningService>();
        services.AddScoped<ITenantSignupStore, TenantSignupStore>();
        services.AddScoped<IPasswordResetNotifier, QueuedPasswordResetNotifier>();
        services.AddSingleton<IPhoneNumberNormalizer, PhoneNumberNormalizer>();
        services.AddSingleton<ISmsSecretProtector, DataProtectionSmsSecretProtector>();
        services.AddScoped<ISmsConfigStore, SmsConfigStore>();
        services.AddScoped<ISmsConfigCache, MemorySmsConfigCache>();
        services.AddScoped<ISmsRuntimeSettingsAccessor, SmsRuntimeSettingsAccessor>();
        services.AddScoped<ISmsDeliveryStore, SmsDeliveryStore>();
        services.AddScoped<ISmsService, OutboxSmsService>();
        services.AddScoped<ITransactionalSmsPublisher, TransactionalSmsPublisher>();
        services.AddHttpClient<ISmsProvider, Msg91SmsProvider>((_, client) =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
        });
        services.AddScoped<ISmsDeliveryQuery, SmsDeliveryQuery>();
        services.AddScoped<IPhoneVerificationStore, PhoneVerificationStore>();
        services.AddScoped<IMembershipLifecycleSms, MembershipLifecycleSms>();
        services.AddScoped<ICurrentActor, AnonymousActor>();
        services.AddScoped<IClientContext, AnonymousClient>();
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantMembershipRepository, TenantMembershipRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IAccessRoleStore, AccessRoleStore>();
        services.AddScoped<IMemberAccessScope, MemberAccessScopeReader>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IBusinessProfileRepository, BusinessProfileRepository>();
        services.AddScoped<LifeFitAI.Application.Gym.Configuration.ITenantCurrencyStore, TenantCurrencyStore>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IPeopleRepository, PeopleRepository>();
        services.AddScoped<LifeFitAI.Application.Gym.Members.IMemberImportSpreadsheet, LifeFitAI.Infrastructure.Gym.ClosedXmlMemberImportSpreadsheet>();
        services.AddScoped<IBusinessProfileSoftDelete, BusinessProfileSoftDelete>();
        services.AddScoped<LifeFitAI.Application.Tenancy.IStaffDetailReader, StaffDetailReader>();
        services.AddScoped<ITrainerWorkspace, TrainerWorkspace>();
        services.AddScoped<ITrainerRewardStore, TrainerRewardStore>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<IPtPackageRepository, PtPackageRepository>();
        services.AddScoped<ITrainerMobileStore, TrainerMobileStore>();
        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<ICommunicationRepository, CommunicationRepository>();
        services.AddScoped<ICommunicationDelivery, CommunicationDelivery>();
        services.AddScoped<IMembershipPaymentRepository, MembershipPaymentRepository>();
        services.AddScoped<IApprovalRequestRepository, ApprovalRequestRepository>();
        services.AddScoped<IMembershipApprovalQueue, MembershipApprovalQueue>();
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        services.AddScoped<ILedgerPostingService, LedgerPostingService>();
        services.Configure<LifeFitAI.Infrastructure.Storage.GoogleDriveOptions>(configuration.GetSection(LifeFitAI.Infrastructure.Storage.GoogleDriveOptions.SectionName));
        services.Configure<LifeFitAI.Application.Billing.GooglePlayOptions>(configuration.GetSection(LifeFitAI.Application.Billing.GooglePlayOptions.SectionName));
        services.AddHttpClient("google-oauth", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient("google-drive", client => client.Timeout = TimeSpan.FromMinutes(10));
        services.AddHttpClient("google-play", client =>
        {
            client.BaseAddress = new Uri("https://androidpublisher.googleapis.com/androidpublisher/v3/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<LifeFitAI.Application.Billing.IGooglePlayBillingClient, LifeFitAI.Infrastructure.Billing.GooglePlayBillingClient>();
        services.AddScoped<LifeFitAI.Application.Billing.IGooglePlayPurchaseStore, LifeFitAI.Infrastructure.Billing.GooglePlayPurchaseStore>();
        services.AddSingleton<LifeFitAI.Application.Billing.IGooglePlayPurchaseTokenProtector, LifeFitAI.Infrastructure.Billing.GooglePlayPurchaseTokenProtector>();
        services.AddScoped<LifeFitAI.Application.Billing.IGooglePlayAcknowledgementQueue, LifeFitAI.Infrastructure.Billing.GooglePlayAcknowledgementQueue>();
        services.AddScoped<LifeFitAI.Infrastructure.Billing.GooglePlayAcknowledgeJob>();
        services.AddSingleton<LifeFitAI.Application.Storage.IStorageSecretProtector, LifeFitAI.Infrastructure.Storage.DataProtectionStorageSecretProtector>();
        services.AddScoped<LifeFitAI.Application.Storage.IGoogleDriveOAuthService, LifeFitAI.Infrastructure.Storage.GoogleDriveOAuthService>();
        services.AddScoped<LifeFitAI.Application.Storage.IGoogleDriveApiClient, LifeFitAI.Infrastructure.Storage.GoogleDriveApiClient>();
        services.AddScoped<LifeFitAI.Application.Storage.IPlatformGoogleDriveAccess, LifeFitAI.Application.Storage.PlatformGoogleDriveAccess>();
        services.AddScoped<LifeFitAI.Application.Storage.ITenantStorageConnectionRepository, StorageRepository>();
        services.AddScoped<LifeFitAI.Application.Storage.IFileStorageService, LifeFitAI.Application.Storage.FileStorageService>();
        services.AddScoped<LifeFitAI.Application.Fitness.ExerciseMedia.IExerciseMediaRepository, ExerciseMediaRepository>();
        services.AddScoped<LifeFitAI.Application.Fitness.ExerciseLibrary.IExerciseLibraryRepository, ExerciseLibraryRepository>();
        services.AddSingleton<LifeFitAI.Application.Fitness.ExerciseLibrary.IExerciseLibrarySeedSource, PackagedExerciseLibrarySeed>();
        services.AddScoped<LifeFitAI.Application.Storage.IProgressPhotoArchive, LifeFitAI.Application.Storage.ProgressPhotoArchive>();
        services.AddScoped<IBusinessConfigRepository, BusinessConfigRepository>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<IDashboardQuery, DashboardQuery>();
        services.AddScoped<IMyDashboardReader, MyDashboardReader>();
        services.AddScoped<IDashboardAnalytics, DashboardAnalyticsQuery>();
        services.AddScoped<IDashboardBoard, DashboardBoardStore>();
        services.AddScoped<LifeFitAI.Application.Gym.Payroll.IPayrollStore, PayrollStore>();
        services.AddScoped<LifeFitAI.Application.Gym.Leave.ILeaveStore, LeaveStore>();
        services.AddSingleton<IBusinessInsightCache, MemoryBusinessInsightCache>();
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.AddSingleton<IAiLimits, AiLimits>();
        services.AddHttpClient("llm", client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddHttpClient("expo-push", client =>
        {
            client.BaseAddress = new Uri("https://exp.host/--/api/v2/");
            client.Timeout = TimeSpan.FromSeconds(20);
        });
        services.AddScoped<ILlmConnectionStore, LlmConnectionStore>();
        services.AddSingleton<ILlmSecretProtector, DataProtectionLlmSecretProtector>();
        services.AddScoped<ILlmProbe, OpenAiCompatibleLlmProbe>();
        services.AddScoped<ILlmRuntime, DatabaseLlmRuntime>();
        services.AddScoped<IAiProvider, OpenAiCompatibleAiProvider>();
        services.AddScoped<IFitnessRepository, FitnessRepository>();
        services.AddScoped<IWorkoutRepository, WorkoutRepository>();
        services.AddScoped<INutritionRepository, NutritionRepository>();
        services.AddScoped<IAiRepository, AiRepository>();
        services.AddScoped<IWorkoutReviewRepository, WorkoutReviewRepository>();
        services.AddScoped<IChallengeRepository, ChallengeRepository>();
        services.AddScoped<LifeFitAI.Application.Notifications.IPushStore, LifeFitAI.Infrastructure.Notifications.PushStore>();
        services.AddScoped<LifeFitAI.Infrastructure.Notifications.IExpoPushClient, LifeFitAI.Infrastructure.Notifications.ExpoPushClient>();
        services.AddScoped<LifeFitAI.Infrastructure.Notifications.PushDispatchJob>();
        services.AddScoped<LifeFitAI.Application.Chat.IChatRepository, ChatRepository>();
        services.AddScoped<LifeFitAI.Application.Community.ICommunityStore, CommunityStore>();
        services.AddScoped<IUserVisibility, UserVisibility>();
        services.AddScoped<LifeFitAI.Application.Chat.ChatMessageService>();
        services.AddScoped<LifeFitAI.Application.Chat.IChatNotifier, LifeFitAI.Application.Chat.NoopChatNotifier>();
        services.AddScoped<LifeFitAI.Application.Gym.Communications.ICircularNotifier, LifeFitAI.Application.Gym.Communications.NoopCircularNotifier>();
        services.AddScoped<LifeFitAI.Application.Gym.Communications.ICircularAudience, CircularAudience>();
        services.AddSingleton<LifeFitAI.Application.Chat.IChatPresence, LifeFitAI.Infrastructure.Chat.MemoryChatPresence>();
        services.AddScoped<IMemberDashboardQuery, MemberDashboardQuery>();
        services.AddSingleton<IQrSettings, QrSettings>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
        {
            var timeout = Math.Clamp(configuration.GetValue("Security:CommandTimeoutSeconds", 30), 5, 120);
            options.UseSqlServer(connectionString, sql =>
            {
                sql.EnableRetryOnFailure(maxRetryCount: 5);
                sql.CommandTimeout(timeout);
            });

            options.AddInterceptors(serviceProvider.GetRequiredService<AuditableEntityInterceptor>());

            if (environment.IsDevelopment())
            {
                options.EnableDetailedErrors();
            }
        });

        services.AddScoped<IApplicationDbContext>(serviceProvider =>
            serviceProvider.GetRequiredService<ApplicationDbContext>());

        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<RateLimitOptions>(configuration.GetSection(RateLimitOptions.SectionName));
        services.Configure<RedisOptions>(configuration.GetSection(RedisOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<ObservabilityOptions>(configuration.GetSection(ObservabilityOptions.SectionName));
        services.AddMemoryCache();
        services.AddSingleton<ISecretProvider, EnvironmentSecretProvider>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<ICacheService>(serviceProvider => CreateCache(serviceProvider, configuration));
        services.AddScoped<IPermissionCacheInvalidator, PermissionCacheInvalidator>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<IDataExportService, PersonalDataExportService>();
        services.AddScoped<IPlanDefinitionRepository, LicenseAdminStore>();
        services.AddScoped<ILicenseAdminStore, LicenseAdminStore>();
        services.AddScoped<IEntitlementStore, EfEntitlementStore>();
        services.AddScoped<FeatureFlagService>();
        services.AddScoped<IFeatureFlagService, CachingFeatureFlagService>();
        services.AddScoped<IPermissionService, CachingPermissionService>();
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseFilter(new SystemJobParameterFilter())
            .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
            {
                PrepareSchemaIfNecessary = false,
                CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                QueuePollInterval = TimeSpan.Zero,
                UseRecommendedIsolationLevel = true,
                DisableGlobalLocks = true,
            }));
        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Math.Min(2, Environment.ProcessorCount);
            options.Queues = ["default", SystemJobCatalog.NotificationsQueue];
        });
        services.AddScoped<IOutboxStore, OutboxStore>();
        services.AddScoped<ICommunicationSchedule, CommunicationScheduleService>();
        services.AddScoped<ScheduledCommunicationPublisher>();
        services.AddScoped<PublishCommunicationJob>();
        services.AddScoped<ISystemJobCatalog, EfSystemJobCatalog>();
        services.AddSingleton<ISystemJobRuntime>(provider => new HangfireSystemJobRuntime(provider.GetRequiredService<JobStorage>()));
        services.AddScoped<IMembershipExpiryProcessor, MembershipExpiryProcessor>();
        services.AddScoped<MembershipExpiryNotificationJob>();
        services.AddScoped<IBackgroundJobScheduler, HangfireJobScheduler>();
        services.AddScoped<IBackgroundJobMonitor>(provider => new HangfireBackgroundJobMonitor(provider.GetRequiredService<JobStorage>(), connectionString, provider.GetRequiredService<ITenantRepository>()));
        services.AddHttpClient("razorpay", client =>
        {
            client.BaseAddress = new Uri("https://api.razorpay.com");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<LifeFitAI.Application.Platform.IRazorpaySecretProtector, LifeFitAI.Infrastructure.Billing.DataProtectionRazorpaySecretProtector>();
        services.AddSingleton<LifeFitAI.Application.Platform.IRazorpayLinks, LifeFitAI.Infrastructure.Billing.RazorpayLinks>();
        services.AddScoped<LifeFitAI.Application.Platform.IRazorpayGateway, LifeFitAI.Infrastructure.Billing.RazorpayGateway>();
        services.AddScoped<LifeFitAI.Application.Platform.IRazorpayStore, RazorpayStore>();
        services.AddScoped<LifeFitAI.Application.Platform.ILogSettingsStore, LogSettingsStore>();
        services.AddScoped<LifeFitAI.Application.Platform.IGrowFitBuildStore, GrowFitBuildStore>();
        services.AddScoped<LifeFitAI.Application.ContactEnquiries.IContactEnquiryStore, ContactEnquiryStore>();
        services.AddScoped<LifeFitAI.Application.Platform.IGrowFitUploadStore, GrowFitUploadStore>();
        services.AddSingleton<LifeFitAI.Application.Platform.IGrowFitBuildFileStore, LifeFitAI.Infrastructure.Platform.GrowFitBuildFileStore>();
        services.AddSingleton<LifeFitAI.Application.Platform.IGrowFitChunkFiles, LifeFitAI.Infrastructure.Platform.GrowFitChunkFileStore>();
        services.AddScoped<LifeFitAI.Application.Platform.IGrowFitDriveArchive, LifeFitAI.Infrastructure.Platform.GrowFitDriveArchive>();
        services.AddHostedService<LifeFitAI.Infrastructure.Billing.RazorpayWebhookJob>();
        services.AddHostedService<TokenCleanupJob>();
        services.AddHostedService<CommunicationPublishJob>();
        services.AddHostedService<OutboxDispatcher>();
        services.AddHostedService<LifeFitAI.Infrastructure.Notifications.PushMaintenanceWorker>();
        services.AddHostedService<SystemJobRegistrar>();
        services.AddPlatformTelemetry(configuration);

        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>("sqlserver", tags: ["ready"]);

        return services;
    }

    private static ICacheService CreateCache(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        var redis = configuration.GetSection(RedisOptions.SectionName).Get<RedisOptions>() ?? new RedisOptions();
        if (!redis.Enabled || string.IsNullOrWhiteSpace(redis.ConnectionString))
        {
            return ActivatorUtilities.CreateInstance<MemoryCacheService>(serviceProvider);
        }

        try
        {
            var options = StackExchange.Redis.ConfigurationOptions.Parse(redis.ConnectionString);
            options.AbortOnConnectFail = false;
            var connection = StackExchange.Redis.ConnectionMultiplexer.Connect(options);
            return new RedisCacheService(connection, serviceProvider.GetRequiredService<ILogger<RedisCacheService>>());
        }
        catch (Exception exception) when (exception is StackExchange.Redis.RedisException or InvalidOperationException)
        {
            return ActivatorUtilities.CreateInstance<MemoryCacheService>(serviceProvider);
        }
    }
}
