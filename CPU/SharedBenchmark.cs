using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

class SharedBenchmark
{
    private const int TRIALS = 10;

    private static List<Point> LoadDataset(int n)
    {
        string path = $"Datasets/points_{n}.bin";

        using var reader = new BinaryReader(File.OpenRead(path));

        int count = reader.ReadInt32();

        if (count != n || reader.BaseStream.Length != 4L + 16L * count)
            throw new InvalidDataException($"Invalid dataset: {path}");

        var points = new List<Point>(count);

        for (int i = 0; i < count; i++)
        {
            points.Add(new Point(
                reader.ReadDouble(),
                reader.ReadDouble()
            ));
        }

        return points;
    }

    private static bool IsOnSegment(Point p, Point a, Point b)
    {
        double cross =
            (b.X - a.X) * (p.Y - a.Y) -
            (b.Y - a.Y) * (p.X - a.X);

        if (cross != 0)
            return false;

        return p.X >= Math.Min(a.X, b.X) &&
            p.X <= Math.Max(a.X, b.X) &&
            p.Y >= Math.Min(a.Y, b.Y) &&
            p.Y <= Math.Max(a.Y, b.Y);
    }

    private static bool SameHull(
        List<Point> expected,
        List<Point> actual)
    {
        var expectedVertices = expected
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        var actualVertices = actual
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        // Reject duplicate vertices.
        if (actualVertices.Count != actual.Count)
            return false;

        // Every essential vertex must be present.
        if (!expectedVertices.IsSubsetOf(actualVertices))
            return false;

        // Additional vertices must lie on the expected boundary.
        foreach (Point p in actual)
        {
            if (expectedVertices.Contains((p.X, p.Y)))
                continue;

            bool onBoundary = false;

            for (int i = 0; i < expected.Count; i++)
            {
                Point a = expected[i];
                Point b = expected[(i + 1) % expected.Count];

                if (IsOnSegment(p, a, b))
                {
                    onBoundary = true;
                    break;
                }
            }

            if (!onBoundary)
                return false;
        }

        return true;
    }

    public static void Run()
    {
        int[] sizes =
        {
            1000,
            10000,
            100000,
            1000000,
            10000000
        };

        var original = new ConvexHullSolver();
        var cross = new ConvexHullCrossSolver();

        int threads = Environment.ProcessorCount;

        var implementations =
            new (string Name, Func<List<Point>, List<Point>> Solve)[]
        {
            ("SlopeSequential", p => original.Solve(p)),
            ("SlopeParallel", p => original.SolveParallel(p, threads)),
            ("CrossSequential", p => cross.Solve(p)),
            ("CrossParallel", p => cross.SolveParallel(p, threads))
        };

        Directory.CreateDirectory("Results/CPU");

        using var csv = new StreamWriter(
            "Results/CPU/shared_benchmark_results.csv"
        );

        using var hullCsv = new StreamWriter(
            "Results/CPU/shared_hull_vertices.csv"
        );

        csv.WriteLine(
            "Points,Implementation,Trials,HullVertices,AverageMs,MinMs,MaxMs"
        );

        hullCsv.WriteLine("Points,X,Y");

        Console.WriteLine("CPU shared benchmark started");
        Console.WriteLine($"Logical processors: {threads}");
        Console.WriteLine($"Trials: {TRIALS}");

        foreach (int n in sizes)
        {
            Console.WriteLine($"\nPoints: {n:N0}");

            // Loading occurs outside the timed region.
            List<Point> points = LoadDataset(n);

            // Establish expected hull using our validated solver.
            List<Point> expected = cross.Solve(points);

            // Save the hull vertices for comparison against CUDA.
            foreach (Point p in expected
                .OrderBy(p => p.X)
                .ThenBy(p => p.Y))
            {
                hullCsv.WriteLine(
                    FormattableString.Invariant($"{n},{p.X:R},{p.Y:R}")
                );
            }

            hullCsv.Flush();

            foreach (var implementation in implementations)
            {
                Console.WriteLine($"\n{implementation.Name}");

                // Untimed warm-up and correctness check.
                List<Point> warmup = implementation.Solve(points);

                if (!SameHull(expected, warmup))
                {
                    var expectedSet = expected
                        .Select(p => (p.X, p.Y))
                        .ToHashSet();

                    var actualSet = warmup
                        .Select(p => (p.X, p.Y))
                        .ToHashSet();

                    Console.WriteLine("\nMissing vertices:");

                    foreach (var p in expectedSet.Except(actualSet))
                    {
                        Console.WriteLine($"({p.X}, {p.Y})");
                    }

                    Console.WriteLine("\nExtra vertices:");

                    foreach (var p in actualSet.Except(expectedSet))
                    {
                        Console.WriteLine($"({p.X}, {p.Y})");
                    }

                    Console.WriteLine(
                        $"Duplicate vertices: {warmup.Count - actualSet.Count}"
                    );
                    throw new InvalidOperationException(
                        $"Hull mismatch: {implementation.Name}, N={n}. " +
                        $"Expected {expected.Count}, got {warmup.Count}."
                    );
                }

                double total = 0;
                double minimum = double.MaxValue;
                double maximum = 0;

                for (int trial = 0; trial < TRIALS; trial++)
                {
                    Stopwatch timer = Stopwatch.StartNew();

                    List<Point> hull = implementation.Solve(points);

                    timer.Stop();

                    double elapsed = timer.Elapsed.TotalMilliseconds;

                    // Validation is excluded from execution time.
                    if (!SameHull(expected, hull))
                    {
                        throw new InvalidOperationException(
                            $"Validation failed: {implementation.Name}"
                        );
                    }

                    total += elapsed;
                    minimum = Math.Min(minimum, elapsed);
                    maximum = Math.Max(maximum, elapsed);
                }

                double average = total / TRIALS;

                Console.WriteLine($"Hull vertices: {expected.Count}");
                Console.WriteLine($"Average: {average:F6} ms");
                Console.WriteLine($"Minimum: {minimum:F6} ms");
                Console.WriteLine($"Maximum: {maximum:F6} ms");

                csv.WriteLine(FormattableString.Invariant(
                    $"{n},{implementation.Name},{TRIALS},{expected.Count},{average:F6},{minimum:F6},{maximum:F6}"
                ));

                csv.Flush();
            }
        }

        Console.WriteLine("\nCPU shared benchmark complete");
    }
}