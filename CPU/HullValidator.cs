
using System;
using System.Collections.Generic;
using System.Linq;

class HullValidator
{
    static readonly int[] NUM_TASKS = { 1, 2, 4, 8, 16, 32 };

    public static void Run(
        bool testParallel = false,
        int trialsPerSize = 100,
        int maxPoints = 1000)
    {
        const int seed = 4470;

        Console.WriteLine("Validator started");
        Console.WriteLine($"Mode: {(testParallel ? "Sequential + Parallel" : "Sequential")}");
        Console.WriteLine($"Trials per size: {trialsPerSize}");
        Console.WriteLine($"Maximum points: {maxPoints}");

        Random random = new(seed);
        var solver = new ConvexHullSolver();

        int testsPassed = 0;

        for (int n = 4; n <= maxPoints; n++)
        {
            for (int trial = 0; trial < trialsPerSize; trial++)
            {
                List<Point> points = GeneratePoints(random, n);

                // Both solvers expect input sorted by X, then Y.
                points = points
                    .OrderBy(p => p.X)
                    .ThenBy(p => p.Y)
                    .ToList();

                // Independent reference: Andrew's monotone chain.
                List<Point> expected = ReferenceHull(points);

                // Validate sequential solver.
                List<Point> actual = solver.Solve(points);

                if (!SameVertices(actual, expected))
                {
                    PrintFailure(
                        "SEQUENTIAL",
                        n,
                        trial,
                        null,
                        points,
                        expected,
                        actual,
                        testsPassed
                    );
                    return;
                }

                testsPassed++;

                // Optionally validate all parallel configurations.
                if (testParallel)
                {
                    foreach (int tasks in NUM_TASKS)
                    {
                        List<Point> parallelHull =
                            solver.SolveParallel(points, tasks);

                        if (!SameVertices(parallelHull, expected))
                        {
                            PrintFailure(
                                "PARALLEL",
                                n,
                                trial,
                                tasks,
                                points,
                                expected,
                                parallelHull,
                                testsPassed
                            );
                            return;
                        }

                        testsPassed++;
                    }
                }
            }

            Console.WriteLine($"Passed: {n} points");
        }

        Console.WriteLine($"\nAll {testsPassed} solver tests passed!");
    }

    private static void PrintFailure(
        string mode,
        int numPoints,
        int trial,
        int? tasks,
        List<Point> points,
        List<Point> expected,
        List<Point> actual,
        int testsPassed)
    {
        Console.WriteLine($"\n{mode} VALIDATION FAILED!");
        Console.WriteLine($"Points: {numPoints}");
        Console.WriteLine($"Trial: {trial + 1}");

        if (tasks.HasValue)
            Console.WriteLine($"Leaf tasks: {tasks.Value}");

        Console.WriteLine($"Tests passed: {testsPassed}");
        Console.WriteLine($"Expected hull size: {expected.Count}");
        Console.WriteLine($"Actual hull size: {actual.Count}");

        Console.WriteLine("\nInput points:");
        foreach (Point p in points)
            Console.WriteLine($"({p.X}, {p.Y})");

        Console.WriteLine("\nExpected hull:");
        foreach (Point p in expected)
            Console.WriteLine($"({p.X}, {p.Y})");

        Console.WriteLine("\nActual hull:");
        foreach (Point p in actual)
            Console.WriteLine($"({p.X}, {p.Y})");
    }

    private static List<Point> GeneratePoints(Random random, int count)
    {
        var points = new List<Point>(count);
        var used = new HashSet<(int, int)>();

        while (points.Count < count)
        {
            int x = random.Next(1000);
            int y = random.Next(1000);

            if (used.Add((x, y)))
                points.Add(new Point { X = x, Y = y });
        }

        return points;
    }

    // Independent reference: Andrew's monotone chain.
    private static List<Point> ReferenceHull(List<Point> points)
    {
        var sorted = points
            .OrderBy(p => p.X)
            .ThenBy(p => p.Y)
            .ToList();

        if (sorted.Count <= 1)
            return sorted;

        var lower = new List<Point>();

        foreach (Point p in sorted)
        {
            while (lower.Count >= 2 &&
                Cross(lower[^2], lower[^1], p) <= 0)
            {
                lower.RemoveAt(lower.Count - 1);
            }

            lower.Add(p);
        }

        var upper = new List<Point>();

        for (int i = sorted.Count - 1; i >= 0; i--)
        {
            Point p = sorted[i];

            while (upper.Count >= 2 &&
                Cross(upper[^2], upper[^1], p) <= 0)
            {
                upper.RemoveAt(upper.Count - 1);
            }

            upper.Add(p);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);

        lower.AddRange(upper);

        return lower;
    }

    private static double Cross(Point a, Point b, Point c)
    {
        return (b.X - a.X) * (c.Y - a.Y)
             - (b.Y - a.Y) * (c.X - a.X);
    }

    // Compare hull vertices regardless of traversal order.
    private static bool SameVertices(
        List<Point> actual,
        List<Point> expected)
    {
        var cleanedActual = RemoveCollinear(actual);
        var cleanedExpected = RemoveCollinear(expected);

        var actualSet = cleanedActual
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        var expectedSet = cleanedExpected
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        return cleanedActual.Count == actualSet.Count &&
               expectedSet.SetEquals(actualSet);
    }

    // Remove redundant collinear vertices before comparison.
    private static List<Point> RemoveCollinear(List<Point> hull)
    {
        if (hull.Count <= 2)
            return new List<Point>(hull);

        var cleaned = new List<Point>();

        for (int i = 0; i < hull.Count; i++)
        {
            Point prev = hull[(i - 1 + hull.Count) % hull.Count];
            Point curr = hull[i];
            Point next = hull[(i + 1) % hull.Count];

            double cross = Cross(prev, curr, next);

            bool between =
                curr.X >= Math.Min(prev.X, next.X) &&
                curr.X <= Math.Max(prev.X, next.X) &&
                curr.Y >= Math.Min(prev.Y, next.Y) &&
                curr.Y <= Math.Max(prev.Y, next.Y);

            if (cross != 0 || !between)
                cleaned.Add(curr);
        }

        return cleaned;
    }
}
