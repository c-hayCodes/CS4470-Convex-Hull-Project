
class Program
{
    static void Main()
    {
        bool validate = false;
        if (validate)
        {
            HullValidator.Run();
            return;
        }
        HullBenchmark.Run();
    }
}
