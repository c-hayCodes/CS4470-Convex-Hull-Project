#include <iostream>
#include <string>

#include "HullValidator.cuh"
#include "HullBenchmark.cuh"

int main(int argc, char* argv[])
{
    if (argc < 2)
    {
        std::cout << "Usage:\n";
        std::cout << "  convexhull.exe validate\n";
        std::cout << "  convexhull.exe benchmark\n";

        return 0;
    }

    std::string mode = argv[1];

    if (mode == "validate")
    {
        return RunHullValidator() ? 0 : 1;
    }

    if (mode == "benchmark")
    {
        RunHullBenchmark();

        return 0;
    }

    std::cerr << "Invalid mode: " << mode << '\n';

    return 1;
}