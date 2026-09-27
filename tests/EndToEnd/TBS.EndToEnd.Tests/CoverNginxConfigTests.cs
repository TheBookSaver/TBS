using System.Diagnostics;
using Shouldly;

namespace TBS.EndToEnd.Tests;

/// <summary>
/// Guards the nginx configuration that serves cover images.
///
/// This file is the only part of the cover delivery path not written in C#, and it fails at
/// nginx STARTUP rather than at request time - so a mistake in it takes every cover down at
/// once, with no warning from a build or from the rest of this suite.
///
/// The first test needs nothing but the file. The second runs a real syntax check and is
/// skipped when Docker is unavailable, so the suite keeps the "fast and Docker-free" property
/// the project header promises while still catching real breakage on machines that can.
/// </summary>
public class CoverNginxConfigTests
{
    private static string ConfigPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null)
        {
            var candidate = Path.Combine(
                dir.FullName, "src", "Services", "TBS.Services.Images", "deploy", "covers.nginx.conf");

            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("covers.nginx.conf not found by walking up from the test output directory.");
    }

    /// <summary>
    /// nginx treats { and } as block delimiters, so a location regex containing a quantifier
    /// like {4} must be quoted. Unquoted, nginx refuses to start with
    /// "pcre2_compile() failed: missing closing parenthesis" - an error that points at
    /// parentheses and says nothing about braces, which makes it slow to diagnose.
    ///
    /// This exact mistake was shipped once and only found by running the container.
    /// </summary>
    [Fact]
    public void location_regexes_containing_brace_quantifiers_are_quoted()
    {
        var lines = File.ReadAllLines(ConfigPath());

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("location ") || !trimmed.Contains('~')) continue;

            // The pattern sits between the modifier and the opening brace of the block.
            var pattern = trimmed[(trimmed.IndexOf('~') + 1)..].TrimEnd('{', ' ').Trim();

            if (pattern.Contains('{'))
            {
                pattern.ShouldStartWith("\"",
                    customMessage: $"location regex contains a brace quantifier and must be quoted, or nginx will not start: {trimmed}");
                pattern.ShouldEndWith("\"");
            }
        }
    }

    /// <summary>
    /// Full syntax validation via nginx itself.
    ///
    /// Returns without asserting when Docker is unavailable rather than failing, so the suite
    /// stays runnable - and Docker-free - on a machine without it. That does mean a green run
    /// on such a machine has NOT validated this file; the quoting test above is the part that
    /// always runs.
    /// </summary>
    [Fact]
    public void the_configuration_passes_an_nginx_syntax_check()
    {
        if (!DockerIsAvailable()) return;

        var result = RunProcess("docker",
            $"run --rm -v \"{ConfigPath()}:/etc/nginx/conf.d/default.conf:ro\" nginx:alpine nginx -t");

        result.Output.ShouldContain("syntax is ok", Case.Insensitive,
            $"nginx rejected the configuration:\n{result.Output}");
    }

    private static bool DockerIsAvailable()
    {
        try
        {
            return RunProcess("docker", "version --format {{.Server.Version}}").ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static (int ExitCode, string Output) RunProcess(string file, string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(file, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };

        process.Start();
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(milliseconds: 120_000);

        return (process.ExitCode, output);
    }
}
