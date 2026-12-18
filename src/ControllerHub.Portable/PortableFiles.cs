using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace ControllerHub.Portable
{
    internal sealed class PayloadFile
    {
        internal string Path;
        internal long Length;
        internal string Hash;
    }

    internal static class PortableFiles
    {
        internal static string Hash(Stream stream)
        {
            using (var sha = new SHA256Cng())
            {
                var buffer = new byte[65536];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                    sha.TransformBlock(buffer, 0, n, buffer, 0);
                sha.TransformFinalBlock(buffer, 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
            }
        }

        internal static string Destination(string root, string relative)
        {
            if (String.IsNullOrWhiteSpace(relative) || System.IO.Path.IsPathRooted(relative) || relative.Contains(":") || relative.Contains("\\"))
                throw new InvalidDataException("Invalid payload path.");
            var parts = relative.Split('/');
            if (parts.Any(p => p.Length == 0 || p == "." || p == ".." || p.EndsWith(".") || p.EndsWith(" ")))
                throw new InvalidDataException("Invalid payload path component.");
            var prefix = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
            var result = System.IO.Path.GetFullPath(System.IO.Path.Combine(prefix, relative));
            if (!result.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Payload path escapes cache.");
            return result;
        }

        internal static bool Valid(string root, IList<PayloadFile> files)
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) };
            var result = Parallel.ForEach(files.OrderByDescending(f => f.Length), options, (entry, state) =>
            {
                var path = Destination(root, entry.Path);
                var info = new FileInfo(path);
                if (!info.Exists || info.Length != entry.Length || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    state.Stop();
                    return;
                }
                using (var stream = File.OpenRead(path)) if (Hash(stream) != entry.Hash) state.Stop();
            });
            return result.IsCompleted;
        }

        // Windows tar streams data to stdout. Only the manifest supplies paths.
        internal static void Extract(Stream source, string root, IList<PayloadFile> files)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                Destination(root, file.Path);
                if (file.Length < 0 || !seen.Add(file.Path)) throw new InvalidDataException("Invalid payload manifest.");
            }
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"), "-xOf -")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = Environment.SystemDirectory
            };
            using (var child = Process.Start(info))
            {
                var errors = child.StandardError.ReadToEndAsync();
                var feed = Task.Run(delegate {
                    using (var pipe = child.StandardInput.BaseStream) source.CopyTo(pipe);
                });
                try
                {
                    var input = child.StandardOutput.BaseStream;
                    var buffer = new byte[65536];
                    foreach (var item in files)
                    {
                        var path = Destination(root, item.Path);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        using (var sha = new SHA256Cng())
                        {
                            long left = item.Length;
                            while (left > 0)
                            {
                                int count = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                                if (count == 0) throw new InvalidDataException("Incomplete portable payload.");
                                output.Write(buffer, 0, count);
                                sha.TransformBlock(buffer, 0, count, buffer, 0);
                                left -= count;
                            }
                            sha.TransformFinalBlock(new byte[0], 0, 0);
                            if (BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant() != item.Hash)
                                throw new InvalidDataException("Payload file checksum mismatch.");
                        }
                    }
                    if (input.ReadByte() != -1) throw new InvalidDataException("Unexpected data after payload.");
                    child.WaitForExit();
                    if (child.ExitCode != 0) throw new InvalidDataException("Windows tar failed: " + errors.Result);
                    feed.GetAwaiter().GetResult();
                }
                finally
                {
                    if (!child.HasExited) { try { child.Kill(); } catch (InvalidOperationException) { } }
                    try { feed.Wait(); } catch (AggregateException) { /* Pipe closed on invalid input. */ }
                }
            }
        }

        internal static string Prepare(string parent, string id, IList<PayloadFile> files, Func<Stream> open)
        {
            if (id.Length != 64 || id.Any(c => !Uri.IsHexDigit(c)) || files.Count == 0) throw new InvalidDataException("Invalid payload manifest.");
            var cache = Destination(parent, id);
            foreach (var file in files) Destination(cache, file.Path);
            using (var mutex = new Mutex(false, "Local\\ControllerHub.Portable." + id))
            {
                bool acquired;
                try { acquired = mutex.WaitOne(60000); } catch (AbandonedMutexException) { acquired = true; }
                if (!acquired) throw new IOException("Another portable launch is still preparing files. Try again shortly.");
                string stage = null;
                try
                {
                    if (Directory.Exists(cache) && Valid(cache, files)) return cache;
                    Directory.CreateDirectory(parent);
                    stage = Destination(parent, ".partial-" + id + "-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stage);
                    using (var stream = open()) if (Hash(stream) != id) throw new InvalidDataException("Embedded payload checksum mismatch.");
                    using (var stream = open()) Extract(stream, stage, files);
                    if (Directory.Exists(cache))
                    {
                        foreach (var process in Process.GetProcessesByName("ControllerHub"))
                        {
                            using (process)
                            {
                                string path = null;
                                try { path = process.MainModule.FileName; } catch { }
                                if (path != null && path.StartsWith(cache + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                                    throw new IOException("Close ControllerHub before repairing its portable cache.");
                            }
                        }
                        Directory.Move(cache, cache + ".previous-" + Guid.NewGuid().ToString("N"));
                    }
                    Directory.Move(stage, cache); stage = null;
                    return cache;
                }
                finally
                {
                    // Only remove this invocation's fresh staging directory.
                    if (stage != null && System.IO.Path.GetDirectoryName(stage) == System.IO.Path.GetFullPath(parent).TrimEnd(System.IO.Path.DirectorySeparatorChar))
                        try { Directory.Delete(stage, true); } catch { }
                    mutex.ReleaseMutex();
                }
            }
        }
    }
}
