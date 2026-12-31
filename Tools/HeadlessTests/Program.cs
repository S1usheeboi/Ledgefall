using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

int passed = 0;
var failures = new List<string>();
string filter = args.FirstOrDefault() ?? "";
foreach (var type in Assembly.GetExecutingAssembly().GetTypes().OrderBy(t => t.Name))
{
    var methods = type.GetMethods().Where(m => m.GetCustomAttribute<TestAttribute>() != null || m.GetCustomAttributes<TestCaseAttribute>().Any()).ToArray();
    if (methods.Length == 0) continue;
    Console.WriteLine(type.Name);
    foreach (var m in methods)
    {
        if (!(type.Name + "." + m.Name).Contains(filter)) continue;
        var cases = m.GetCustomAttributes<TestCaseAttribute>().Select(c => c.Arguments).DefaultIfEmpty(Array.Empty<object>());
        foreach (var c in cases)
        {
            string name = m.Name + (c.Length > 0 ? "(" + string.Join(", ", c) + ")" : "");
            var time = Stopwatch.StartNew();
            try
            {
                m.Invoke(Activator.CreateInstance(type), c);
                passed++;
                Console.WriteLine($"  ok    {name} ({time.ElapsedMilliseconds} ms)");
            }
            catch (TargetInvocationException e)
            {
                failures.Add($"{type.Name}.{name}: {(e.InnerException is AssertionException ? e.InnerException.Message : e.InnerException?.ToString())}");
                Console.WriteLine($"  FAIL  {name}");
            }
        }
    }
}
Console.WriteLine($"\n{passed} passed, {failures.Count} failed");
foreach (var f in failures) Console.WriteLine("  " + f);
return failures.Count == 0 ? 0 : 1;
