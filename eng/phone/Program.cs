using System;
using System.Globalization;
using Bond.Integration.Tests;
using Xunit.Abstractions;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var tests = new SynergyFrameTests(new ConsoleOutput());
tests.FourThousandUnitsRunSvTlGiSaAndBondInOneFrameWithNoWarmAllocationAndTheSameResultTwice();
foreach (string line in System.IO.File.ReadLines("/proc/self/status"))
    if (line.StartsWith("VmHWM:", StringComparison.Ordinal)) Console.WriteLine(line);
Console.WriteLine("PASS SynergyFrame");

sealed class ConsoleOutput : ITestOutputHelper
{
    public void WriteLine(string message) => Console.WriteLine(message);
    public void WriteLine(string format, params object[] args) => Console.WriteLine(format, args);
}
