using System;
using System.Collections.Generic;
using System.IO;

class DatasetGenerator
{
    public static void Run()
    {
        int[] sizes =
        {
            1000,
            10000,
            100000,
            1000000,
            10000000
        };

        Random random = new Random(4470);

        Directory.CreateDirectory("Datasets");

        foreach (int n in sizes)
        {
            Console.WriteLine($"Generating {n:N0} points...");

            var points = new List<Point>(n);

            for (int i = 0; i < n; i++)
            {
                points.Add(new Point(
                    random.Next(-1000000, 1000001),
                    random.Next(-1000000, 1000001)
                ));
            }

            points.Sort((a, b) =>
            {
                int comparison = a.X.CompareTo(b.X);

                return comparison != 0
                    ? comparison
                    : a.Y.CompareTo(b.Y);
            });

            string path = $"Datasets/points_{n}.bin";

            using (var writer = new BinaryWriter(
                File.Create(path)))
            {
                writer.Write(n);

                foreach (Point p in points)
                {
                    writer.Write(p.X);
                    writer.Write(p.Y);
                }
            }

            Console.WriteLine($"Saved {path}");
        }

        Console.WriteLine("Dataset generation complete");
    }
}