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