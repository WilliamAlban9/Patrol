using System.Diagnostics;
using System.Globalization;
using Patrol.Core.Configuration;
using Patrol.Scheduling;

namespace Patrol.Core.Schedules;

/// <summary>
/// Generates the weekly schedule of a supervisor: reads the configuration, builds the week, runs the model
/// (minimum deficit, lexicographic minimax and draw) and saves the result as a draft. A strict schedule covers
/// every contracted round; an elastic one shows the deficit and its cause. A fixed schedule is never used as a
/// fallback, because it would bring back the pattern the model removes.
/// </summary>
public sealed class ScheduleService(IScheduleRepository schedules, ICatalogRepository catalog, TimeProvider clock)
{
    public static readonly Error NotMonday = new("schedules.not_monday", "La semana debe empezar en lunes.");
    public static readonly Error PastWeek = new("schedules.past_week", "No se generan calendarios de semanas pasadas.");
    public static readonly Error Published = new(
        "schedules.published", "El calendario de esa semana ya está publicado y no se puede volver a generar.");
    public static readonly Error MissingCompany = new(
        "schedules.no_company", "Faltan los datos de la empresa (permanencia y desplazamiento).");
    public static readonly Error MissingPattern = new("schedules.no_pattern", "El supervisor no tiene jornada configurada.");
    public static readonly Error MissingSlots = new("schedules.no_slots", "El supervisor no tiene franjas configuradas.");
    public static readonly Error MissingClients = new(
        "schedules.no_clients", "El supervisor no tiene clientes activos con rondas contratadas.");
    public static readonly Error NoServiceSlots = new(
        "schedules.no_service", "El supervisor no tiene franjas con capacidad en los turnos de servicio de esa semana.");

    /// <summary>Monday of the week that contains the given date.</summary>
    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public DateOnly CurrentWeek() => MondayOf(DateOnly.FromDateTime(clock.GetLocalNow().DateTime));

    public Task<IReadOnlyList<WeekScheduleStatus>> GetWeekAsync(DateOnly weekStart) =>
        schedules.GetWeekStatusAsync(weekStart.ToDateTime(TimeOnly.MinValue));

    /// <summary>Generates (or regenerates, while it is a draft) the schedule of one supervisor.</summary>
    public async Task<Result<int>> GenerateAsync(int supervisorId, DateOnly weekStart, int userId, int? seed = null)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Monday)
        {
            return Result<int>.Failure(NotMonday);
        }

        // The current week is allowed: its rounds still to come can be scheduled and published.
        if (weekStart < CurrentWeek())
        {
            return Result<int>.Failure(PastWeek);
        }

        var week = await schedules.GetWeekStatusAsync(weekStart.ToDateTime(TimeOnly.MinValue));
        if (week.Any(s => s.SupervisorId == supervisorId && s.Status == ScheduleStatus.Published))
        {
            return Result<int>.Failure(Published);
        }

        var company = await catalog.GetCompanySettingsAsync();
        if (company is null)
        {
            return Result<int>.Failure(MissingCompany);
        }

        var inputs = await schedules.GetInputsAsync(supervisorId);
        if (inputs.Pattern is null)
        {
            return Result<int>.Failure(MissingPattern);
        }

        if (inputs.Slots.Count == 0)
        {
            return Result<int>.Failure(MissingSlots);
        }

        if (inputs.Clients.Count == 0)
        {
            return Result<int>.Failure(MissingClients);
        }

        var pattern = new ShiftPattern(
            TimeOnly.FromTimeSpan(inputs.Pattern.ShiftStartTime),
            inputs.Pattern.ShiftHours,
            DateOnly.FromDateTime(inputs.Pattern.RotationAnchorDate),
            inputs.Pattern.ShiftsOn,
            inputs.Pattern.ShiftsOff);
        var definitions = inputs.Slots
            .Select(s => new SlotDefinition(s.TimeSlotId, TimeOnly.FromTimeSpan(s.StartTime), TimeOnly.FromTimeSpan(s.EndTime), s.ReservedMinutes))
            .ToList();
        var times = new VisitTimes((double)company.AverageStayMinutes, (double)company.AverageTravelMinutes);
        var slots = WeekPlanner.Build(weekStart, pattern, definitions, times);
        if (slots.Count == 0)
        {
            return Result<int>.Failure(NoServiceSlots);
        }

        // Vulnerability of each pair: profile of the property type for the day on which the slot starts.
        var weights = inputs.Vulnerability.ToDictionary(v => (v.PropertyTypeId, v.DayOfWeek, v.TimeSlotId), v => (double)v.Weight);
        foreach (var client in inputs.Clients)
        {
            foreach (var slot in slots)
            {
                if (!weights.ContainsKey((client.PropertyTypeId, slot.IsoDayOfWeek, slot.TimeSlotId)))
                {
                    return Result<int>.Failure(new Error(
                        "schedules.no_vulnerability",
                        $"Falta el peso de vulnerabilidad del tipo de inmueble {client.PropertyTypeId} el día {slot.IsoDayOfWeek} en la franja {slot.TimeSlotId}."));
                }
            }
        }

        var clientInputs = inputs.Clients.Select(c => new ClientInput(c.Id, c.RiskLevel, c.ContractedRoundsPerWeek)).ToList();
        SchedulingProblem problem;
        try
        {
            problem = WeekPlanner.CreateProblem(
                clientInputs, slots, (i, slot) => weights[(inputs.Clients[i].PropertyTypeId, slot.IsoDayOfWeek, slot.TimeSlotId)]);
        }
        catch (ArgumentException exception)
        {
            return Result<int>.Failure(new Error("schedules.invalid_data", $"Datos no válidos para el modelo: {exception.Message}"));
        }

        var watch = Stopwatch.StartNew();
        var solution = LexicographicSolver.Solve(problem);
        if (!solution.IsFeasible)
        {
            return Result<int>.Failure(new Error("schedules.no_solution", $"El modelo no encontró solución ({solution.Status})."));
        }

        var drawSeed = seed ?? Random.Shared.Next(1, int.MaxValue);
        var drawn = ScheduleSampler.Sample(problem, solution, drawSeed);
        watch.Stop();

        var draft = new ScheduleDraft(
            supervisorId,
            weekStart.ToDateTime(TimeOnly.MinValue),
            IsElastic: !solution.IsStrict,
            DeficitTotal: Math.Round((decimal)solution.TotalDeficit, 4),
            Diagnostic: solution.IsStrict ? null : Diagnose(inputs.Clients, solution, weekStart, slots.Select(x => x.ShiftIndex).Distinct().Count()),
            MaxAttackerUtility: solution.MaxLoss,
            RandomSeed: drawSeed,
            SolveMilliseconds: (int)watch.ElapsedMilliseconds,
            LexStages: solution.Stages,
            Tolerance: solution.Tolerance,
            GeneratedByUserId: userId,
            Clients: inputs.Clients.Select((c, i) => new DraftClient(
                c.Id, c.PropertyTypeId, c.RiskLevel, c.ContractedRoundsPerWeek, drawn.RoundsOf(i))).ToList(),
            Slots: slots.Select((s, j) => new DraftSlot(
                j, s.ShiftDate.ToDateTime(TimeOnly.MinValue), s.TimeSlotId, s.StartsAt, s.EndsAt, s.Capacity)).ToList(),
            Coverage: Coverage(inputs.Clients, slots.Count, solution, drawn));

        return Result<int>.Success(await schedules.SaveDraftAsync(draft));
    }

    /// <summary>
    /// Generates the schedule of every supervisor for the week, one after another (each one is a separate model,
    /// because a supervisor's capacity cannot be used by another). Published schedules are left untouched.
    /// </summary>
    public async Task<IReadOnlyList<(string Supervisor, Result Result)>> GenerateAllAsync(DateOnly weekStart, int userId)
    {
        var results = new List<(string, Result)>();
        foreach (var supervisor in await GetWeekAsync(weekStart))
        {
            if (supervisor.Status == ScheduleStatus.Published)
            {
                continue;
            }

            var result = await GenerateAsync(supervisor.SupervisorId, weekStart, userId);
            results.Add((supervisor.SupervisorName, result.IsSuccess ? Result.Success() : Result.Failure(result.Error!)));
        }

        return results;
    }

    public static readonly Error NotFound = new("schedules.not_found", "El calendario no existe.");
    public static readonly Error NotElastic = new("schedules.not_elastic", "Solo se aprueba un calendario elástico en borrador.");
    public static readonly Error NeedsApproval = new(
        "schedules.needs_approval", "Es un calendario elástico: apruébelo antes de publicarlo.");
    public static readonly Error WeekEnded = new("schedules.week_ended", "La semana ya terminó; su calendario no se puede publicar.");

    public Task<ScheduleView?> GetViewAsync(int scheduleId) => schedules.GetViewAsync(scheduleId);

    /// <summary>
    /// Explicit approval of an elastic schedule by the administrator, after reviewing its deficit and diagnostic.
    /// It is required before publishing it and is undone if the schedule is regenerated.
    /// </summary>
    public async Task<Result> ApproveElasticAsync(int scheduleId, int userId)
    {
        var view = await schedules.GetViewAsync(scheduleId);
        if (view is null)
        {
            return Result.Failure(NotFound);
        }

        if (view.Header.Status != ScheduleStatus.Draft || !view.Header.IsElastic)
        {
            return Result.Failure(NotElastic);
        }

        await schedules.ApproveElasticAsync(scheduleId, userId);
        return Result.Success();
    }

    /// <summary>
    /// Publishes a draft: creates the rounds the supervisor will see and locks the schedule. A strict schedule is
    /// published directly; an elastic one only after its approval.
    /// </summary>
    public async Task<Result> PublishAsync(int scheduleId, int userId)
    {
        var view = await schedules.GetViewAsync(scheduleId);
        if (view is null)
        {
            return Result.Failure(NotFound);
        }

        if (view.Header.Status == ScheduleStatus.Published)
        {
            return Result.Failure(Published);
        }

        if (view.Header.IsElastic && view.Header.ElasticApprovedAtUtc is null)
        {
            return Result.Failure(NeedsApproval);
        }

        if (DateOnly.FromDateTime(view.Header.WeekStartDate) < CurrentWeek())
        {
            return Result.Failure(WeekEnded);
        }

        return await schedules.PublishAsync(scheduleId, userId) ? Result.Success() : Result.Failure(NeedsApproval);
    }

    /// <summary>Publishes every strict draft of the week. Elastic drafts are left for individual review.</summary>
    public async Task<int> PublishAllStrictAsync(DateOnly weekStart, int userId)
    {
        var published = 0;
        foreach (var row in await GetWeekAsync(weekStart))
        {
            if (row.ScheduleId is int id && row.Status == ScheduleStatus.Draft && row.IsElastic == false
                && (await PublishAsync(id, userId)).IsSuccess)
            {
                published++;
            }
        }

        return published;
    }

    // Rows with a positive probability or selected by the draw; the rest are zero and are not stored.
    private static List<DraftCoverage> Coverage(
        IReadOnlyList<SchedulableClient> clients, int slotCount, CoverageSolution solution, WeeklySchedule drawn)
    {
        var rows = new List<DraftCoverage>();
        for (var i = 0; i < clients.Count; i++)
        {
            for (var j = 0; j < slotCount; j++)
            {
                var probability = Math.Clamp(solution.Coverage[i, j], 0.0, 1.0);
                var selected = drawn.IsScheduled(i, j);
                if (probability > 1e-6 || selected)
                {
                    rows.Add(new DraftCoverage(j, clients[i].Id, Math.Round(probability, 6), selected));
                }
            }
        }

        return rows;
    }

    // Explains the deficit so the administrator knows what to correct: a client with more rounds than service shifts
    // (at most one round per shift) or slots without enough capacity.
    private static string Diagnose(IReadOnlyList<SchedulableClient> clients, CoverageSolution solution, DateOnly weekStart, int serviceShifts)
    {
        var culture = CultureInfo.GetCultureInfo("es-EC");
        string Rounds(double value) => $"{value.ToString("0.##", culture)} {(Math.Abs(value - 1) < 1e-9 ? "ronda" : "rondas")}";

        var withDeficit = clients
            .Select((c, i) => (Client: c, Deficit: solution.Deficit[i]))
            .Where(c => c.Deficit > 0)
            .Select(c => $"{c.Client.Code} {c.Client.Name}: {Rounds(c.Deficit)} sin programar (" + (c.Client.ContractedRoundsPerWeek > serviceShifts
                ? $"tiene {c.Client.ContractedRoundsPerWeek} contratadas y el supervisor solo tiene {serviceShifts} turnos de servicio esta semana; como máximo una ronda por turno)"
                : "falta capacidad en las franjas de sus turnos)"));
        var saturated = solution.SaturatedShifts
            .Select(shift => weekStart.AddDays(shift).ToString("dddd d 'de' MMMM", culture));

        return $"Déficit mínimo: {Rounds(solution.TotalDeficit)}. "
            + $"{string.Join(". ", withDeficit)}. "
            + $"Turnos saturados: {(solution.SaturatedShifts.Count == 0 ? "ninguno" : string.Join(", ", saturated))}.";
    }
}
