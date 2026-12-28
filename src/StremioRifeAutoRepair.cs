using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;

static class AutoRepair {
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    static readonly string Exe = File.ReadAllText(Path.Combine(Root, "stremio-path.txt")).Trim();
    static readonly string App = Path.GetDirectoryName(Exe);
    static readonly string Installed = Path.Combine(App, "libmpv-2.dll");
    static readonly string Custom = Path.Combine(Root, @"AnimeJaNai\mpv-upscale-2x_animejanai-v3.12.5\libmpv-2.dll");
    static readonly string Log = Path.Combine(Root, "auto-repair.log");
    static DateTime nextCheck = DateTime.MinValue;
    static DateTime attemptWindow = DateTime.MinValue;
    static string lastSignature = "";
    static string blockedHash = "";
    static string expectedHash = "";
    static bool busy = false;
    static int attempts = 0;

    static void Note(string message) {
        try { File.AppendAllText(Log, DateTime.Now.ToString("s") + " " + message + Environment.NewLine); } catch {}
    }
    static string Hash(string path) {
        using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (SHA256 sha = SHA256.Create()) {
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }
    }
    public static void Check() {
        if (busy || DateTime.UtcNow < nextCheck) return;
        nextCheck = DateTime.UtcNow.AddSeconds(5);
        try {
            if (!File.Exists(Exe) || !File.Exists(Installed) || !File.Exists(Custom)) return;
            FileInfo fi = new FileInfo(Installed);
            if (DateTime.UtcNow - fi.LastWriteTimeUtc < TimeSpan.FromSeconds(15)) return;
            string signature = fi.Length + ":" + fi.LastWriteTimeUtc.Ticks;
            if (signature == lastSignature) return;
            string currentHash = Hash(Installed);
            lastSignature = signature;
            if (expectedHash == "") expectedHash = Hash(Custom);
            if (currentHash == expectedHash || currentHash == blockedHash) return;
            if (DateTime.UtcNow - attemptWindow > TimeSpan.FromMinutes(10)) {
                attemptWindow = DateTime.UtcNow;
                attempts = 0;
            }
            if (++attempts > 2) {
                blockedHash = currentHash;
                Note("Paused automatic repair after repeated update; original DLL hash " + currentHash.Substring(0, 12));
                return;
            }
            busy = true;
            Thread worker = new Thread(delegate() { Repair(currentHash); });
            worker.IsBackground = true;
            worker.Start();
        } catch (Exception e) {
            lastSignature = "";
            Note("Check failed: " + e.Message);
        }
    }
    static void Repair(string oldHash) {
        string backup = Path.Combine(Root, @"backup\libmpv-2.dll.updated-" + oldHash.Substring(0, 12));
        bool running = false;
        
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup)) File.Copy(Installed, backup);
            Process[] processes = Process.GetProcessesByName("stremio-shell-ng");
            running = processes.Length > 0;
            foreach (Process p in processes) {
                try { p.CloseMainWindow(); } catch {}
            }
            Thread.Sleep(1800);
            foreach (Process p in Process.GetProcessesByName("stremio-shell-ng")) {
                try { p.Kill(); p.WaitForExit(3500); } catch {}
            }
            Thread.Sleep(300);
            File.Copy(Custom, Installed, true);
            if (Hash(Installed) != expectedHash) throw new IOException("Custom DLL verification failed");

            if (running) {
                Process.Start(Exe);
                Thread.Sleep(5000);
                if (Process.GetProcessesByName("stremio-shell-ng").Length == 0) throw new IOException("Stremio did not start with custom DLL");
            }
            Note("Repaired Stremio; backed up " + oldHash.Substring(0, 12) + "; custom " + expectedHash.Substring(0, 12));
        } catch (Exception e) {
            Note("Repair failed: " + e.Message);
            blockedHash = oldHash;
            try {
                foreach (Process p in Process.GetProcessesByName("stremio-shell-ng")) {
                    p.Kill(); p.WaitForExit(3000);
                }
                if (File.Exists(backup)) File.Copy(backup, Installed, true);
                if (running && File.Exists(Exe)) Process.Start(Exe);
                Note("Original DLL restored after failure");
            } catch (Exception rollback) { Note("Rollback failed: " + rollback.Message); }
        } finally {
            lastSignature = "";
            nextCheck = DateTime.UtcNow.AddSeconds(8);
            busy = false;
        }
    }
}
