#include "ConvexHull.cuh"
#include <iostream>
#include <utility>
#include <cstdlib>

__global__
void BuildInitialHulls(const Point* points, Point* hullPoints, Hull* hulls, int N)
{
    int tid = blockIdx.x * blockDim.x + threadIdx.x;

    int start = tid * POINTS_PER_HULL;

    if (start >= N)
        return;

    int count = min(POINTS_PER_HULL, N - start);

    hulls[tid].start = start;

    // One point
    if (count == 1)
    {
        hullPoints[start] = points[start];
        hulls[tid].count = 1;
        return;
    }

    Point A = points[start];
    Point B = points[start + 1];

    // Two points
    if (count == 2)
    {
        hullPoints[start] = A;

        if (A.X == B.X && A.Y == B.Y)
        {
            hulls[tid].count = 1;
        }
        else
        {
            hullPoints[start + 1] = B;
            hulls[tid].count = 2;
        }

        return;
    }

    // Three points
    Point C = points[start + 2];

    double cross = Cross(A, B, C);

    hullPoints[start] = A;

    if (cross == 0)
    {
        // Collinear points: retain only the endpoints.
        // Input is already sorted.

        if (A.X == C.X && A.Y == C.Y)
        {
            hulls[tid].count = 1;
        }
        else
        {
            hullPoints[start + 1] = C;
            hulls[tid].count = 2;
        }
    }
    else if (cross > 0)
    {
        hullPoints[start + 1] = B;
        hullPoints[start + 2] = C;

        hulls[tid].count = 3;
    }
    else
    {
        hullPoints[start + 1] = C;
        hullPoints[start + 2] = B;

        hulls[tid].count = 3;
    }
}

__device__
bool SamePoint(const Point& A, const Point& B)
{
    return A.X == B.X && A.Y == B.Y;
}

__device__
int RightmostIndex(const Point* points, int count)
{
    int index = 0;

    for (int i = 1; i < count; i++)
    {
        if (points[i].X > points[index].X ||
            (points[i].X == points[index].X &&
             points[i].Y > points[index].Y))
        {
            index = i;
        }
    }

    return index;
}

__device__
void AppendPoint(Point* chain, int& count, Point p)
{
    if (count > 0 && SamePoint(chain[count - 1], p))
        return;

    while (count >= 2 &&
           Cross(chain[count - 2], chain[count - 1], p) <= 0)
    {
        count--;
    }

    chain[count++] = p;
}

__global__
void BuildLargeInitialHulls(const Point* points, Point* hullPoints, Hull* hulls, Point* scratch, int N)
{
    int tid = blockIdx.x * blockDim.x + threadIdx.x;

    int start = tid * POINTS_PER_HULL;

    if (start >= N)
        return;

    int count = min(POINTS_PER_HULL, N - start);

    Point* lower = hullPoints + start;
    Point* upper = scratch + start;

    int lowerCount = 0;
    int upperCount = 0;

    // Construct lower boundary from left to right.
    for (int i = 0; i < count; i++)
    {
        AppendPoint(
            lower,
            lowerCount,
            points[start + i]
        );
    }

    // Construct upper boundary from right to left.
    for (int i = count - 1; i >= 0; i--)
    {
        AppendPoint(
            upper,
            upperCount,
            points[start + i]
        );
    }

    // Combine the boundaries, excluding shared endpoints.
    int hullCount = lowerCount;

    for (int i = 1; i < upperCount - 1; i++)
    {
        lower[hullCount++] = upper[i];
    }

    hulls[tid].start = start;
    hulls[tid].count = hullCount;
}

__device__
void AppendChain(const Point* hull, int hullCount, int start, int end, Point* chain, int& chainCount)
{
    int i = start;

    while (true)
    {
        AppendPoint(chain, chainCount, hull[i]);

        if (i == end)
            break;

        i = (i + 1) % hullCount;
    }
}

__global__
void MergeHulls(const Point* inputPoints, const Hull* inputHulls, Point* outputPoints, Hull* outputHulls, Point* scratch, int numHulls)
{
    int tid = blockIdx.x * blockDim.x + threadIdx.x;

    int leftIndex = tid * 2;
    int rightIndex = leftIndex + 1;

    if (leftIndex >= numHulls)
        return;

    Hull left = inputHulls[leftIndex];

    const Point* leftPoints = inputPoints + left.start;

    Point* output = outputPoints + left.start;

    outputHulls[tid].start = left.start;

    // Carry forward an unpaired hull.
    if (rightIndex >= numHulls)
    {
        for (int i = 0; i < left.count; i++)
        {
            output[i] = leftPoints[i];
        }

        outputHulls[tid].count = left.count;
        return;
    }

    Hull right = inputHulls[rightIndex];

    const Point* rightPoints = inputPoints + right.start;

    int leftMax = RightmostIndex(leftPoints, left.count);
    int rightMax = RightmostIndex(rightPoints, right.count);

    // Construct the lower boundary from left to right.
    int lowerCount = 0;

    AppendChain(
        leftPoints, left.count,
        0, leftMax,
        output, lowerCount
    );

    AppendChain(
        rightPoints, right.count,
        0, rightMax,
        output, lowerCount
    );

    // Construct the upper boundary from right to left.
    Point* upper = scratch + left.start;

    int upperCount = 0;

    AppendChain(
        rightPoints, right.count,
        rightMax, 0,
        upper, upperCount
    );

    AppendChain(
        leftPoints, left.count,
        leftMax, 0,
        upper, upperCount
    );

    // Combine the boundaries, excluding shared endpoints.
    int count = lowerCount;

    for (int i = 1; i < upperCount - 1; i++)
    {
        output[count++] = upper[i];
    }

    outputHulls[tid].count = count;
}

void CheckCuda(cudaError_t error)
{
    if (error != cudaSuccess)
    {
        std::cerr << "CUDA Error: "
                  << cudaGetErrorString(error)
                  << '\n';

        std::exit(EXIT_FAILURE);
    }
}

std::vector<Point> ComputeConvexHull(const std::vector<Point>& points)
{
    int N = static_cast<int>(points.size());

    if (N == 0)
        return {};

    int numHulls = (N + POINTS_PER_HULL - 1) / POINTS_PER_HULL;
    int numBlocks = (numHulls + THREADS_PER_BLOCK - 1) / THREADS_PER_BLOCK;

    // Device pointers
    Point* d_points;
    Point* d_hullPoints;
    Hull* d_hulls;
    Point* d_tempPoints;
    Hull* d_tempHulls;
    Point* d_scratch;

    // Allocate GPU memory
    CheckCuda(cudaMalloc(&d_points, N * sizeof(Point)));
    CheckCuda(cudaMalloc(&d_hullPoints, N * sizeof(Point)));
    CheckCuda(cudaMalloc(&d_hulls, numHulls * sizeof(Hull)));
    CheckCuda(cudaMalloc(&d_tempPoints, N * sizeof(Point)));
    CheckCuda(cudaMalloc(&d_tempHulls, numHulls * sizeof(Hull)));
    CheckCuda(cudaMalloc(&d_scratch, N * sizeof(Point)));

    // Transfer input points to GPU
    CheckCuda(cudaMemcpy(
        d_points,
        points.data(),
        N * sizeof(Point),
        cudaMemcpyHostToDevice
    ));

    // Build initial hulls
    if (POINTS_PER_HULL == 3)
    {
        BuildInitialHulls<<<numBlocks, THREADS_PER_BLOCK>>>(
            d_points,
            d_hullPoints,
            d_hulls,
            N
        );
    }
    else
    {
        BuildLargeInitialHulls<<<numBlocks, THREADS_PER_BLOCK>>>(
            d_points,
            d_hullPoints,
            d_hulls,
            d_scratch,
            N
        );
    }

    CheckCuda(cudaGetLastError());

    // Merge hulls until only one remains
    while (numHulls > 1)
    {
        int newNumHulls = (numHulls + 1) / 2;

        int mergeBlocks =
            (newNumHulls + THREADS_PER_BLOCK - 1)
            / THREADS_PER_BLOCK;

        MergeHulls<<<mergeBlocks, THREADS_PER_BLOCK>>>(
            d_hullPoints,
            d_hulls,
            d_tempPoints,
            d_tempHulls,
            d_scratch,
            numHulls
        );

        CheckCuda(cudaGetLastError());

        // Swap input and output buffers
        std::swap(d_hullPoints, d_tempPoints);
        std::swap(d_hulls, d_tempHulls);

        numHulls = newNumHulls;
    }

    // Retrieve final hull metadata
    Hull finalHull;

    CheckCuda(cudaMemcpy(
        &finalHull,
        d_hulls,
        sizeof(Hull),
        cudaMemcpyDeviceToHost
    ));

    // Allocate CPU memory for final hull
    std::vector<Point> result(finalHull.count);

    // Retrieve final hull vertices
    CheckCuda(cudaMemcpy(
        result.data(),
        d_hullPoints + finalHull.start,
        finalHull.count * sizeof(Point),
        cudaMemcpyDeviceToHost
    ));

    // Free GPU memory
    CheckCuda(cudaFree(d_points));
    CheckCuda(cudaFree(d_hullPoints));
    CheckCuda(cudaFree(d_hulls));
    CheckCuda(cudaFree(d_tempPoints));
    CheckCuda(cudaFree(d_tempHulls));
    CheckCuda(cudaFree(d_scratch));

    return result;
}