using NullByte.Tools.Balance;

if (args.Length == 0 ||
    (args.Length == 2 &&
     args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) &&
     args[1].Equals("report", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine(BalanceReport.Generate());
    return;
}

if (args.Length == 2 &&
    args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) &&
    args[1].Equals("simulate", StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine(ProgressionSimulationReport.Generate());
    return;
}

if (args.Length == 2 &&
    args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) &&
    args[1].Equals("hacking", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine(HackingProgressionReport.Generate());
    return;
}

if (args.Length == 2 &&
    args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) &&
    args[1].Equals("crimes", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine(CrimeComparisonReport.Generate());
    return;
}

if (args.Length == 2 &&
    args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) &&
    args[1].Equals("work", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine(WorkComparisonReport.Generate());
    return;
}

if (args.Length == 1 && args[0].Equals("--help", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("Usage: nullbyte-tools balance report|simulate|hacking|crimes|work");
    return;
}

Console.Error.WriteLine("Usage: nullbyte-tools balance report|simulate|hacking|crimes|work");
Environment.ExitCode = 1;