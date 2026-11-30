using NullByte.Tools.Balance;

if (args.Length == 0 || (args.Length == 2 && args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) && args[1].Equals("report", StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine(BalanceReport.Generate());
    return;
}

Console.Error.WriteLine("Usage: nullbyte-tools balance report");
Environment.ExitCode = 1;
