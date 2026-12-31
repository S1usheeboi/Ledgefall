using System;

// The small part of NUnit our tests use, so they run offline with no packages.
// Unity's Test Runner uses the real NUnit for the same test files.
namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        public readonly object[] Arguments;
        public TestCaseAttribute(params object[] args) { Arguments = args; }
    }
    public sealed class AssertionException : Exception { public AssertionException(string m) : base(m) { } }

    public static class Assert
    {
        public static void Fail(string m) => throw new AssertionException(m);
        public static void IsTrue(bool v, string m = "") { if (!v) Fail("Expected true. " + m); }
        public static void IsFalse(bool v, string m = "") { if (v) Fail("Expected false. " + m); }
        public static void IsNull(object v, string m = "") { if (v != null) Fail("Expected null. " + m); }
        public static void IsNotNull(object v, string m = "") { if (v == null) Fail("Expected a value. " + m); }
        public static void AreEqual(object a, object b, string m = "") { if (!Same(a, b)) Fail($"Expected {a}, got {b}. {m}"); }
        public static void AreNotEqual(object a, object b, string m = "") { if (Same(a, b)) Fail($"Did not expect {b}. {m}"); }
        public static void Greater(IComparable a, IComparable b, string m = "") { if (a.CompareTo(b) <= 0) Fail($"Expected {a} > {b}. {m}"); }
        public static void Less(IComparable a, IComparable b, string m = "") { if (a.CompareTo(b) >= 0) Fail($"Expected {a} < {b}. {m}"); }
        private static bool Same(object a, object b)
        {
            if (a is byte[] x && b is byte[] y) return x.AsSpan().SequenceEqual(y);
            return Equals(a, b);
        }
    }
}
