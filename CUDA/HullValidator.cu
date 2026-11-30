#include "HullValidator.cuh"
#include "ConvexHull.cuh"

#include <iostream>
#include <algorithm>
#include <random>
#include <vector>

static bool PointsEqual(const Point& A, const Point& B)
{
    return A.X == B.X && A.Y == B.Y;
}

static bool ComparePoints(const Point& A, const Point& B)
{
    if (A.X == B.X)
        return A.Y < B.Y;

    return A.X < B.X;
}

static std::vector<Point> ReferenceHull(std::vector<Point> points)
{
    // Remove duplicate points from the sorted input.
    points.erase(
        std::unique(points.begin(), points.end(), PointsEqual),
        points.end()
    );

    if (points.size() <= 2)
        return points;

    std::vector<Point> lower;
    std::vector<Point> upper;

    // Construct lower boundary.
    for (const Point& p : points)
    {
        while (lower.size() >= 2 &&
               Cross(lower[lower.size() - 2],
                     lower.back(), p) <= 0)
        {
            lower.pop_back();
        }

        lower.push_back(p);
    }

    // Construct upper boundary.
    for (auto it = points.rbegin(); it != points.rend(); ++it)
    {
        while (upper.size() >= 2 &&
               Cross(upper[upper.size() - 2],
                     upper.back(), *it) <= 0)
        {
            upper.pop_back();
        }

        upper.push_back(*it);
    }

    // Remove the shared endpoints before combining.
    lower.pop_back();
    upper.pop_back();

    lower.insert(lower.end(), upper.begin(), upper.end());

    return lower;
}

static bool Validate(std::vector<Point> points)
{
    std::sort(points.begin(), points.end(), ComparePoints);

    std::vector<Point> expected = ReferenceHull(points);
    std::vector<Point> actual = ComputeConvexHull(points);

    bool passed =
        expected.size() == actual.size() &&
        std::equal(
            expected.begin(),
            expected.end(),
            actual.begin(),
            PointsEqual
        );

    if (!passed)
    {
        std::cerr << "\nVALIDATION FAILED\n";
        std::cerr << "Input size: " << points.size() << '\n';

        std::cerr << "Expected vertices: "
                  << expected.size() << '\n';

        std::cerr << "Actual vertices: "
                  << actual.size() << '\n';

        std::cerr << "\nExpected hull:\n";

        for (const Point& p : expected)
            std::cerr << "(" << p.X << ", " << p.Y << ") ";

        std::cerr << "\nActual hull:\n";

        for (const Point& p : actual)
            std::cerr << "(" << p.X << ", " << p.Y << ") ";

        std::cerr << '\n';

        return false;
    }

    return true;
}

bool RunHullValidator()
{
    std::cout << "CUDA validator started\n";

    int testsPassed = 0;

    // Deterministic edge cases.
    std::vector<std::vector<Point>> edgeCases = {
        {},
        {{0, 0}},
        {{0, 0}, {1, 1}},
        {{0, 0}, {0, 0}},
        {{0, 0}, {1, 1}, {2, 2}},
        {{0, 0}, {1, 2}, {2, 0}},
        {{0, 0}, {1, 0}, {2, 0}, {3, 0}},
        {{0, 0}, {0, 1}, {0, 2}, {0, 3}},
        {{0, 0}, {0, 0}, {0, 0}, {0, 0}},
        {{0, 0}, {0, 2}, {2, 0}, {2, 2}, {1, 1}},
        {{0, 0}, {1, 1}, {1, 2}, {2, 0},
         {3, 0}, {4, 1}, {4, 2}, {5, 0}}
    };

    for (const auto& points : edgeCases)
    {
        if (!Validate(points))
            return false;

        testsPassed++;
    }

    std::cout << "Edge cases passed\n";

    // Fixed seed for reproducible tests.
    std::mt19937 random(4470);

    std::uniform_int_distribution<int> coordinate(
        -10000, 10000
    );

    std::uniform_int_distribution<int> smallCoordinate(
        -5, 5
    );

    // Randomized tests.
    constexpr int MAX_POINTS = 128;
    constexpr int TRIALS_PER_SIZE = 10;

    for (int n = 1; n <= MAX_POINTS; n++)
    {
        for (int trial = 0; trial < TRIALS_PER_SIZE; trial++)
        {
            std::vector<Point> points;
            points.reserve(n);

            for (int i = 0; i < n; i++)
            {
                // Alternate between widely distributed
                // points and duplicate-heavy point sets.
                if (trial % 2 == 0)
                {
                    points.push_back({
                        static_cast<double>(coordinate(random)),
                        static_cast<double>(coordinate(random))
                    });
                }
                else
                {
                    points.push_back({
                        static_cast<double>(smallCoordinate(random)),
                        static_cast<double>(smallCoordinate(random))
                    });
                }
            }

            if (!Validate(points))
                return false;

            testsPassed++;
        }
    }

    std::cout << "Randomized tests passed\n";

    // Larger tests, including CUDA block boundaries.
    constexpr int POINTS_PER_BLOCK = POINTS_PER_HULL * THREADS_PER_BLOCK;

    const int sizes[] = {
        POINTS_PER_BLOCK - 1,
        POINTS_PER_BLOCK,
        POINTS_PER_BLOCK + 1,
        POINTS_PER_BLOCK * 2,
        POINTS_PER_BLOCK * 2 + 1,
        10000, 100000, 1000000
    };

    for (int n : sizes)
    {
        std::vector<Point> points;
        points.reserve(n);

        for (int i = 0; i < n; i++)
        {
            points.push_back({
                static_cast<double>(coordinate(random)),
                static_cast<double>(coordinate(random))
            });
        }

        if (!Validate(points))
            return false;

        testsPassed++;

        std::cout << "Large test passed: "
                  << n << " points\n";
    }

    // Worst-case hull size: every point is on the hull.
    std::vector<Point> parabola;

    for (int i = 0; i < 4096; i++)
    {
        double x = static_cast<double>(i);
        parabola.push_back({x, x * x});
    }

    if (!Validate(parabola))
        return false;

    testsPassed++;

    std::cout << "Worst-case hull test passed\n";

    std::cout << "\nALL TESTS PASSED: "
              << testsPassed << '\n';

    return true;
}