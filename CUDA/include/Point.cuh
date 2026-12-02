#ifndef POINT_CUH
#define POINT_CUH

#include <cuda_runtime.h>

struct Point
{
    double X;
    double Y;
};

__host__ __device__
inline double Cross(const Point& A, const Point& B, const Point& C)
{
    return (B.X - A.X) * (C.Y - A.Y)
         - (B.Y - A.Y) * (C.X - A.X);
}

#endif