using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

internal static class Program
{
    // Orca's built-in OpenCode integration uses this value for its
    // minimum-version gate. DevEco Code is an OpenCode fork with its own
    // 0.2.x version, so the unmodified probe is rejected as "too old".
    internal const string CompatibilityVersion = "1.18.31";

    private static int Main(string[] args)
    {
        if (args.Length == 1 && (args[0] == "--version" || args[0] == "-v"))
        {
            Console.Out.WriteLine(CompatibilityVersion);
            return 0;
        }

        string cli = ResolveCli();
        if (string.IsNullOrEmpty(cli))
        {
            Console.Error.WriteLine(
                "orca-deveco: DevEco CLI not found. Set DEVECO_CLI_PATH to deveco.exe or add deveco to PATH.");
            return 127;
        }

        string arguments = BuildArguments(args);
        if (Environment.GetEnvironmentVariable("ORCA_DEVECO_DEBUG") == "1")
        {
            Console.Error.WriteLine("orca-deveco: launching " + cli + " " + arguments + " cwd=" + Environment.CurrentDirectory);
        }
        ProcessStartInfo startInfo;
        if (IsBatchFile(cli))
        {
            string comspec = Environment.GetEnvironmentVariable("ComSpec");
            if (string.IsNullOrEmpty(comspec)) comspec = "cmd.exe";
            string command = QuoteArgument(cli) + (arguments.Length > 0 ? " " + arguments : string.Empty);
            startInfo = new ProcessStartInfo(comspec)
            {
                Arguments = "/d /s /c \"" + command + "\"",
                WorkingDirectory = Environment.CurrentDirectory,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
        }
        else
        {
            startInfo = new ProcessStartInfo(cli)
            {
                Arguments = arguments,
                WorkingDirectory = Environment.CurrentDirectory,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
        }

        using (Process child = Process.Start(startInfo))
        {
            if (child == null)
            {
                Console.Error.WriteLine("orca-deveco: could not start DevEco CLI.");
                return 126;
            }

            // The stdin pump can stay blocked on the parent's input after the
            // child exits, so it runs in the background and is never joined.
            StartPump(Console.OpenStandardInput(), child.StandardInput.BaseStream);
            Thread outPump = StartPump(child.StandardOutput.BaseStream, Console.OpenStandardOutput());
            Thread errPump = StartPump(child.StandardError.BaseStream, Console.OpenStandardError());

            child.WaitForExit();
            outPump.Join();
            errPump.Join();
            return child.ExitCode;
        }
    }

    private static string ResolveCli()
    {
        string configured = Environment.GetEnvironmentVariable("DEVECO_CLI_PATH");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            configured = Environment.ExpandEnvironmentVariables(configured.Trim().Trim('"'));
            if (Directory.Exists(configured))
            {
                configured = Path.Combine(configured, "deveco.exe");
            }
            if (File.Exists(configured))
            {
                return Path.GetFullPath(configured);
            }
        }

        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string local = Path.Combine(profile, ".local", "bin");
        foreach (string name in new[] { "deveco.exe", "deveco" })
        {
            string candidate = Path.Combine(local, name);
            if (File.Exists(candidate)) return candidate;
        }

        string path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(path))
        {
            foreach (string entry in path.Split(Path.PathSeparator))
            {
                string directory = entry.Trim().Trim('"');
                if (directory.Length == 0) continue;
                foreach (string extension in new[] { ".exe", ".cmd", ".bat", string.Empty })
                {
                    string candidate = Path.Combine(directory, "deveco" + extension);
                    if (File.Exists(candidate)) return candidate;
                }
            }
        }
        return null;
    }

    private static bool IsBatchFile(string path)
    {
        return path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
    }

    private static Thread StartPump(Stream input, Stream output)
    {
        Thread thread = new Thread(delegate()
        {
            byte[] buffer = new byte[65536];
            try
            {
                while (true)
                {
                    int read = input.Read(buffer, 0, buffer.Length);
                    if (read <= 0) break;
                    output.Write(buffer, 0, read);
                    output.Flush();
                }
            }
            catch
            {
            }
            try
            {
                output.Close();
            }
            catch
            {
            }
        });
        thread.IsBackground = true;
        thread.Start();
        return thread;
    }

    private static string BuildArguments(string[] args)
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < args.Length; i++)
        {
            if (i > 0) builder.Append(' ');
            builder.Append(QuoteArgument(args[i]));
        }
        return builder.ToString();
    }

    private static string QuoteArgument(string arg)
    {
        if (arg.Length == 0) return "\"\"";
        if (arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;

        StringBuilder builder = new StringBuilder();
        builder.Append('"');
        int backslashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                backslashes++;
            }
            else if (c == '"')
            {
                builder.Append('\\', backslashes * 2 + 1);
                builder.Append('"');
                backslashes = 0;
            }
            else
            {
                builder.Append('\\', backslashes);
                builder.Append(c);
                backslashes = 0;
            }
        }
        builder.Append('\\', backslashes * 2);
        builder.Append('"');
        return builder.ToString();
    }
}
