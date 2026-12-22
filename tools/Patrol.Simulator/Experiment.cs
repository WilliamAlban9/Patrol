using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Patrol.Scheduling;

/// <summary>The three strategies compared in the simulation.</summary>
internal enum Strategy
{
    Fixed,
    Uniform,
    Model,
}

/// <summary>How many weeks of one repetition met each hard constraint, for one strategy.</summary>
internal sealed class StrategyTally
{
    public int Weeks { get; set; }

    public int ExactRoundsWeeks { get; set; }

    public int WithinCapacityWeeks { get; set; }

    public int OnePerShiftWeeks { get; set; }

    /// <summary>Weeks in which the model (or the uniform strategy) gave an elastic schedule instead of a strict one.</summary>
    public int ElasticWeeks { get; set; }

    public int ValidWeeks { get; set; }

    /// <summary>Weeks in which the observer attacked (every week except the first one of each kind of week).</summary>
    public int AttackedWeeks { get; set; }

    /// <summary>Sum of the weekly losses caused by the observer.</summary>
    public double LossSum { get; set; }

    /// <summary>Mean weekly loss caused by the observer (the predictability measure, C5).</summary>
    public double MeanLoss => AttackedWeeks == 0 ? 0 : LossSum / AttackedWeeks;

    public void Add(CheckResult check, bool elastic)
    {
        Weeks++;
        ExactRoundsWeeks += check.ExactRounds ? 1 : 0;
        WithinCapacityWeeks += check.WithinCapacity ? 1 : 0;
        OnePerShiftWeeks += check.OnePerShift ? 1 : 0;
        ElasticWeeks += elastic ? 1 : 0;
        ValidWeeks += check.IsValid ? 1 : 0;
    }
}

/// <summary>Result of one repetition: one synthetic portfolio simulated for a whole year with every strategy.</summary>
internal sealed record RepetitionResult(int Repetition, int Seed, IReadOnlyDictionary<Strategy, StrategyTally> Tallies);

/// <summary>
/// Operational experiment: for each repetition a new synthetic portfolio is generated with its own seed and simulated
/// for 52 weeks with the three strategies. The strategies are paired: they use the same portfolio, the same weeks and
/// the same sampling seeds. Each week the schedule of every strategy is checked against C1 and C2, and an observer
/// that learns from the previous weeks attacks it (C5).
/// </summary>
internal static class Experiment
{
    public const int WeeksPerYear = 52;

    public static IReadOnlyList<RepetitionResult> Run(int clientCount, int repetitions, string outputDirectory)
    {
        Console.WriteLine($"=== Operational experiment · {clientCount} clients · {repetitions} repetitions × {WeeksPerYear} weeks ===");
        var watch = Stopwatch.StartNew();
        var results = new ConcurrentBag<RepetitionResult>();

        // Repetitions are independent and seeded, so they can run in parallel without changing the results.
        Parallel.For(0, repetitions, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, r =>
        {
            var result = RunRepetition(clientCount, r + 1);
            results.Add(result);
            Console.WriteLine($"  repetition {result.Repetition,2} done ({watch.Elapsed.TotalSeconds:F0} s)");
        });

        var ordered = results.OrderBy(r => r.Repetition).ToList();
        Console.WriteLine($"Finished in {watch.Elapsed.TotalSeconds:F0} s");
        Print(ordered);
        Write(clientCount, ordered, outputDirectory);
        return ordered;
    }

    /// <summary>One repetition. The seed of the portfolio is the repetition number (1 to 30).</summary>
    public static RepetitionResult RunRepetition(int clientCount, int repetition)
    {
        var seed = repetition;
        var scenario = ScenarioGenerator.Create(clientCount, seed);
        var hourOf = FixedSchedule.AssignHours(scenario);
        var tallies = Enum.GetValues<Strategy>().ToDictionary(s => s, _ => new StrategyTally());

        // With the 24 × 24 rotation there are only two kinds of week (service shifts starting on Monday or on
        // Tuesday), so the program of each kind is solved once per strategy and reused.
        var solved = new Dictionary<(Strategy, string), (SchedulingProblem Problem, CoverageSolution Solution)>();
        var observers = Enum.GetValues<Strategy>().ToDictionary(s => s, _ => new Observer(scenario));

        for (var week = 0; week < WeeksPerYear; week++)
        {
            var slots = scenario.BuildWeek(week);
            var kind = string.Join(',', slots.Select(s => s.ShiftIndex).Distinct());
            var sampleSeed = seed * 1000 + week;

            var fixedSchedule = FixedSchedule.Build(scenario, slots, hourOf);
            tallies[Strategy.Fixed].Add(ScheduleChecks.Check(scenario, slots, fixedSchedule), elastic: false);
            observers[Strategy.Fixed].Week(kind, slots, fixedSchedule, tallies[Strategy.Fixed]);

            foreach (var strategy in new[] { Strategy.Uniform, Strategy.Model })
            {
                if (!solved.TryGetValue((strategy, kind), out var entry))
                {
                    var problem = scenario.CreateProblem(slots, uniform: strategy == Strategy.Uniform);
                    entry = (problem, LexicographicSolver.Solve(problem));
                    solved[(strategy, kind)] = entry;
                }

                if (!entry.Solution.IsFeasible)
                {
                    tallies[strategy].Add(new CheckResult(false, false, false), elastic: true);
                    continue;
                }

                var schedule = ScheduleSampler.Sample(entry.Problem, entry.Solution, sampleSeed);
                tallies[strategy].Add(ScheduleChecks.Check(scenario, slots, schedule), elastic: !entry.Solution.IsStrict);
                observers[strategy].Week(kind, slots, schedule, tallies[strategy]);
            }
        }

        return new RepetitionResult(repetition, seed, tallies);
    }

    private static void Print(IReadOnlyList<RepetitionResult> results)
    {
        Console.WriteLine();
        Console.WriteLine("Strategy   Weeks   C1 exact rounds   C2 capacity   C2 one per shift   Elastic   Valid");
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var t = results.Select(r => r.Tallies[strategy]).ToList();
            Console.WriteLine(
                $"{strategy,-9}{t.Sum(x => x.Weeks),7}{t.Sum(x => x.ExactRoundsWeeks),18}{t.Sum(x => x.WithinCapacityWeeks),14}"
                + $"{t.Sum(x => x.OnePerShiftWeeks),19}{t.Sum(x => x.ElasticWeeks),10}{t.Sum(x => x.ValidWeeks),8}");
        }

        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var t = results.Select(r => r.Tallies[strategy]).ToList();
            var meets = t.All(x => x.ValidWeeks == x.Weeks);
            Console.WriteLine($"C1 and C2 · {strategy}: {(meets ? "MET" : "NOT MET")} (every week of every repetition)");
        }

        Console.WriteLine();
        Console.WriteLine("C5 · mean weekly loss caused by the observer (one value per repetition)");
        Console.WriteLine("Strategy   N    Mean      SD        95 % CI");
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var d = Statistics.Describe(results.Select(r => r.Tallies[strategy].MeanLoss).ToList());
            Console.WriteLine($"{strategy,-9}{d.N,3}{d.Mean,9:F4}{d.StandardDeviation,10:F4}   [{d.Lower:F4}, {d.Upper:F4}]");
        }

        Console.WriteLine();
        Console.WriteLine("Paired difference (Model − reference)   Mean      SD        95 % CI               d_z");
        var met = true;
        foreach (var reference in new[] { Strategy.Fixed, Strategy.Uniform })
        {
            var d = PairedDifference(results, reference);
            met &= d.Upper < 0;
            Console.WriteLine(
                $"Model − {reference,-31}{d.Mean,8:F4}{d.StandardDeviation,10:F4}   [{d.Lower:F4}, {d.Upper:F4}]{Statistics.CohenDz(d),9:F2}");
        }

        Console.WriteLine($"C5 · Model: {(met ? "MET" : "NOT MET")} (upper limit of both intervals below 0)");
        Console.WriteLine();
    }

    private static Statistics.Summary PairedDifference(IReadOnlyList<RepetitionResult> results, Strategy reference) =>
        Statistics.Describe(results
            .Select(r => r.Tallies[Strategy.Model].MeanLoss - r.Tallies[reference].MeanLoss)
            .ToList());

    private static void Write(int clientCount, IReadOnlyList<RepetitionResult> results, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var path = Path.Combine(outputDirectory, $"c1_c2_{clientCount}_clients.csv");
        var lines = new List<string>
        {
            "repetition,seed,strategy,weeks,c1_exact_rounds_weeks,c2_capacity_weeks,c2_one_per_shift_weeks,elastic_weeks,valid_weeks",
        };
        foreach (var result in results)
        {
            foreach (var (strategy, t) in result.Tallies.OrderBy(p => p.Key))
            {
                lines.Add(string.Join(',', new object[]
                {
                    result.Repetition, result.Seed, strategy, t.Weeks, t.ExactRoundsWeeks, t.WithinCapacityWeeks,
                    t.OnePerShiftWeeks, t.ElasticWeeks, t.ValidWeeks,
                }.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture))));
            }
        }

        File.WriteAllLines(path, lines);
        Console.WriteLine($"Results written to {Path.GetFullPath(path)}");

        // C5: one row per repetition and strategy, and a summary with the paired comparisons.
        var lossPath = Path.Combine(outputDirectory, $"c5_{clientCount}_clients.csv");
        var lossLines = new List<string> { "repetition,seed,strategy,attacked_weeks,mean_weekly_loss" };
        foreach (var result in results)
        {
            foreach (var (strategy, t) in result.Tallies.OrderBy(p => p.Key))
            {
                lossLines.Add(string.Join(',', result.Repetition, result.Seed, strategy, t.AttackedWeeks,
                    t.MeanLoss.ToString("R", CultureInfo.InvariantCulture)));
            }
        }

        File.WriteAllLines(lossPath, lossLines);

        var summaryPath = Path.Combine(outputDirectory, $"c5_summary_{clientCount}_clients.csv");
        var summary = new List<string> { "measure,n,mean,sd,ci95_lower,ci95_upper,d_z" };
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var d = Statistics.Describe(results.Select(r => r.Tallies[strategy].MeanLoss).ToList());
            summary.Add(Row($"loss_{strategy}", d, null));
        }

        foreach (var reference in new[] { Strategy.Fixed, Strategy.Uniform })
        {
            var d = PairedDifference(results, reference);
            summary.Add(Row($"difference_Model_minus_{reference}", d, Statistics.CohenDz(d)));
        }

        File.WriteAllLines(summaryPath, summary);
        Console.WriteLine($"Results written to {Path.GetFullPath(lossPath)}");
        Console.WriteLine($"Results written to {Path.GetFullPath(summaryPath)}");

        static string Row(string name, Statistics.Summary d, double? dz) => string.Join(',',
            name, d.N.ToString(CultureInfo.InvariantCulture),
            F(d.Mean), F(d.StandardDeviation), F(d.Lower), F(d.Upper), dz is null ? "" : F(dz.Value));

        static string F(double value) => value.ToString("F6", CultureInfo.InvariantCulture);
    }
}
