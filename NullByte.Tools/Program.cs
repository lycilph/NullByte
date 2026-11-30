using NullByte.Tools.Balance;

if (args.Length == 0 ||
    (args.Length == 2 &&
     args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) &&
     args[1].Equals("report", StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine(BalanceReport.Generate());
    return;
}

if (args.Length == 1 && args[0].Equals("--help", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("Usage: nullbyte-tools balance report");
    return;
}

Console.Error.WriteLine("Usage: nullbyte-tools balance report");
Environment.ExitCode = 1;
