using System.Text.Json;
using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class AiNutritionRecommendationServiceTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly DateTime _utcNow = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ValidAiResponse_ReturnsTargetsWithoutMifflinFallback()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Success(ValidPayloadJson()));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeTrue();
        result.DailyCalorieTarget.Should().Be(1800);
        result.AlgorithmVersion.Should().Be("ai-nutrition-goals-v1");
        result.AlgorithmVersion.Should().NotContain("mifflin");
        result.ValidationStatus.Should().Be("Valid");
        result.ValidatedRecommendationJson.Should().NotBeNullOrWhiteSpace();
        await provider.Received(1).CompleteAsync(Arg.Is<AiCompletionRequest>(request => request.JsonObjectResponse), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InvalidJson_FailsWithoutDeterministicFallback()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Success("not-json"));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be("ai.invalid_output");
        result.DailyCalorieTarget.Should().BeNull();
        result.ValidationStatus.Should().Be("Invalid");
    }

    [Fact]
    public async Task MissingOutputFields_FailsValidation()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Success("""{"suitabilityStatus":"Suitable","requiresProfessionalReview":false}"""));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().BeOneOf("ai.invalid_output", "nutrition.calorie_out_of_range");
    }

    [Fact]
    public async Task InconsistentMacros_AreRejected()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Success(ValidPayloadJson(protein: 200, carbs: 200, fat: 100, calories: 1800)));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().BeOneOf("nutrition.macros_inconsistent", "nutrition.macros_infeasible");
    }

    [Fact]
    public async Task UnsupportedHealthConditions_BlockAggressiveGoalsBeforeProvider()
    {
        var provider = Substitute.For<IAiProvider>();
        var assessment = Summary(safety: ["pregnancy"], blocksAggressive: true);
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(assessment, NutritionGoalKind.LoseFat, NutritionGoalPace.Gentle), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be("nutrition.manual_required");
        await provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MissingAssessment_FailsWithoutProviderCall()
    {
        var provider = Substitute.For<IAiProvider>();
        var assessment = new NutritionAssessmentSummary(false, false, null, null, null, null, null, null, null, null, null, ["assessment"], false, false, string.Empty, []);
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(assessment), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be("nutrition.assessment_incomplete");
        await provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProviderTimeout_ReturnsUnavailableWithoutFallback()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AiCompletionResult(false, null, 0, 0, "timeout", "Groq", "model"));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be("ai.unavailable");
        result.ValidationStatus.Should().Be("ProviderFailure");
        result.DailyCalorieTarget.Should().BeNull();
    }

    [Fact]
    public async Task ProviderFailure_DoesNotSaveTargets()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AiCompletionResult(false, null, 0, 0, "unavailable", "Groq", "model"));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.ValidatedRecommendationJson.Should().BeNull();
    }

    [Fact]
    public async Task QuotaFailure_SurfacesWithoutMifflinFallback()
    {
        var quota = Substitute.For<IAiQuotaService>();
        quota.AllowAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(AiErrors.Quota));
        var provider = Substitute.For<IAiProvider>();
        var sut = Service(provider, quota);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be("ai.quota");
        await provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AiRejectionUnsupportedPopulation_MapsToManualRequired()
    {
        var provider = Substitute.For<IAiProvider>();
        provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Success("""{"suitabilityStatus":"UnsupportedPopulation","requiresProfessionalReview":true,"rejectionCode":"unsupported_population","rejectionMessage":"Seek clinical guidance.","bmrKcal":0,"tdeeKcal":0,"recommendedCaloriesKcal":0,"calorieAdjustmentKcal":0,"proteinGrams":0,"carbohydrateGrams":0,"fatGrams":0,"waterTargetMl":0}"""));
        var sut = Service(provider);

        var result = await sut.RecommendAsync(Request(), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be("nutrition.manual_required");
        result.ValidationStatus.Should().Be("Rejected");
    }

    private AiNutritionRecommendationService Service(IAiProvider provider, IAiQuotaService? quota = null)
    {
        var limits = Substitute.For<IAiLimits>();
        limits.Provider.Returns("Groq");
        limits.Model.Returns("openai/gpt-oss-120b");
        limits.MaxTokens.Returns(800);
        limits.CostPerThousandTokens.Returns(0.01m);
        if (quota is null)
        {
            quota = Substitute.For<IAiQuotaService>();
            quota.AllowAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        }

        var ai = Substitute.For<IAiRepository>();
        var unit = Substitute.For<IUnitOfWork>();
        return new AiNutritionRecommendationService(provider, limits, quota, ai, unit);
    }

    private AiNutritionRecommendationRequest Request(
        NutritionAssessmentSummary? assessment = null,
        NutritionGoalKind goal = NutritionGoalKind.LoseFat,
        NutritionGoalPace pace = NutritionGoalPace.Gentle) =>
        new(_userId, _tenantId, assessment ?? Summary(), goal, pace, null, null, 2500, _utcNow);

    private static NutritionAssessmentSummary Summary(IReadOnlyList<string>? safety = null, bool blocksAggressive = false) =>
        new(true, true, 28, "Female", 165m, 70m, 65m, ActivityLevel.Moderate, "WeightLoss", DietaryPreference.Vegetarian, 3, Array.Empty<string>(), true, blocksAggressive, "fingerprint", safety ?? Array.Empty<string>());

    private static AiCompletionResult Success(string content) =>
        new(true, content, 10, 20, string.Empty, "Groq", "openai/gpt-oss-120b");

    private static string ValidPayloadJson(decimal protein = 120, decimal carbs = 195, decimal fat = 60, decimal calories = 1800) =>
        JsonSerializer.Serialize(new
        {
            bmrKcal = 1400,
            tdeeKcal = 2100,
            recommendedCaloriesKcal = calories,
            calorieAdjustmentKcal = calories - 2100,
            proteinGrams = protein,
            carbohydrateGrams = carbs,
            fatGrams = fat,
            waterTargetMl = 2800,
            minCaloriesKcal = 1500,
            maxCaloriesKcal = 2100,
            mealDistribution = new[]
            {
                new { mealIndex = 1, label = "Breakfast", calorieSharePercent = 25m },
                new { mealIndex = 2, label = "Lunch", calorieSharePercent = 35m },
                new { mealIndex = 3, label = "Dinner", calorieSharePercent = 40m },
            },
            explanation = new
            {
                summary = "Conservative fat-loss target",
                bmrBasis = "Estimated resting energy",
                tdeeBasis = "Activity-adjusted",
                adjustmentBasis = "Gentle deficit",
                proteinBasis = "Goal-aware protein",
                fatBasis = "Dietary preference aware fat",
                carbohydrateBasis = "Remainder",
                waterBasis = "Hydration estimate",
            },
            assumptions = new[] { "Weight is current" },
            warnings = Array.Empty<string>(),
            confidence = "High",
            suitabilityStatus = "Suitable",
            requiresProfessionalReview = false,
            rejectionCode = (string?)null,
            rejectionMessage = (string?)null,
        });
}
