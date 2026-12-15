using LifeFitAI.Api.Contracts;
using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LifeFitAI.Api.Controllers;

[Authorize]
[EnableRateLimiting("ai")]
public sealed class AIController : ApiControllerBase
{
    public AIController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpPost("ai/coach/chat")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> Coach(CoachChatRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new CoachChatCommand(request.Message, request.ConversationId), cancellationToken)).ToActionResult();

    [HttpPost("ai/workouts/generate")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> GenerateWorkout(GenerateWorkoutRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new GenerateWorkoutCommand(request.Notes, request.PlanDays ?? 30), cancellationToken)).ToActionResult();

    [HttpPost("ai/workouts/by-muscle/matches")]
    [RequiresPermission(PermissionCodes.ExerciseRead)]
    public async Task<IActionResult> MuscleMatches(MuscleWorkoutRequest? request, CancellationToken cancellationToken) =>
        (await Sender.Send(new MatchMuscleExercisesQuery(request?.TargetMuscleGroupIds ?? [], request?.ExperienceLevel, request?.Equipment ?? []), cancellationToken)).ToActionResult();

    [HttpPost("ai/workouts/by-muscle")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> GenerateMuscleWorkout(MuscleWorkoutRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new GenerateMuscleWorkoutCommand(request.TargetMuscleGroupIds ?? [], request.FitnessGoal ?? string.Empty, request.ExperienceLevel ?? string.Empty, request.DurationMinutes ?? 0, request.Equipment ?? []), cancellationToken)).ToActionResult();

    [HttpPost("ai/nutrition/advice")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> NutritionAdvice(NutritionAdviceRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new NutritionAdviceCommand(request.Question), cancellationToken)).ToActionResult();

    [HttpPost("ai/progress/insight")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> ProgressInsight(CancellationToken cancellationToken) =>
        (await Sender.Send(new ProgressInsightCommand(), cancellationToken)).ToActionResult();

    [HttpPost("ai/workouts/sessions/{sessionId:guid}/review")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> GenerateWorkoutReview(Guid sessionId, GenerateWorkoutReviewRequest? request, CancellationToken cancellationToken) =>
        (await Sender.Send(new GenerateWorkoutReviewCommand(sessionId, request?.Regenerate ?? false), cancellationToken)).ToActionResult();

    [HttpGet("ai/workouts/sessions/{sessionId:guid}/review")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> WorkoutReview(Guid sessionId, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetWorkoutReviewQuery(sessionId), cancellationToken)).ToActionResult();

    [HttpGet("ai/workouts/reviews/latest")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> LatestWorkoutReview(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetLatestWorkoutReviewQuery(), cancellationToken)).ToActionResult();

    [HttpGet("ai/conversations")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> Conversations(int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListConversationsQuery(page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("ai/conversations/{id:guid}")]
    [RequiresPermission(PermissionCodes.AiUse)]
    public async Task<IActionResult> Conversation(Guid id, int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetConversationQuery(id, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();
}
