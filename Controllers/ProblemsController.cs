using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using PulseMvc.Hubs;
using PulseMvc.Models;
using PulseMvc.Models.ViewModels;
using PulseMvc.Repositories.Interfaces;
using PulseMvc.Services;

namespace PulseMvc.Controllers;

[Authorize]
public class ProblemsController : Controller
{
    private readonly IProblemRepository _problemRepository;
    private readonly IGenericRepository<PulseNotification> _notificationRepository;
    private readonly IPulseCacheService _cache;
    private readonly IHubContext<PulseNotificationHub> _hubContext;
    private readonly ILogger<ProblemsController> _logger;

    public ProblemsController(
        IProblemRepository problemRepository,
        IGenericRepository<PulseNotification> notificationRepository,
        IPulseCacheService cache,
        IHubContext<PulseNotificationHub> hubContext,
        ILogger<ProblemsController> logger)
    {
        _problemRepository = problemRepository;
        _notificationRepository = notificationRepository;
        _cache = cache;
        _hubContext = hubContext;
        _logger = logger;
    }

    private string? GetCurrentUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    private async Task PushNotificationAsync(string userId, string title, string message, string type = "info")
    {
        var notif = new PulseNotification
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            UserId = userId,
            Title = title,
            Message = message,
            NotificationType = type,
            IsRead = 0,
            CreatedAt = DateTime.UtcNow.ToString("o")
        };
        await _notificationRepository.InsertAsync(notif);

        await _hubContext.Clients.Group($"user_{userId}").SendAsync("ReceiveNotification", new
        {
            id = notif.Id,
            title = notif.Title,
            message = notif.Message,
            type = notif.NotificationType,
            timestamp = notif.CreatedAt
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        try
        {
            var problems = await _cache.GetOrCreateUserCacheAsync(userId, "reports", async () =>
            {
                return (await _problemRepository.GetAllAsync(userId)).ToList();
            });

            return Json(problems);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving problems for user {UserId}", userId);
            return StatusCode(500, new { message = "Error loading reports" });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetById(string id)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(id)) return BadRequest();

        var problem = await _problemRepository.GetByIdAsync(id);
        if (problem == null)
        {
            return NotFound(new { message = "Report not found" });
        }
        if (!string.Equals(problem.UserId, userId, StringComparison.Ordinal))
        {
            return Forbid();
        }
        return Json(problem);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProblemRequest request)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (request == null || string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new { success = false, message = "Title is required" });
        }

        try
        {
            var newId = await _problemRepository.CreateAsync(request, userId);
            _cache.InvalidateUserCache(userId);

            var count = HttpContext.Session.GetInt32("Pulse.ReportsAddedCount") ?? 0;
            HttpContext.Session.SetInt32("Pulse.ReportsAddedCount", count + 1);

            await PushNotificationAsync(userId, "New report saved", $"Saved \"{request.Title.Trim()}\" to your workspace ✨", "report");

            return Json(new { success = true, id = newId, message = "Report saved to your workspace ✨" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating report");
            return StatusCode(500, new { success = false, message = "Could not save report" });
        }
    }

    [HttpPost]
    public async Task<IActionResult> UpdateStatus([FromBody] UpdateStatusRequest request)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (request == null || string.IsNullOrEmpty(request.Id))
        {
            return BadRequest(new { success = false, message = "Invalid request" });
        }

        var existing = await _problemRepository.GetByIdForUserAsync(request.Id, userId);
        if (existing == null) return Forbid();

        var success = await _problemRepository.UpdateStatusAsync(request.Id, request.Status, userId);
        if (success)
        {
            _cache.InvalidateUserCache(userId);
            await PushNotificationAsync(userId, "Status updated", $"Updated \"{existing.Title}\" to {request.Status}", "status");
        }
        return Json(new { success });
    }

    [HttpPost]
    public async Task<IActionResult> AddOccurrence([FromBody] AddOccurrenceRequest request)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (request == null || string.IsNullOrEmpty(request.ProblemId))
        {
            return BadRequest(new { success = false, message = "Invalid request" });
        }

        var existing = await _problemRepository.GetByIdForUserAsync(request.ProblemId, userId);
        if (existing == null) return Forbid();

        var date = string.IsNullOrWhiteSpace(request.Date) ? DateTime.UtcNow.ToString("yyyy-MM-dd") : request.Date;
        var success = await _problemRepository.AddOccurrenceAsync(request.ProblemId, date, request.Note ?? "", userId);
        if (success)
        {
            _cache.InvalidateUserCache(userId);
            var newCount = existing.Occ.Count + 1;
            var msg = newCount >= 4
                ? $"🔔 Pattern alert: \"{existing.Title}\" has now occurred {newCount} times."
                : $"Occurrence logged for \"{existing.Title}\" ♡";
            await PushNotificationAsync(userId, newCount >= 4 ? "Recurring pattern" : "Occurrence logged", msg, newCount >= 4 ? "alert" : "occurrence");
        }
        return Json(new { success });
    }

    [HttpPost]
    public async Task<IActionResult> SetTriedSolution([FromBody] SetTriedSolutionRequest request)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (request == null || string.IsNullOrEmpty(request.ProblemId) || string.IsNullOrEmpty(request.SolutionKey))
        {
            return BadRequest(new { success = false, message = "Invalid request" });
        }

        var existing = await _problemRepository.GetByIdForUserAsync(request.ProblemId, userId);
        if (existing == null) return Forbid();

        var success = await _problemRepository.SetTriedSolutionAsync(request.ProblemId, request.SolutionKey, request.Status, request.Note ?? "", userId);
        if (success) _cache.InvalidateUserCache(userId);
        return Json(new { success });
    }

    [HttpDelete]
    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (string.IsNullOrEmpty(id))
        {
            return BadRequest(new { success = false, message = "ID is required" });
        }

        var existing = await _problemRepository.GetByIdForUserAsync(id, userId);
        if (existing == null) return Forbid();

        var success = await _problemRepository.DeleteAsync(id, userId);
        if (success)
        {
            _cache.InvalidateUserCache(userId);
            await PushNotificationAsync(userId, "Report deleted", $"Removed \"{existing.Title}\" from your workspace.", "info");
        }
        return Json(new { success, message = success ? "Report deleted" : "Report not found" });
    }
}
