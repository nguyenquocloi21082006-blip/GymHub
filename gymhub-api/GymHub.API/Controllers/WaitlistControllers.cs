using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Services;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymHub.API.Controllers;

[ApiController]
[Route("api/sessions/{sessionId:guid}/waitlist")]
public sealed class SessionWaitlistController(IWaitlistService waitlistService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SessionWaitlistResponseDto>> GetSessionWaitlist(
        Guid sessionId,
        CancellationToken ct)
    {
        var currentMemberId = TryGetCurrentMemberId();
        var includeDetails = User.IsInRole(nameof(UserRole.Admin)) || User.IsInRole(nameof(UserRole.Trainer));
        var result = await waitlistService.GetSessionWaitlistAsync(sessionId, currentMemberId, includeDetails, ct);
        return Ok(result);
    }

    [Authorize(Policy = "MemberPolicy")]
    [HttpPost]
    public async Task<ActionResult<WaitlistActionResultDto>> JoinWaitlist(
        Guid sessionId,
        CancellationToken ct)
    {
        var memberId = RequireCurrentMemberId();
        var result = await waitlistService.JoinWaitlistAsync(sessionId, memberId, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [Authorize(Policy = "MemberPolicy")]
    [HttpPost("leave")]
    public async Task<ActionResult<WaitlistActionResultDto>> LeaveWaitlist(
        Guid sessionId,
        CancellationToken ct)
    {
        var memberId = RequireCurrentMemberId();
        var result = await waitlistService.LeaveWaitlistAsync(sessionId, memberId, ct);
        return Ok(result);
    }

    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Trainer)}")]
    [HttpPost("promote")]
    public async Task<ActionResult<WaitlistPromotionResultDto>> PromoteNext(
        Guid sessionId,
        CancellationToken ct)
    {
        var result = await waitlistService.PromoteNextFromWaitlistAsync(sessionId, ct);
        return Ok(result);
    }

    private Guid? TryGetCurrentMemberId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    private Guid RequireCurrentMemberId() =>
        TryGetCurrentMemberId()
        ?? throw new UnauthorizedDomainException("Token không hợp lệ.");
}

[ApiController]
[Authorize(Policy = "MemberPolicy")]
[Route("api/me/waitlist")]
public sealed class MyWaitlistController(IWaitlistService waitlistService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MyWaitlistItemDto>>> GetMyWaitlist(CancellationToken ct)
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(raw, out var memberId))
        {
            throw new UnauthorizedDomainException("Token không hợp lệ.");
        }

        return Ok(await waitlistService.GetMyWaitlistAsync(memberId, ct));
    }
}
