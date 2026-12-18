using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace _8F.Services
{
    public static class EncryptedSettingsStore
    {
        private const int NonceSize = 12;
        private const int TagSize = 16;
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("8FS1");

        public static string SettingsFilePath => Path.Combine(AppContext.BaseDirectory, "8F.settings");

        // Assembles the key material at runtime from split/transformed parts.
        // Note: This stops casual inspection and manual file editing, not a determined reverse engineer.
        private static byte[] DeriveKey()
        {
            byte[] partA = { 0x4D ^ 0x5A, 0x61 ^ 0x5A, 0x67 ^ 0x5A, 0x6B ^ 0x5A, 0x72 ^ 0x5A, 0x61 ^ 0x5A, 0x66 ^ 0x5A, 0x74 ^ 0x5A };
            byte[] partB = { 0x38 + 3, 0x46 + 3, 0x5F + 3, 0x53 + 3, 0x65 + 3, 0x74 + 3, 0x31 + 3, 0x39 + 3 };
            byte[] partC = { 0xA3, 0x1E, 0x7C, 0x49, 0xD2, 0x05, 0x8B, 0x6F };

            byte[] material = new byte[partA.Length + partB.Length + partC.Length];
            for (int i = 0; i < partA.Length; i++)
                material[i] = (byte)(partA[i] ^ 0x5A);
            for (int i = 0; i < partB.Length; i++)
                material[partA.Length + i] = (byte)(partB[i] - 3);
            for (int i = 0; i < partC.Length; i++)
                material[partA.Length + partB.Length + i] = (byte)(partC[i] ^ (0x11 + i));

            return SHA256.HashData(material);
        }

        public static bool TryLoad(out Dictionary<string, string> values, out string error)
        {
            values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            error = string.Empty;

            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path))
                {
                    error = "Settings file not found.";
                    return false;
                }

                byte[] blob = File.ReadAllBytes(path);
                int minLen = Magic.Length + NonceSize + TagSize;
                if (blob.Length < minLen)
                {
                    error = "Settings file is truncated.";
                    return false;
                }

                if (!blob.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                {
                    error = "Invalid settings file header.";
                    return false;
                }

                var nonce = blob.AsSpan(Magic.Length, NonceSize);
                var tag = blob.AsSpan(Magic.Length + NonceSize, TagSize);
                var cipher = blob.AsSpan(minLen);
                byte[] plain = new byte[cipher.Length];

                using (var aes = new AesGcm(DeriveKey(), TagSize))
                {
                    aes.Decrypt(nonce, cipher, tag, plain, Magic);
                }

                var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(plain);
                if (parsed == null)
                {
                    error = "Settings payload is empty.";
                    return false;
                }

                foreach (var kv in parsed)
                {
                    values[kv.Key] = kv.Value;
                }

                return true;
            }
            catch (CryptographicException)
            {
                values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                error = "Settings authentication failed (file was modified or damaged).";
                return false;
            }
            catch (Exception ex)
            {
                values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                error = $"Failed to load settings: {ex.Message}";
                return false;
            }
        }

        public static void Save(Dictionary<string, string> values)
        {
            if (values == null)
                throw new ArgumentNullException(nameof(values));

            string dir = AppContext.BaseDirectory;
            string targetPath = SettingsFilePath;
            string tempPath = Path.Combine(dir, $"8F.settings.{Guid.NewGuid():N}.tmp");

            byte[] plain = JsonSerializer.SerializeToUtf8Bytes(values);
            byte[] nonce = new byte[NonceSize];
            RandomNumberGenerator.Fill(nonce);
            byte[] tag = new byte[TagSize];
            byte[] cipher = new byte[plain.Length];

            using (var aes = new AesGcm(DeriveKey(), TagSize))
            {
                aes.Encrypt(nonce, plain, cipher, tag, Magic);
            }

            byte[] output = new byte[Magic.Length + NonceSize + TagSize + cipher.Length];
            Buffer.BlockCopy(Magic, 0, output, 0, Magic.Length);
            Buffer.BlockCopy(nonce, 0, output, Magic.Length, NonceSize);
            Buffer.BlockCopy(tag, 0, output, Magic.Length + NonceSize, TagSize);
            Buffer.BlockCopy(cipher, 0, output, Magic.Length + NonceSize + TagSize, cipher.Length);

            try
            {
                File.WriteAllBytes(tempPath, output);
                File.Move(tempPath, targetPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }

            if (!TryLoad(out var verified, out string loadErr))
            {
                throw new InvalidOperationException($"Settings verification failed after save: {loadErr}");
            }

            if (verified.Count != values.Count ||
                values.Any(kv => !verified.TryGetValue(kv.Key, out string? v) || !string.Equals(v, kv.Value, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("Settings verification mismatch after save.");
            }
        }

        // Template values are defaults; the developer sets the real values (e.g. ConnectionString) in Developer Mode.
        public static Dictionary<string, string> LoadTemplate()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var asm = Assembly.GetExecutingAssembly();
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(".App.config", StringComparison.OrdinalIgnoreCase) ||
                                     n.Equals("App.config", StringComparison.OrdinalIgnoreCase));

            if (resName == null)
                return result;

            using Stream? stream = asm.GetManifestResourceStream(resName);
            if (stream == null)
                return result;

            var doc = XDocument.Load(stream);
            var appSettings = doc.Root?.Element("appSettings");
            if (appSettings == null)
                return result;

            foreach (var el in appSettings.Elements("add"))
            {
                string? key = el.Attribute("key")?.Value;
                string? val = el.Attribute("value")?.Value;
                if (key != null && val != null)
                {
                    result[key] = val;
                }
            }

            return result;
        }
    }

    internal static class AppSettingsProvider
    {
#if !DEBUG
        private static Dictionary<string, string>? _values;

        public static void Initialize(Dictionary<string, string> values)
        {
            _values = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
        }
#endif

        public static string? Get(string key)
        {
#if DEBUG
            return ConfigurationManager.AppSettings[key];
#else
            if (_values == null)
                return null;
            return _values.TryGetValue(key, out string? value) ? value : null;
#endif
        }
    }
}
