// <copyright file="ServerLogOnFailureAttribute.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using System.IO;
using NUnit.Framework.Interfaces;

/// <summary>
/// Adds the log which the server wrote during a test to the output of the test, if it failed.
/// The tests only see the packets of the server, so an exception on the server would remain unknown otherwise.
/// </summary>
/// <remarks>
/// It reads the log files, because the server is configured by the same settings file as the real one.
/// The tests don't run in parallel, so everything which was written in the meantime belongs to the test.
/// </remarks>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class ServerLogOnFailureAttribute : Attribute, ITestAction
{
    private const string LogDirectory = "logs";
    private const int MaximumLines = 300;

    private Dictionary<string, long> _lengthsBeforeTest = [];

    /// <inheritdoc />
    public ActionTargets Targets => ActionTargets.Test;

    /// <inheritdoc />
    public void BeforeTest(ITest test)
    {
        this._lengthsBeforeTest = GetLogFiles().ToDictionary(file => file.FullName, file => file.Length);
    }

    /// <inheritdoc />
    public void AfterTest(ITest test)
    {
        if (TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Failed)
        {
            return;
        }

        foreach (var file in GetLogFiles())
        {
            var lines = ReadLines(file, this._lengthsBeforeTest.GetValueOrDefault(file.FullName));
            if (lines.Count == 0)
            {
                continue;
            }

            TestContext.Out.WriteLine($"Log of the server during the test ({file.Name}, last {Math.Min(lines.Count, MaximumLines)} of {lines.Count} lines):");
            foreach (var line in lines.TakeLast(MaximumLines))
            {
                TestContext.Out.WriteLine(line);
            }
        }
    }

    private static IEnumerable<FileInfo> GetLogFiles()
    {
        var directory = new DirectoryInfo(LogDirectory);
        return directory.Exists ? directory.EnumerateFiles("*.txt").OrderBy(file => file.Name, StringComparer.Ordinal) : [];
    }

    private static List<string> ReadLines(FileInfo file, long start)
    {
        // The server still has the file open for writing.
        using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Seek(start, SeekOrigin.Begin);
        using var reader = new StreamReader(stream);
        List<string> lines = [];
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines;
    }
}
