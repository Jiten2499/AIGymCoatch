using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class NutritionGoalsHandlerTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public async Task Calculate_DoesNotPersistProfile_AndUsesAiService()
    {
        var nutrition = Substitute.For<INutritionRepository>();
        var fitness = Substitute.For<IFitnessRepository>();
        var assessment = FitnessAssessment.Create(Guid.NewGuid(), _userId, _tenantId);
        assessment.ApplyDraft(new DateOnly(1998, 1, 1), "Female", 165, 70, 65, null, null, null, UnitSystem.Metric, "WeightLoss", null, null, null, FitnessLevel.Intermediate, null, null, null, null, null, """{"activityLevel":"Moderate"}""", null, 8, 100, true, true);
        fitness.GetAssessmentAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(assessment);
        var unit = Substitute.For<IUnitOfWork>();
        var recommendations = Substitute.For<IAINutritionRecommendationService>();
        recommendations.RecommendAsync(Arg.Any<AiNutritionRecommendationRequest>(), Arg.Any<CancellationToken>())
            .Returns(AiSuccess());
        var handler = Handler(nutrition, fitness, unit, recommendations);

        var result = await handler.Handle(new CalculateNutritionGoalsCommand(NutritionGoalKind.LoseFat, NutritionGoalPace.Gentle, null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Succeeded.Should().BeTrue();
        result.Value.AlgorithmVersion.Should().Be("ai-nutrition-goals-v1");
        await unit.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await nutrition.DidNotReceive().AddProfileAsync(Arg.Any<NutritionProfile>(), Arg.Any<CancellationToken>());
        await recommendations.Received(1).RecommendAsync(Arg.Any<AiNutritionRecommendationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Calculate_AiUnavailable_DoesNotFallBackToMifflin()
    {
        var nutrition = Substitute.For<INutritionRepository>();
        var fitness = Substitute.For<IFitnessRepository>();
        var assessment = FitnessAssessment.Create(Guid.NewGuid(), _userId, _tenantId);
        assessment.ApplyDraft(new DateOnly(1998, 1, 1), "Female", 165, 70, 65, null, null, null, UnitSystem.Metric, "WeightLoss", null, null, null, FitnessLevel.Intermediate, null, null, null, null, null, """{"activityLevel":"Moderate"}""", null, 8, 100, true, true);
        fitness.GetAssessmentAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(assessment);
        var recommendations = Substitute.For<IAINutritionRecommendationService>();
        recommendations.RecommendAsync(Arg.Any<AiNutritionRecommendationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AiNutritionRecommendationResult(false, false, false, [], ["provider"], [], "ai-nutrition-goals-v1", "nutrition-goals-ai-v1", "Groq", "model", null, null, 0, null, null, null, null, null, null, null, null, [], null, null, null, false, null, null, null, "ProviderFailure", null, "ai.unavailable", "The AI service is not available."));
        var handler = Handler(nutrition, fitness, Substitute.For<IUnitOfWork>(), recommendations);

        var result = await handler.Handle(new CalculateNutritionGoalsCommand(NutritionGoalKind.LoseFat, NutritionGoalPace.Gentle, null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Succeeded.Should().BeFalse();
        result.Value.FailureCode.Should().Be("ai.unavailable");
        result.Value.DailyCalorieTarget.Should().BeNull();
        result.Value.AlgorithmVersion.Should().NotContain("mifflin");
    }

    [Fact]
    public async Task Save_PersistsTargetsAndRejectsInconsistentMacros()
    {
        var nutrition = Substitute.For<INutritionRepository>();
        var profile = NutritionProfile.Create(Guid.NewGuid(), _userId, _tenantId);
        nutrition.GetProfileAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(profile);
        var fitness = Substitute.For<IFitnessRepository>();
        var unit = Substitute.For<IUnitOfWork>();
        var handler = Handler(nutrition, fitness, unit, Substitute.For<IAINutritionRecommendationService>());

        var invalid = await handler.Handle(new SaveNutritionGoalsCommand(
            NutritionCalculationMode.Manual,
            NutritionGoalKind.MaintainWeight,
            NutritionGoalPace.Maintain,
            2000,
            200,
            200,
            100,
            2500,
            3,
            DietaryPreference.Vegetarian,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null), CancellationToken.None);

        invalid.IsSuccess.Should().BeFalse();
        invalid.Error.Code.Should().Be("nutrition.macros_inconsistent");

        var valid = await handler.Handle(new SaveNutritionGoalsCommand(
            NutritionCalculationMode.Manual,
            NutritionGoalKind.MaintainWeight,
            NutritionGoalPace.Maintain,
            1865,
            120,
            200,
            65,
            2500,
            3,
            DietaryPreference.Vegetarian,
            ["calories"],
            null,
            null,
            null,
            null,
            null,
            null,
            null), CancellationToken.None);

        valid.IsSuccess.Should().BeTrue();
        profile.DailyCalorieTarget.Should().Be(1865);
        profile.CalculationMode.Should().Be(NutritionCalculationMode.Manual);
        await unit.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_Automatic_RequiresValidatedAiRecommendation()
    {
        var nutrition = Substitute.For<INutritionRepository>();
        var profile = NutritionProfile.Create(Guid.NewGuid(), _userId, _tenantId);
        nutrition.GetProfileAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(profile);
        var fitness = Substitute.For<IFitnessRepository>();
        var assessment = FitnessAssessment.Create(Guid.NewGuid(), _userId, _tenantId);
        assessment.ApplyDraft(new DateOnly(1998, 1, 1), "Female", 165, 70, 65, null, null, null, UnitSystem.Metric, "WeightLoss", null, null, null, FitnessLevel.Intermediate, null, null, null, null, null, """{"activityLevel":"Moderate"}""", null, 8, 100, true, true);
        fitness.GetAssessmentAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(assessment);
        var handler = Handler(nutrition, fitness, Substitute.For<IUnitOfWork>(), Substitute.For<IAINutritionRecommendationService>());

        var rejected = await handler.Handle(new SaveNutritionGoalsCommand(
            NutritionCalculationMode.Automatic,
            NutritionGoalKind.LoseFat,
            NutritionGoalPace.Gentle,
            1800,
            120,
            195,
            60,
            2800,
            3,
            DietaryPreference.Vegetarian,
            null,
            1400,
            2100,
            -300,
            1800,
            "mifflin-st-jeor-v2",
            null,
            null), CancellationToken.None);

        rejected.IsSuccess.Should().BeFalse();
        rejected.Error.Code.Should().Be("nutrition.calculation_failed");
    }

    [Fact]
    public async Task Save_Automatic_PersistsAiMetadataAndHistory()
    {
        var nutrition = Substitute.For<INutritionRepository>();
        var profile = NutritionProfile.Create(Guid.NewGuid(), _userId, _tenantId);
        nutrition.GetProfileAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(profile);
        var fitness = Substitute.For<IFitnessRepository>();
        var assessment = FitnessAssessment.Create(Guid.NewGuid(), _userId, _tenantId);
        assessment.ApplyDraft(new DateOnly(1998, 1, 1), "Female", 165, 70, 65, null, null, null, UnitSystem.Metric, "WeightLoss", null, null, null, FitnessLevel.Intermediate, null, null, null, null, null, """{"activityLevel":"Moderate"}""", null, 8, 100, true, true);
        fitness.GetAssessmentAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(assessment);
        var unit = Substitute.For<IUnitOfWork>();
        var handler = Handler(nutrition, fitness, unit, Substitute.For<IAINutritionRecommendationService>());

        var saved = await handler.Handle(new SaveNutritionGoalsCommand(
            NutritionCalculationMode.Automatic,
            NutritionGoalKind.LoseFat,
            NutritionGoalPace.Gentle,
            1800,
            120,
            195,
            60,
            2800,
            3,
            DietaryPreference.Vegetarian,
            null,
            1400,
            2100,
            -300,
            1800,
            "ai-nutrition-goals-v1",
            null,
            "fingerprint",
            120,
            195,
            60,
            2800,
            "Groq",
            "openai/gpt-oss-120b",
            "nutrition-goals-ai-v1",
            """{"ageYears":28}""",
            """{"bmrKcal":1400}""",
            """{"bmrKcal":1400,"recommendedCaloriesKcal":1800}""",
            "Valid",
            new DateTime(2026, 12, 9, 11, 0, 0, DateTimeKind.Utc)), CancellationToken.None);

        saved.IsSuccess.Should().BeTrue();
        profile.AiProvider.Should().Be("Groq");
        profile.AiModel.Should().Be("openai/gpt-oss-120b");
        profile.AiValidationStatus.Should().Be("Valid");
        profile.CalculationAlgorithmVersion.Should().Be("ai-nutrition-goals-v1");
        await nutrition.Received(1).AddGoalHistoryAsync(Arg.Any<NutritionGoalHistory>(), Arg.Any<CancellationToken>());
        await unit.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private NutritionGoalsHandler Handler(
        INutritionRepository nutrition,
        IFitnessRepository fitness,
        IUnitOfWork unit,
        IAINutritionRecommendationService recommendations)
    {
        var guard = Substitute.For<IOperationGuard>();
        guard.AllowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(_tenantId);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc));
        return new NutritionGoalsHandler(guard, actor, nutrition, fitness, new NutritionCalculationService(), recommendations, unit, clock);
    }

    private static AiNutritionRecommendationResult AiSuccess() =>
        new(
            true,
            true,
            false,
            [],
            [],
            ["assumption"],
            "ai-nutrition-goals-v1",
            "nutrition-goals-ai-v1",
            "Groq",
            "openai/gpt-oss-120b",
            1400,
            2100,
            -300,
            1800,
            1500,
            2100,
            1800,
            120,
            195,
            60,
            2800,
            [new AiNutritionMealShare(1, "Breakfast", 30)],
            new NutritionCalculationExplanation(1400, 2100, 0, -300, 1800, 120, 195, 60, 2800, 480, 780, 540, "p", "f", "c", "w"),
            "High",
            "Suitable",
            false,
            "{}",
            "{}",
            "{}",
            "Valid",
            new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc),
            null,
            null);
}
