#include "HullBenchmark.cuh"
#include "ConvexHull.cuh"

#include <iostream>
#include <fstream>
#include <iomanip>
#include <algorithm>
#include <chrono>
#include <random>
#include <vector>
#include <string>
#include <cstdint>
#include <sstream>
#include <stdexcept>

void RunHullBenchmark()
{
    const int SIZES[] = {
        1000,
        10000,
        100000,
        1000000,
        10000000
    };

    constexpr int TRIALS = 10;

    std::mt19937 random(4470);

    std::uniform_int_distribution<int> coordinate(
        -1000000, 1000000
    );

    std::ofstream csv(
        "Results/CUDA/cuda_benchmark_chunk_" +
        std::to_string(POINTS_PER_HULL) +
        ".csv"
    );

    if (!csv)
    {
        std::cerr << "Failed to open benchmark CSV\n";
        return;
    }

    csv << "Points,Trials,HullVertices,AverageMs,MinMs,MaxMs\n";

    std::cout << "\nCUDA benchmark started\n\n";

    std::cout << "Points per initial hull: " << POINTS_PER_HULL << "\n\n";

    for (int N : SIZES)
    {
        // Generate input points.
        std::vector<Point> points;
        points.reserve(N);

        for (int i = 0; i < N; i++)
        {
            points.push_back({
                static_cast<double>(coordinate(random)),
                static_cast<double>(coordinate(random))
            });
        }

        // Sort before starting the timer.
        std::sort(
            points.begin(),
            points.end(),
            [](const Point& A, const Point& B)
            {
                if (A.X == B.X)
                    return A.Y < B.Y;

                return A.X < B.X;
            }
        );

        // Untimed warm-up run.
        ComputeConvexHull(points);

        double totalTime = 0.0;
        double minTime = 0.0;
        double maxTime = 0.0;

        size_t hullVertices = 0;

        for (int trial = 0; trial < TRIALS; trial++)
        {
            auto start = std::chrono::steady_clock::now();

            std::vector<Point> hull =
                ComputeConvexHull(points);

            auto end = std::chrono::steady_clock::now();

            double elapsed =
                std::chrono::duration<double, std::milli>(
                    end - start
                ).count();

            totalTime += elapsed;
            hullVertices = hull.size();

            if (trial == 0 || elapsed < minTime)
                minTime = elapsed;

            if (trial == 0 || elapsed > maxTime)
                maxTime = elapsed;
        }

        double averageTime = totalTime / TRIALS;

        std::cout << std::fixed << std::setprecision(6);

        std::cout << "Points: " << N << '\n';
        std::cout << "Hull vertices: " << hullVertices << '\n';
        std::cout << "Average: " << averageTime << " ms\n";
        std::cout << "Minimum: " << minTime << " ms\n";
        std::cout << "Maximum: " << maxTime << " ms\n\n";

        csv << N << ','
            << TRIALS << ','
            << hullVertices << ','
            << averageTime << ','
            << minTime << ','
            << maxTime << '\n';

        csv.flush();
    }

    std::cout << "Benchmark complete\n";
}

static std::vector<Point> LoadDataset(int N)
{
    std::string path =
        "Datasets/points_" + std::to_string(N) + ".bin";

    std::ifstream file(path, std::ios::binary);

    if (!file)
        throw std::runtime_error("Cannot open " + path);

    int32_t count = 0;

    file.read(
        reinterpret_cast<char*>(&count),
        sizeof(count)
    );

    if (!file || count != N)
        throw std::runtime_error("Invalid dataset size");

    static_assert(sizeof(Point) == 16,  "Point must occupy exactly 16 bytes");

    std::vector<Point> points(count);

    file.read(
        reinterpret_cast<char*>(points.data()),
        static_cast<std::streamsize>(count) * sizeof(Point)
    );

    if (!file || file.peek() != std::char_traits<char>::eof())
        throw std::runtime_error("Invalid dataset contents");

    return points;
}

static std::vector<Point> LoadExpectedHull(int N)
{
    std::ifstream file(
        "Results/CPU/shared_hull_vertices.csv"
    );

    if (!file)
        throw std::runtime_error("Cannot open CPU hull results");

    std::vector<Point> hull;
    std::string line;

    // Skip CSV header.
    std::getline(file, line);

    while (std::getline(file, line))
    {
        std::replace(line.begin(), line.end(), ',', ' ');

        std::istringstream row(line);

        int count;
        Point p;

        if (!(row >> count >> p.X >> p.Y))
            throw std::runtime_error("Invalid CPU hull row");

        if (count == N)
            hull.push_back(p);
    }

    if (hull.empty())
        throw std::runtime_error("Expected hull not found");

    return hull;
}

static bool SameHull(
    std::vector<Point> expected,
    std::vector<Point> actual)
{
    if (expected.size() != actual.size())
        return false;

    auto compare = [](const Point& a, const Point& b)
    {
        if (a.X == b.X)
            return a.Y < b.Y;

        return a.X < b.X;
    };

    std::sort(expected.begin(), expected.end(), compare);
    std::sort(actual.begin(), actual.end(), compare);

    for (size_t i = 0; i < expected.size(); i++)
    {
        if (expected[i].X != actual[i].X ||
            expected[i].Y != actual[i].Y)
        {
            return false;
        }
    }

    return true;
}

bool RunSharedHullBenchmark()
{
    const int SIZES[] = {
        1000,
        10000,
        100000,
        1000000,
        10000000
    };

    constexpr int TRIALS = 10;

    std::ofstream csv(
        "Results/CUDA/shared_benchmark_results.csv"
    );

    if (!csv)
    {
        std::cerr << "Failed to open benchmark CSV\n";
        return false;
    }

    csv << "Points,Implementation,Trials,HullVertices,"
        << "AverageMs,MinMs,MaxMs\n";

    csv << std::fixed << std::setprecision(6);

    std::cout << "CUDA shared benchmark started\n";
    std::cout << "Points per initial hull: "
              << POINTS_PER_HULL << '\n';

    try
    {
        for (int N : SIZES)
        {
            // Dataset loading is excluded from timing.
            std::vector<Point> points = LoadDataset(N);
            std::vector<Point> expected = LoadExpectedHull(N);

            // Warm-up and correctness check.
            std::vector<Point> warmup =
                ComputeConvexHull(points);

            if (!SameHull(expected, warmup))
                throw std::runtime_error("Warm-up hull mismatch");

            double total = 0;
            double minimum = 0;
            double maximum = 0;

            for (int trial = 0; trial < TRIALS; trial++)
            {
                auto start = std::chrono::steady_clock::now();

                std::vector<Point> hull =
                    ComputeConvexHull(points);

                auto end = std::chrono::steady_clock::now();

                double elapsed =
                    std::chrono::duration<double, std::milli>(
                        end - start
                    ).count();

                // Correctness checks excluded from timing.
                if (!SameHull(expected, hull))
                    throw std::runtime_error("Hull mismatch");

                total += elapsed;

                if (trial == 0 || elapsed < minimum)
                    minimum = elapsed;

                if (trial == 0 || elapsed > maximum)
                    maximum = elapsed;
            }

            double average = total / TRIALS;

            std::cout << std::fixed << std::setprecision(6);

            std::cout << "\nPoints: " << N << '\n';
            std::cout << "Hull vertices: "
                      << expected.size() << '\n';

            std::cout << "Average: " << average << " ms\n";
            std::cout << "Minimum: " << minimum << " ms\n";
            std::cout << "Maximum: " << maximum << " ms\n";

            csv << N << ','
                << "CrossCUDA,"
                << TRIALS << ','
                << expected.size() << ','
                << average << ','
                << minimum << ','
                << maximum << '\n';

            csv.flush();
        }
    }
    catch (const std::exception& e)
    {
        std::cerr << "Benchmark failed: "
                  << e.what() << '\n';

        return false;
    }

    std::cout << "\nCUDA shared benchmark complete\n";

    return true;
}