using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

class ScalingBenchmark
{
    private const int TRIALS = 10;
    private const int STRONG_POINTS = 1000000;
    private const int WEAK_POINTS_PER_THREAD = 100000;

    private static readonly int[] THREAD_COUNTS =
    {
        1, 2, 4, 8, 16
    };

    private static List<Point> GeneratePoints(int n)
    {
        Random random = new Random(4470);

        var points = new List<Point>(n);

        for (int i = 0; i < n; i++)
        {
            points.Add(new Point(
                random.Next(-1000000, 1000001),
                random.Next(-1000000, 1000001)
            ));
        }

        points.Sort((a, b) =>
        {
            int comparison = a.X.CompareTo(b.X);

            return comparison != 0
                ? comparison
                : a.Y.CompareTo(b.Y);
        });

        return points;
    }

    private static bool SameHull(
        List<Point> expected,
        List<Point> actual)
    {
        if (expected.Count != actual.Count)
            return false;

        var expectedSet = expected
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        var actualSet = actual
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        return actualSet.Count == actual.Count &&
               expectedSet.SetEquals(actualSet);
    }

    private static double Measure(
        ConvexHullCrossSolver solver,
        List<Point> points,
        List<Point> expected,
        int threads)
    {
        // Untimed warm-up.
        for (int i = 0; i < 10; i++)
        {
            var warmup = solver.SolveParallel(points, threads);

            if (!SameHull(expected, warmup))
                throw new InvalidOperationException(
                    "Warm-up validation failed"
                );
        }

        double total = 0;

        for (int trial = 0; trial < TRIALS; trial++)
        {
            Stopwatch timer = Stopwatch.StartNew();

            var hull = solver.SolveParallel(points, threads);

            timer.Stop();

            if (!SameHull(expected, hull))
                throw new InvalidOperationException(
                    "Hull validation failed"
                );

            total += timer.Elapsed.TotalMilliseconds;
        }

        return total / TRIALS;
    }

    public static void RunStrong()
    {
        Console.WriteLine("Strong scaling benchmark started");

        Directory.CreateDirectory("Results/CPU");

        var solver = new ConvexHullCrossSolver();

        // Same input for every thread count.
        var points = SharedBenchmark.LoadDataset(STRONG_POINTS);
        var expected = solver.Solve(points);

        using var csv = new StreamWriter(
            "Results/CPU/strong_scaling.csv"
        );

        csv.WriteLine(
            "Threads,Points,Trials,AverageMs,Speedup,EfficiencyPercent"
        );

        double baseline = 0;

        foreach (int threads in THREAD_COUNTS)
        {
            double average = Measure(
                solver, points, expected, threads
            );

            if (threads == 1)
                baseline = average;

            double speedup = baseline / average;
            double efficiency = speedup / threads * 100;

            Console.WriteLine($"\nThreads: {threads}");
            Console.WriteLine($"Points: {points.Count:N0}");
            Console.WriteLine($"Average: {average:F6} ms");
            Console.WriteLine($"Speedup: {speedup:F4}x");
            Console.WriteLine($"Efficiency: {efficiency:F2}%");

            csv.WriteLine(FormattableString.Invariant(
                $"{threads},{points.Count},{TRIALS},{average:F6},{speedup:F6},{efficiency:F6}"
            ));

            csv.Flush();
        }

        Console.WriteLine("\nStrong scaling benchmark complete");
    }

    public static void RunWeak()
    {
        Console.WriteLine("Weak scaling benchmark started");

        Directory.CreateDirectory("Results/CPU");

        var solver = new ConvexHullCrossSolver();

        using var csv = new StreamWriter(
            "Results/CPU/weak_scaling.csv"
        );

        csv.WriteLine(
            "Threads,Points,PointsPerThread,Trials,AverageMs,EfficiencyPercent"
        );

        double baseline = 0;

        foreach (int threads in THREAD_COUNTS)
        {
            int n = WEAK_POINTS_PER_THREAD * threads;

            // Generation and sorting are excluded from timing.
            var points = GeneratePoints(n);
            var expected = solver.Solve(points);

            double average = Measure(
                solver, points, expected, threads
            );

            if (threads == 1)
                baseline = average;

            double efficiency = baseline / average * 100;

            Console.WriteLine($"\nThreads: {threads}");
            Console.WriteLine($"Points: {n:N0}");
            Console.WriteLine(
                $"Points per thread: {WEAK_POINTS_PER_THREAD:N0}"
            );
            Console.WriteLine($"Average: {average:F6} ms");
            Console.WriteLine($"Efficiency: {efficiency:F2}%");

            csv.WriteLine(FormattableString.Invariant(
                $"{threads},{n},{WEAK_POINTS_PER_THREAD},{TRIALS},{average:F6},{efficiency:F6}"
            ));

            csv.Flush();
        }

        Console.WriteLine("\nWeak scaling benchmark complete");
    }
}