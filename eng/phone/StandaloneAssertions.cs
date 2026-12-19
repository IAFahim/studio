using System;
using System.Collections.Generic;

namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class FactAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class CollectionAttribute : Attribute
    {
        public CollectionAttribute(string name) { }
    }

    internal static class Assert
    {
        internal static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException($"Expected {expected}, got {actual}");
        }

        internal static void True(bool condition, string message = "Assertion failed")
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

namespace Xunit.Abstractions
{
    public interface ITestOutputHelper
    {
        void WriteLine(string message);
        void WriteLine(string format, params object[] args);
    }
}

namespace Bond.Integration.Tests
{
    internal static class AllocationCollection
    {
        internal const string Name = "Allocation";
    }
}
