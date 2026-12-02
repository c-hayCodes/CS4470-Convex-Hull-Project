using System;
using System.Collections.Generic;
using System.Threading.Tasks;

class ConvexHullCrossSolver
{
    private const int POINTS_PER_HULL = 16;

    private struct Hull
    {
        public int Start;
        public int Count;

        public Hull(int start, int count)
        {
            Start = start;
            Count = count;
        }
    }

    public List<Point> Solve(List<Point> sortedPoints)
    {
        return ComputeConvexHull(sortedPoints, false);
    }

    public List<Point> SolveParallel(
        List<Point> sortedPoints, int? numThreads = null)
    {
        return ComputeConvexHull(sortedPoints, true, numThreads);
    }

    private static double Cross(Point A, Point B, Point C)
    {
        return (B.X - A.X) * (C.Y - A.Y)
             - (B.Y - A.Y) * (C.X - A.X);
    }

    private static bool SamePoint(Point A, Point B)
    {
        return A.X == B.X && A.Y == B.Y;
    }

    private static int RightmostIndex(
        Point[] points, Hull hull)
    {
        int index = 0;

        for (int i = 1; i < hull.Count; i++)
        {
            Point current = points[hull.Start + i];
            Point best = points[hull.Start + index];

            if (current.X > best.X ||
                (current.X == best.X && current.Y > best.Y))
            {
                index = i;
            }
        }

        return index;
    }

    private static void AppendPoint(
        Point[] chain, int start, ref int count, Point p)
    {
        if (count > 0 &&
            SamePoint(chain[start + count - 1], p))
        {
            return;
        }

        while (count >= 2 &&
               Cross(
                   chain[start + count - 2],
                   chain[start + count - 1],
                   p
               ) <= 0)
        {
            count--;
        }

        chain[start + count] = p;
        count++;
    }

    private static void AppendChain(
        Point[] hullPoints,
        Hull hull,
        int first,
        int last,
        Point[] chain,
        int chainStart,
        ref int chainCount)
    {
        int i = first;

        while (true)
        {
            AppendPoint(
                chain,
                chainStart,
                ref chainCount,
                hullPoints[hull.Start + i]
            );

            if (i == last)
                break;

            i = (i + 1) % hull.Count;
        }
    }

    private static void BuildInitialHull(
        List<Point> points,
        Point[] hullPoints,
        Hull[] hulls,
        Point[] scratch,
        int hullIndex)
    {
        int start = hullIndex * POINTS_PER_HULL;

        int count = Math.Min(
            POINTS_PER_HULL,
            points.Count - start
        );

        int lowerCount = 0;
        int upperCount = 0;

        // Construct lower boundary.
        for (int i = 0; i < count; i++)
        {
            AppendPoint(
                hullPoints,
                start,
                ref lowerCount,
                points[start + i]
            );
        }

        // Construct upper boundary.
        for (int i = count - 1; i >= 0; i--)
        {
            AppendPoint(
                scratch,
                start,
                ref upperCount,
                points[start + i]
            );
        }

        // Combine boundaries, excluding shared endpoints.
        int hullCount = lowerCount;

        for (int i = 1; i < upperCount - 1; i++)
        {
            hullPoints[start + hullCount++] =
                scratch[start + i];
        }

        hulls[hullIndex] = new Hull(start, hullCount);
    }

    private static void MergeHulls(
        Point[] inputPoints,
        Hull[] inputHulls,
        Point[] outputPoints,
        Hull[] outputHulls,
        Point[] scratch,
        int numHulls,
        int mergeIndex)
    {
        int leftIndex = mergeIndex * 2;
        int rightIndex = leftIndex + 1;

        Hull left = inputHulls[leftIndex];

        int start = left.Start;

        // Carry forward an unpaired hull.
        if (rightIndex >= numHulls)
        {
            Array.Copy(
                inputPoints, start,
                outputPoints, start,
                left.Count
            );

            outputHulls[mergeIndex] = left;
            return;
        }

        Hull right = inputHulls[rightIndex];

        int leftMax = RightmostIndex(inputPoints, left);
        int rightMax = RightmostIndex(inputPoints, right);

        int lowerCount = 0;
        int upperCount = 0;

        // Construct lower boundary from left to right.
        AppendChain(
            inputPoints, left,
            0, leftMax,
            outputPoints, start,
            ref lowerCount
        );

        AppendChain(
            inputPoints, right,
            0, rightMax,
            outputPoints, start,
            ref lowerCount
        );

        // Construct upper boundary from right to left.
        AppendChain(
            inputPoints, right,
            rightMax, 0,
            scratch, start,
            ref upperCount
        );

        AppendChain(
            inputPoints, left,
            leftMax, 0,
            scratch, start,
            ref upperCount
        );

        // Combine boundaries.
        int count = lowerCount;

        for (int i = 1; i < upperCount - 1; i++)
        {
            outputPoints[start + count++] =
                scratch[start + i];
        }

        outputHulls[mergeIndex] = new Hull(start, count);
    }

    private static List<Point> ComputeConvexHull(
        List<Point> points,
        bool parallel,
        int? numThreads = null)
    {
        int N = points.Count;

        if (N == 0)
            return new List<Point>();

        int numHulls = (N + POINTS_PER_HULL - 1)
                     / POINTS_PER_HULL;

        // Allocate point and metadata buffers.
        Point[] hullPoints = new Point[N];
        Point[] tempPoints = new Point[N];
        Point[] scratch = new Point[N];

        Hull[] hulls = new Hull[numHulls];
        Hull[] tempHulls = new Hull[numHulls];

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism =
                numThreads ?? Environment.ProcessorCount
        };

        // Build initial hulls.
        RunLevel(numHulls, parallel, options, i =>
        {
            BuildInitialHull(
                points, hullPoints, hulls, scratch, i
            );
        });

        // Merge hulls until only one remains.
        while (numHulls > 1)
        {
            int newNumHulls = (numHulls + 1) / 2;

            RunLevel(newNumHulls, parallel, options, i =>
            {
                MergeHulls(
                    hullPoints,
                    hulls,
                    tempPoints,
                    tempHulls,
                    scratch,
                    numHulls,
                    i
                );
            });

            // Swap input and output buffers.
            (hullPoints, tempPoints) =
                (tempPoints, hullPoints);

            (hulls, tempHulls) =
                (tempHulls, hulls);

            numHulls = newNumHulls;
        }

        // Retrieve final hull.
        Hull finalHull = hulls[0];

        var result = new List<Point>(finalHull.Count);

        for (int i = 0; i < finalHull.Count; i++)
        {
            result.Add(hullPoints[finalHull.Start + i]);
        }

        return result;
    }

    private static void RunLevel(
        int count,
        bool parallel,
        ParallelOptions options,
        Action<int> operation)
    {
        if (parallel && count > 1)
        {
            Parallel.For(0, count, options, operation);
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                operation(i);
            }
        }
    }
}