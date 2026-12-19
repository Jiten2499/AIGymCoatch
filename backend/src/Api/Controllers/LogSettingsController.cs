using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class LogSettingsController : ApiControllerBase
{
    public LogSettingsController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("platform/settings/logging")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetLogSettingsQuery(), cancellationToken)).ToActionResult();

    [HttpPut("platform/settings/logging")]
    public async Task<IActionResult> Update(LogSettingsBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdateLogSettingsCommand(body.Level), cancellationToken)).ToActionResult();
}

public sealed record LogSettingsBody(string Level);
