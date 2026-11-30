using NullByte.Tools.Balance;


if (args.Length == 0 || (args.Length == 2 && args[0].Equals("balance", StringComparison.OrdinalIgnoreCase) && args[1].Equals("report", StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine(BalanceReport.Generate());
    Console.ReadKey();
    return;
}

Console.Error.Write("Usage: nullbyte-tools balance report");
Console.ReadKey();
Environment.ExitCode = 1;
