
class Program
{
    static void Main()
    {
        bool validate = true;
        if (validate)
        {
            HullValidator.Run();
            return;
        }
        HullBenchmark.Run();
    }
}
