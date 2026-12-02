@echo off
setlocal

cd /d "%~dp0"

if not exist build mkdir build

set CHUNK_SIZE=%~1
if not defined CHUNK_SIZE set CHUNK_SIZE=16

nvcc -O3 -arch=sm_89 -DINITIAL_HULL_SIZE=%CHUNK_SIZE% -Iinclude src/main.cu src/ConvexHull.cu src/HullValidator.cu src/HullBenchmark.cu -o build/convexhull.exe

if errorlevel 1 exit /b 1

echo Build successful.