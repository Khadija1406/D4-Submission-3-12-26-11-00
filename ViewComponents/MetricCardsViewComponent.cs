using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PulseMvc.Models;
using PulseMvc.Models.ViewModels;
using PulseMvc.Repositories.Interfaces;
using PulseMvc.Services;

namespace PulseMvc.ViewComponents;

public class MetricCardsViewComponent : ViewComponent
{
    private readonly IProblemRepository _problemRepository;
    private readonly IGenericRepository<DailyCheckIn> _checkInRepository;
    private readonly IGenericRepository<UserExperiment> _experimentRepository;
    private readonly IPulseCacheService _cache;

    public MetricCardsViewComponent(
        IProblemRepository problemRepository,
        IGenericRepository<DailyCheckIn> checkInRepository,
        IGenericRepository<UserExperiment> experimentRepository,
        IPulseCacheService cache)
    {
        _problemRepository = problemRepository;
        _checkInRepository = checkInRepository;
        _experimentRepository = experimentRepository;
        _cache = cache;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var vm = new MetricCardsViewModel();
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return View(vm);
        }

        var reports = await _cache.GetOrCreateUserCacheAsync(userId, "reports", async () =>
            (await _problemRepository.GetAllAsync(userId)).ToList());
        var checkIns = (await _checkInRepository.GetByUserIdAsync(userId))
            .OrderBy(c => c.CheckInDate)
            .ToList();
        var experiments = (await _experimentRepository.GetByUserIdAsync(userId)).ToList();

        var recentCutoff = DateTime.UtcNow.Date.AddDays(-6).ToString("yyyy-MM-dd");
        var thisWeekCheckIns = checkIns.Where(c => string.CompareOrdinal(c.CheckInDate, recentCutoff) >= 0).ToList();
        var priorWeekCheckIns = checkIns.Where(c => string.CompareOrdinal(c.CheckInDate, recentCutoff) < 0).ToList();

        if (thisWeekCheckIns.Count > 0)
        {
            vm.CheckInsThisWeek = Math.Min(7, thisWeekCheckIns.Count);
            var avgEnergy = thisWeekCheckIns.Average(c => c.EnergyScore);
            vm.AverageEnergy = $"{avgEnergy:F1} / 10";
            if (priorWeekCheckIns.Count > 0)
            {
                var diff = avgEnergy - priorWeekCheckIns.Average(c => c.EnergyScore);
                vm.EnergyTrend = diff >= 0
                    ? $"↑ {diff:F1} from last week"
                    : $"↓ {Math.Abs(diff):F1} from last week";
            }
            else
            {
                vm.EnergyTrend = $"Based on {thisWeekCheckIns.Count} check-in(s)";
            }
        }
        else if (reports.Count > 0)
        {
            vm.CheckInsThisWeek = Math.Min(7, reports.Count);
            vm.AverageEnergy = $"{reports.Average(r => r.Score):F1} / 10";
            vm.EnergyTrend = $"From {reports.Count} saved report(s)";
        }

        if (reports.Count > 0)
        {
            var distinctDomains = reports.Select(r => r.Domain).Where(d => !string.IsNullOrWhiteSpace(d)).Distinct().Count();
            var recurring = reports.Count(r => r.Occ.Count >= 3);
            vm.NewPatternsCount = Math.Max(recurring, distinctDomains);
            vm.PatternsSub = distinctDomains == 1 ? "Across 1 part of your life" : $"Across {distinctDomains} parts of your life";
        }

        if (experiments.Count > 0)
        {
            vm.ActiveExperimentsCount = experiments.Count;
            vm.ExperimentsSub = "One small step at a time";
        }

        return View(vm);
    }
}
