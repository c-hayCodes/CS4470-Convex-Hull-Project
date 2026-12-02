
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

            default:
                Console.WriteLine($"Invalid mode: {args[0]}");
                return 1;
        }

        return 0;
    }
}
