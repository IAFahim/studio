using System;
using System.Globalization;
using Bond.Integration.Tests;
using Xunit.Abstractions;

var repeats = args.Length == 0 ? 3 : int.Parse(args[0], CultureInfo.InvariantCulture);
if (repeats < 1) throw new ArgumentOutOfRangeException(nameof(repeats));
var output = new ConsoleOutput();
for (var repeat = 1; repeat <= repeats; repeat++)
{
    Console.WriteLine($"phone CPH2819 (SD680) SynergyFrame repetition {repeat}");
    new SynergyFrameTests(output).FourThousandUnitsRunSvTlGiSaAndBondInOneFrameWithNoWarmAllocationAndTheSameResultTwice();
}
Console.WriteLine($"PASS SynergyFrame {repeats}/{repeats}");

sealed class ConsoleOutput : ITestOutputHelper
{
    public void WriteLine(string message) => Console.WriteLine(message);

    public void WriteLine(string format, params object[] args) =>
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, format, args));
}
