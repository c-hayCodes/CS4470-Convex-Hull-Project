#ifndef CONVEX_HULL_CUH
#define CONVEX_HULL_CUH

#include "Point.cuh"
#include <vector>

constexpr int POINTS_PER_HULL = 3;
constexpr int THREADS_PER_BLOCK = 256;

struct Hull
{
    int start;
    int count;
};

std::vector<Point> ComputeConvexHull(const std::vector<Point>& points);

#endif