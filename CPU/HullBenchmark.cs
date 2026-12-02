
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

class HullBenchmark
{
    static readonly int[] NUM_TASKS = { 1, 2, 4, 8, 16, 32 };
    static readonly int[] NUM_POINTS = { 1000, 10000, 100000, 500000, 1000000 };

    const int NUM_TRIALS = 10;
    const int SEED = 1111;
    const int MAX_COORDINATE = 10000000;

    // Stores one measured trial, including garbage collection activity.
    record TrialResult(
        double TimeMs,
        int Gen0,
        int Gen1,
        int Gen2
    );

    public static void Run()
    {
        var solver = new ConvexHullSolver();
        var stopwatch = new Stopwatch();

        var csvLines = new List<string>
        {
            "Points,Tasks,Trial,TimeMs,Gen0,Gen1,Gen2"
        };

        Console.WriteLine($"Logical processors: {Environment.ProcessorCount}");
        Console.WriteLine($"Trials per configuration: {NUM_TRIALS}");
        Console.WriteLine();

        foreach (int numPoints in NUM_POINTS)
        {
            // Generate and sort once, outside the timed sections.
            List<Point> points = PointGenerator.Generate(
                numPoints,
                maxCoordinate: MAX_COORDINATE,
                seed: SEED
            )
            .OrderBy(p => p.X)
            .ThenBy(p => p.Y)
            .ToList();

            // -1 represents sequential execution.
            int[] configurations = new[] { -1 }.Concat(NUM_TASKS).ToArray();

            var results = new Dictionary<int, List<TrialResult>>();

            foreach (int config in configurations)
            {
                results[config] = new List<TrialResult>(NUM_TRIALS);
            }

            // Warm up each solver configuration.
            solver.Solve(points);

            foreach (int tasks in NUM_TASKS)
            {
                solver.SolveParallel(points, tasks);
            }

            Console.WriteLine($"Points: {numPoints}");

            // Rotate configuration order between trials.
            for (int trial = 0; trial < NUM_TRIALS; trial++)
            {
                for (int i = 0; i < configurations.Length; i++)
                {
                    int config = configurations[
                        (i + trial) % configurations.Length
                    ];

                    // Capture process-wide GC collection counts before the run.
                    int gen0Before = GC.CollectionCount(0);
                    int gen1Before = GC.CollectionCount(1);
                    int gen2Before = GC.CollectionCount(2);

                    stopwatch.Restart();

                    if (config == -1)
                    {
                        solver.Solve(points);
                    }
                    else
                    {
                        solver.SolveParallel(points, config);
                    }

                    stopwatch.Stop();

                    double elapsedMs = stopwatch.Elapsed.TotalMilliseconds;

                    // Capture counts immediately after the timed section.
                    int gen0 = GC.CollectionCount(0) - gen0Before;
                    int gen1 = GC.CollectionCount(1) - gen1Before;
                    int gen2 = GC.CollectionCount(2) - gen2Before;

                    var result = new TrialResult(
                        elapsedMs, gen0, gen1, gen2
                    );

                    results[config].Add(result);

                    csvLines.Add(
                        $"{numPoints},{config},{trial + 1}," +
                        $"{elapsedMs:F6},{gen0},{gen1},{gen2}"
                    );
                }
            }

            double sequentialAverage = results[-1]
                .Average(r => r.TimeMs);

            double sequentialMedian = Median(
                results[-1].Select(r => r.TimeMs)
            );

            foreach (int config in configurations)
            {
                List<TrialResult> trials = results[config];

                double average = trials.Average(r => r.TimeMs);
                double median = Median(trials.Select(r => r.TimeMs));
                double fastest = trials.Min(r => r.TimeMs);
                double slowest = trials.Max(r => r.TimeMs);

                int totalGen0 = trials.Sum(r => r.Gen0);
                int totalGen1 = trials.Sum(r => r.Gen1);
                int totalGen2 = trials.Sum(r => r.Gen2);

                if (config == -1)
                {
                    Console.WriteLine(
                        $"  Sequential: " +
                        $"Avg={average:F3} ms, " +
                        $"Median={median:F3} ms, " +
                        $"Range={fastest:F3}-{slowest:F3} ms"
                    );
                }
                else
                {
                    double speedup = sequentialAverage / average;
                    double medianSpeedup = sequentialMedian / median;
                    double efficiency = speedup / config * 100.0;

                    Console.WriteLine(
                        $"  {config,2} leaf tasks: " +
                        $"Avg={average:F3} ms, " +
                        $"Median={median:F3} ms, " +
                        $"Speedup={speedup:F3}x, " +
                        $"MedianSpeedup={medianSpeedup:F3}x, " +
                        $"Efficiency={efficiency:F1}%"
                    );
                }

                Console.WriteLine(
                    $"      Range: {fastest:F3}-{slowest:F3} ms | " +
                    $"GC: Gen0={totalGen0}, " +
                    $"Gen1={totalGen1}, " +
                    $"Gen2={totalGen2}"
                );
            }

            Console.WriteLine();
        }

        string outputPath = Path.Combine(
            Directory.GetCurrentDirectory(),
            "Results/CPU/benchmark_results.csv"
        );

        File.WriteAllLines(outputPath, csvLines);

        Console.WriteLine($"Results saved to: {outputPath}");
    }

    // Works for both odd and even trial counts.
    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = values.OrderBy(v => v).ToArray();

        int middle = sorted.Length / 2;

        if (sorted.Length % 2 == 1)
        {
            return sorted[middle];
        }

        return (sorted[middle - 1] + sorted[middle]) / 2.0;
    }
}
