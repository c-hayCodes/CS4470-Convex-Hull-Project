
class Program
{
    static void Main()
    {
        bool validate = false;
        bool testParallel = true;
        if (validate)
        {
            HullValidator.Run(testParallel);
            return;
        }
        HullBenchmark.Run();
    }
}
