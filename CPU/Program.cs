
class Program
{
    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("  validate");
            Console.WriteLine("  validate-parallel");
            Console.WriteLine("  benchmark");
            Console.WriteLine("  validate-cross");
            Console.WriteLine("  generate-datasets");
            Console.WriteLine("  benchmark-shared");
            Console.WriteLine("  strong-scaling");
            Console.WriteLine("  weak-scaling");
            return 0;
        }

        switch (args[0])
        {
            case "validate":
                HullValidator.Run(false);
                break;

            case "validate-parallel":
                HullValidator.Run(true);
                break;

            case "benchmark":
                HullBenchmark.Run();
                break;

            case "validate-cross":
                return HullValidatorCross.Run() ? 0 : 1;

            case "generate-datasets":
                DatasetGenerator.Run();
                break;

            case "benchmark-shared":
                SharedBenchmark.Run();
                break;

            case "strong-scaling":
                ScalingBenchmark.RunStrong();
                break;

            case "weak-scaling":
                ScalingBenchmark.RunWeak();
                break;

            default:
                Console.WriteLine($"Invalid mode: {args[0]}");
                return 1;
        }

        return 0;
    }
}
