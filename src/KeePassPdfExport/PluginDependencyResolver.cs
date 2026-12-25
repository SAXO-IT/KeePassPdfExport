// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace KeePassPdfExport
{
    /// <summary>
    /// KeePass loads plug-ins from a subdirectory. The .NET Framework fusion loader
    /// does not reliably probe that subdirectory for transitive NuGet assemblies.
    /// Resolve managed dependencies explicitly from the directory that contains this
    /// plug-in DLL. This is intentionally limited to this one directory so that we do
    /// not accidentally bind against assemblies from unrelated KeePass plug-ins.
    /// </summary>
    internal static class PluginDependencyResolver
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, string> AssemblyFiles =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static ResolveEventHandler _handler;
        private static string _pluginDirectory;
        private static bool _installed;

        public static string PluginDirectory { get { return _pluginDirectory ?? string.Empty; } }

        public static void Install()
        {
            lock (Sync)
            {
                if (_installed) return;

                _pluginDirectory = GetAssemblyDirectory();
                IndexAssemblies(_pluginDirectory);

                _handler = OnAssemblyResolve;
                AppDomain.CurrentDomain.AssemblyResolve += _handler;
                _installed = true;
            }
        }

        public static void Uninstall()
        {
            lock (Sync)
            {
                if (!_installed) return;
                if (_handler != null)
                    AppDomain.CurrentDomain.AssemblyResolve -= _handler;
                _handler = null;
                AssemblyFiles.Clear();
                _installed = false;
            }
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                // Anderen Plugins keine Bibliotheken aus unserem Ordner unterschieben.
                if (args.RequestingAssembly != null && !string.Equals(_pluginDirectory,
                    Path.GetDirectoryName(args.RequestingAssembly.Location), StringComparison.OrdinalIgnoreCase))
                    return null;

                AssemblyName requested = new AssemblyName(args.Name);
                string simpleName = requested.Name;
                if (string.IsNullOrWhiteSpace(simpleName) ||
                    simpleName.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                    return null;

                string path;
                lock (Sync)
                {
                    if (!AssemblyFiles.TryGetValue(simpleName, out path))
                    {
                        // A file might have been copied/updated after KeePass started.
                        IndexAssemblies(_pluginDirectory);
                        AssemblyFiles.TryGetValue(simpleName, out path);
                    }
                }

                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                return Assembly.LoadFrom(path);
            }
            catch
            {
                return null;
            }
        }

        private static void IndexAssemblies(string directory)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;

            string[] files;
            try { files = Directory.GetFiles(directory, "*.dll", SearchOption.TopDirectoryOnly); }
            catch { return; }

            foreach (string file in files)
            {
                try
                {
                    AssemblyName name = AssemblyName.GetAssemblyName(file);
                    if (!string.IsNullOrEmpty(name.Name))
                        AssemblyFiles[name.Name] = file;
                }
                catch
                {
                    // Native DLLs such as WebView2Loader.dll are expected here too.
                }
            }
        }

        private static string GetAssemblyDirectory()
        {
            try
            {
                string location = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(location))
                {
                    string dir = Path.GetDirectoryName(location);
                    if (!string.IsNullOrEmpty(dir)) return dir;
                }
            }
            catch { }

            try
            {
                Uri uri = new Uri(Assembly.GetExecutingAssembly().CodeBase);
                if (uri.IsFile)
                {
                    string dir = Path.GetDirectoryName(uri.LocalPath);
                    if (!string.IsNullOrEmpty(dir)) return dir;
                }
            }
            catch { }

            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }
}
