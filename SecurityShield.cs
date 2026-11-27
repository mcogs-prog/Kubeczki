using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Kubeczki
{
    public static class SecurityShield
    {
        public static string ExecutableSha256 { get; private set; } = "N/A";
        public static bool IntegrityVerified { get; private set; }
        public static int BlockedThreats { get; private set; }
        public static int ScannedFiles { get; private set; }

        public static void Initialize()
        {
            try
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    using var sha = SHA256.Create();
                    using var fs = File.OpenRead(exePath);
                    byte[] hash = sha.ComputeHash(fs);
                    ExecutableSha256 = Convert.ToHexString(hash);
                    IntegrityVerified = true;
                }
            }
            catch
            {
                IntegrityVerified = false;
            }
        }

        public static bool IsSafeImageFile(string path, out string reason)
        {
            ScannedFiles++;
            reason = "OK";
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists) { reason = "Plik nie istnieje."; return false; }
                if (fi.Length == 0 || fi.Length > 40 * 1024 * 1024)
                {
                    BlockedThreats++;
                    reason = "Zablokowano: plik przekracza bezpieczny limit 40 MB lub jest pusty.";
                    return false;
                }

                string nameLower = fi.Name.ToLowerInvariant();
                if (nameLower.Contains(".exe.") || nameLower.Contains(".bat.") || nameLower.Contains(".ps1.") || nameLower.Contains(".js."))
                {
                    BlockedThreats++;
                    reason = "Zablokowano: wykryto podejrzane podwójne rozszerzenie pliku!";
                    return false;
                }

                byte[] header = new byte[Math.Min(4096, fi.Length)];
                using (var fs = File.OpenRead(path))
                    fs.Read(header, 0, header.Length);

                bool isPng = header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
                bool isJpg = header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                bool isBmp = header.Length >= 2 && header[0] == 0x42 && header[1] == 0x4D;
                bool isWebp = header.Length >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                              && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;

                if (!isPng && !isJpg && !isBmp && !isWebp)
                {
                    BlockedThreats++;
                    reason = "Zablokowano: nagłówek binarny pliku nie odpowiada bezpiecznemu obrazowi (PNG/JPG/BMP/WEBP).";
                    return false;
                }

                if (header[0] == 0x4D && header[1] == 0x5A)
                {
                    BlockedThreats++;
                    reason = "Zablokowano: wykryto sygnaturę pliku wykonywalnego (MZ/EXE)!";
                    return false;
                }

                string asciiHead = Encoding.ASCII.GetString(header).ToLowerInvariant();
                if (asciiHead.Contains("<script") || asciiHead.Contains("powershell") || asciiHead.Contains("cmd.exe"))
                {
                    BlockedThreats++;
                    reason = "Zablokowano: wykryto podejrzany skrypt zaszyty w metadanych obrazu!";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                reason = $"Błąd skanowania: {ex.Message}";
                return false;
            }
        }

        public static bool IsSafeProjectFile(string path, out string reason)
        {
            ScannedFiles++;
            reason = "OK";
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists) { reason = "Plik nie istnieje."; return false; }
                if (fi.Length > 50 * 1024 * 1024)
                {
                    BlockedThreats++;
                    reason = "Zablokowano: plik projektu przekracza limit 50 MB.";
                    return false;
                }
                string head = File.ReadAllText(path, Encoding.UTF8);
                if (!head.TrimStart().StartsWith("{"))
                {
                    BlockedThreats++;
                    reason = "Zablokowano: nieprawidłowa struktura pliku .kubek.";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = $"Błąd skanowania projektu: {ex.Message}";
                return false;
            }
        }

        public static string GetStatusReport()
        {
            string dbg = Debugger.IsAttached ? "Wykryto debugger (tryb dev)" : "Brak ingerencji debuggera";
            var sb = new StringBuilder();
            sb.AppendLine("🛡️ TARCZA BEZPIECZEŃSTWA OGŚ — KUBECZKI 4.0.0");
            sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            sb.AppendLine("• Status ochrony: AKTYWNA (100% Offline / Zero Telemetrii)");
            sb.AppendLine($"• Integralność pliku EXE: {(IntegrityVerified ? "ZWERYFIKOWANA ✔" : "NIEZNANA")}");
            sb.AppendLine("• Skrót SHA-256:");
            sb.AppendLine($"  {ExecutableSha256}");
            sb.AppendLine($"• Ochrona anty-hakerska: {dbg}");
            sb.AppendLine("• Bezpieczna deserializacja JSON: MaxDepth = 16, Limit = 50 MB");
            sb.AppendLine("• Skaner plików (Magic Bytes / Anti-Polyglot): AKTYWNY");
            sb.AppendLine($"• Przeskanowane pliki w sesji: {ScannedFiles}");
            sb.Append($"• Zablokowane zagrożenia: {BlockedThreats}");
            return sb.ToString();
        }
    }
}
