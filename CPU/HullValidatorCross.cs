using System;
using System.Collections.Generic;
using System.Linq;

class HullValidatorCross
{
    private static bool SamePoint(Point a, Point b)
    {
        return a.X == b.X && a.Y == b.Y;
    }

    // Independent orientation calculation using decimal arithmetic.
    private static decimal ReferenceCross(Point a, Point b, Point c)
    {
        return ((decimal)b.X - (decimal)a.X)
             * ((decimal)c.Y - (decimal)a.Y)
             - ((decimal)b.Y - (decimal)a.Y)
             * ((decimal)c.X - (decimal)a.X);
    }

    private static List<Point> ReferenceHull(List<Point> points)
    {
        // Remove duplicates from sorted input.
        points = points
            .DistinctBy(p => (p.X, p.Y))
            .ToList();

        if (points.Count <= 2)
            return points;

        var lower = new List<Point>();
        var upper = new List<Point>();

        // Lower boundary.
        foreach (Point p in points)
        {
            while (lower.Count >= 2 &&
                   ReferenceCross(lower[^2], lower[^1], p) <= 0)
            {
                lower.RemoveAt(lower.Count - 1);
            }

            lower.Add(p);
        }

        // Upper boundary.
        for (int i = points.Count - 1; i >= 0; i--)
        {
            Point p = points[i];

            while (upper.Count >= 2 &&
                   ReferenceCross(upper[^2], upper[^1], p) <= 0)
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

    private static bool CompareHulls(
        List<Point> expected,
        List<Point> actual)
    {
        if (expected.Count != actual.Count)
            return false;

        for (int i = 0; i < expected.Count; i++)
        {
            if (!SamePoint(expected[i], actual[i]))
                return false;
        }

        return true;
    }

    private static bool Validate(List<Point> points)
    {
        points = points
            .OrderBy(p => p.X)
            .ThenBy(p => p.Y)
            .ToList();

        var solver = new ConvexHullCrossSolver();

        List<Point> expected = ReferenceHull(points);
        List<Point> sequential = solver.Solve(points);
        List<Point> parallel = solver.SolveParallel(points);

        bool sequentialPassed =
            CompareHulls(expected, sequential);

        bool parallelPassed =
            CompareHulls(expected, parallel);

        if (!sequentialPassed || !parallelPassed)
        {
            Console.WriteLine("\nVALIDATION FAILED");
            Console.WriteLine($"Input size: {points.Count}");
            Console.WriteLine($"Expected vertices: {expected.Count}");
            Console.WriteLine($"Sequential vertices: {sequential.Count}");
            Console.WriteLine($"Parallel vertices: {parallel.Count}");
            Console.WriteLine($"Sequential passed: {sequentialPassed}");
            Console.WriteLine($"Parallel passed: {parallelPassed}");

            return false;
        }

        return true;
    }

    private static List<Point> GeneratePoints(
        Random random, int count, int range)
    {
        var points = new List<Point>(count);

        for (int i = 0; i < count; i++)
        {
            points.Add(new Point(
                random.Next(-range, range + 1),
                random.Next(-range, range + 1)
            ));
        }

        return points;
    }

    public static bool Run()
    {
        Console.WriteLine("CPU cross-product validator started");

        int testsPassed = 0;

        var edgeCases = new List<Point>[]
        {
            new() { },
            new() { new(0, 0) },
            new() { new(0, 0), new(1, 1) },
            new() { new(0, 0), new(0, 0) },
            new() { new(0, 0), new(1, 1), new(2, 2) },
            new() { new(0, 0), new(1, 2), new(2, 0) },
            new() { new(0, 0), new(1, 0), new(2, 0), new(3, 0) },
            new() { new(0, 0), new(0, 1), new(0, 2), new(0, 3) },
            new() { new(0, 0), new(0, 0), new(0, 0), new(0, 0) },
            new() { new(0, 0), new(0, 2), new(2, 0),
                    new(2, 2), new(1, 1) },
            new() { new(0, 0), new(1, 1), new(1, 2),
                    new(2, 0), new(3, 0), new(4, 1),
                    new(4, 2), new(5, 0) }
        };

        foreach (var points in edgeCases)
        {
            if (!Validate(points))
                return false;

            testsPassed++;
        }

        Console.WriteLine("Edge cases passed");

        var random = new Random(4470);

        // Randomized tests.
        for (int n = 1; n <= 128; n++)
        {
            for (int trial = 0; trial < 10; trial++)
            {
                int range = trial % 2 == 0 ? 10000 : 5;

                var points = GeneratePoints(random, n, range);

                if (!Validate(points))
                    return false;

                testsPassed++;
            }
        }

        Console.WriteLine("Randomized tests passed");

        // Larger input sizes.
        int[] sizes =
        {
            4095, 4096, 4097,
            8192, 8193,
            10000, 100000, 1000000
        };

        foreach (int n in sizes)
        {
            var points = GeneratePoints(random, n, 10000);

            if (!Validate(points))
                return false;

            testsPassed++;

            Console.WriteLine($"Large test passed: {n} points");
        }

        // Worst-case hull: every point is a hull vertex.
        var parabola = new List<Point>();

        for (int i = 0; i < 4096; i++)
        {
            double x = i;
            parabola.Add(new Point(x, x * x));
        }

        if (!Validate(parabola))
            return false;

        testsPassed++;

        Console.WriteLine("Worst-case hull test passed");

        Console.WriteLine($"\nALL TESTS PASSED: {testsPassed}");
        Console.WriteLine($"Sequential: {testsPassed}/{testsPassed}");
        Console.WriteLine($"Parallel: {testsPassed}/{testsPassed}");

        return true;
    }
}