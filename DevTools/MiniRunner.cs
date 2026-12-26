using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using NUnit.Framework.Internal;

/// <summary>
/// Runs the [Test] and [TestCase] methods of one compiled test assembly by reflection, with [SetUp] and [TearDown].
/// Arguments: test assembly, filter, then folders to look for other assemblies. Started by domain_tests.sh. It lies outside
/// Assets, so Unity never compiles it. Methods it cannot run (case sources, [UnityTest]) are listed as skipped, never as passed.
/// </summary>
public static class MiniRunner
{
    private static int _passed;
    private static int _failed;
    private static int _skipped;

    /// <summary>Runs the tests and prints the counts.</summary>
    /// <param name="args">Test assembly, filter, folders.</param>
    /// <returns>0 when at least one test passed and none failed.</returns>
    public static int Main(string[] args)
    {
        string filter = args.Length > 1 ? args[1] : "";
        AppDomain.CurrentDomain.AssemblyResolve += (sender, request) => Resolve(request.Name, args.Skip(2));
        Assembly assembly = Assembly.LoadFrom(args[0]);
        foreach (Type type in Types(assembly).OrderBy(item => item.FullName, StringComparer.Ordinal))
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!type.IsAbstract && (type.FullName + "." + method.Name).Contains(filter))
                {
                    RunMethod(type, method);
                }
            }
        }

        Console.WriteLine("pass " + _passed + " fail " + _failed + " skip " + _skipped);
        return _failed == 0 && _passed > 0 ? 0 : 1;
    }

    private static Assembly Resolve(string fullName, IEnumerable<string> folders)
    {
        string file = new AssemblyName(fullName).Name + ".dll";
        string path = folders.Select(folder => Path.Combine(folder, file)).FirstOrDefault(File.Exists);
        return path == null ? null : Assembly.LoadFrom(path);
    }

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            foreach (Exception inner in exception.LoaderExceptions.Take(3))
            {
                Console.WriteLine("LOAD " + inner.Message.Split('\n')[0]);
            }

            _failed++;
            return exception.Types.Where(type => type != null);
        }
    }

    private static void RunMethod(Type type, MethodInfo method)
    {
        var cases = new List<object[]>();
        bool other = false;
        foreach (object attribute in method.GetCustomAttributes(true))
        {
            string name = attribute.GetType().Name;
            if (attribute is TestCaseAttribute testCase)
            {
                cases.Add(testCase.Arguments);
            }
            else if (attribute is TestAttribute)
            {
                cases.Add(new object[0]);
            }
            else if (name == "TestCaseSourceAttribute" || name == "UnityTestAttribute")
            {
                other = true;
            }
        }

        if (other)
        {
            Skip(type, method, "needs the real test runner");
        }

        foreach (object[] arguments in cases)
        {
            if (arguments.Length != method.GetParameters().Length)
            {
                Skip(type, method, "arguments do not match the parameters");
                continue;
            }

            RunCase(type, method, arguments);
        }
    }

    private static void RunCase(Type type, MethodInfo method, object[] arguments)
    {
        object fixture = null;
        var context = new TestExecutionContext();
        try
        {
            // Without a context TestContext.WriteLine has nowhere to write; the text comes out below the case.
            context.CurrentResult = new TestMethod(new MethodWrapper(type, method)).MakeTestResult();
            context.EstablishExecutionEnvironment();
            fixture = Activator.CreateInstance(type);
            Call(fixture, typeof(SetUpAttribute));
            ParameterInfo[] parameters = method.GetParameters();
            method.Invoke(fixture, arguments.Select((value, index) => Fit(value, parameters[index].ParameterType)).ToArray());
            _passed++;
        }
        catch (Exception exception)
        {
            Exception cause = exception is TargetInvocationException && exception.InnerException != null ? exception.InnerException : exception;
            if (cause is SuccessException)
            {
                _passed++;
            }
            else if (cause is IgnoreException || cause is InconclusiveException)
            {
                Skip(type, method, cause.Message.Split('\n')[0]);
            }
            else
            {
                _failed++;
                string text = string.Join(" | ", cause.Message.Split('\n').Select(line => line.Trim()).Where(line => line != "").Take(4));
                Console.WriteLine("FAIL " + type.Name + "." + method.Name + "(" + string.Join(", ", arguments) + "): " + cause.GetType().Name + " " + text);
            }
        }
        finally
        {
            if (fixture != null)
            {
                Call(fixture, typeof(TearDownAttribute));
            }

            string said = context.CurrentResult == null ? "" : context.CurrentResult.Output;
            if (!string.IsNullOrEmpty(said))
            {
                Console.Write(said);
            }
        }
    }

    private static void Call(object fixture, Type attribute)
    {
        foreach (MethodInfo method in fixture.GetType().GetMethods().Where(item => item.GetCustomAttributes(attribute, true).Length > 0))
        {
            method.Invoke(fixture, null);
        }
    }

    private static object Fit(object value, Type wanted)
    {
        bool convert = value is IConvertible && !wanted.IsEnum && wanted != typeof(object) && Nullable.GetUnderlyingType(wanted) == null;
        return convert ? Convert.ChangeType(value, wanted) : value;
    }

    private static void Skip(Type type, MethodInfo method, string reason)
    {
        _skipped++;
        Console.WriteLine("SKIP " + type.Name + "." + method.Name + ": " + reason);
    }
}
