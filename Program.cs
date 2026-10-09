
class Program
{
    static void Main()
    {
        bool validate = true;
        bool testParallel = true;
        if (validate)
        {
            HullValidator.Run(testParallel);
            return;
        }
        HullBenchmark.Run();
    }
}
