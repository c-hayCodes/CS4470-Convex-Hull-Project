#ifndef CONVEX_HULL_CUH
#define CONVEX_HULL_CUH

#include "Point.cuh"
#include <vector>

#ifndef INITIAL_HULL_SIZE
#define INITIAL_HULL_SIZE 16
#endif

constexpr int POINTS_PER_HULL = INITIAL_HULL_SIZE;
static_assert(POINTS_PER_HULL >= 3, "Initial hull size must be at least 3");

constexpr int THREADS_PER_BLOCK = 256;

struct Hull
{
    int start;
    int count;
};

std::vector<Point> ComputeConvexHull(const std::vector<Point>& points);

#endif