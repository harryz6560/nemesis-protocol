using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace NemesisProtocol.AI
{
    /// <summary>
    /// Manages persistence and sharing of Boss DNA through serialization to/from files
    /// and encoding/decoding of shareable strings with GZip + Base64 format.
    /// </summary>
    public static class BossDNAPersistence
    {
        private const string FileName = "vexarion_dna.bin";
        private const string ShareablePrefix = "NEMS-";
        private const int MaxDecompressedBytes = 64 * 1024;

        public static string GetSaveFilePath()
        {
            return Path.Combine(Application.persistentDataPath, FileName);
        }

        public static void SaveDNA(OnlineAdapter adapter)
        {
            if (adapter == null)
                return;

            try
            {
                string filePath = GetSaveFilePath();
                byte[] dnaBytes = adapter.SerializeDNA();
                File.WriteAllBytes(filePath, dnaBytes);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save DNA: {e.Message}");
            }
        }

        public static void LoadDNA(OnlineAdapter adapter)
        {
            TryLoadDNA(adapter);
        }

        public static bool TryLoadDNA(OnlineAdapter adapter)
        {
            if (adapter == null)
                return false;

            try
            {
                string filePath = GetSaveFilePath();
                if (!File.Exists(filePath))
                    return false;

                byte[] dnaBytes = File.ReadAllBytes(filePath);
                if (dnaBytes == null || dnaBytes.Length < 5)
                    return false;

                adapter.DeserializeDNA(dnaBytes);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load DNA: {e.Message}");
                return false;
            }
        }

        public static string EncodeDNA(OnlineAdapter adapter)
        {
            if (adapter == null)
                return string.Empty;

            return EncodeDNA(adapter.SerializeDNA());
        }

        public static string EncodeDNA(byte[] dnaBytes)
        {
            if (dnaBytes == null || dnaBytes.Length == 0)
                return string.Empty;

            try
            {
                using (var compressedStream = new MemoryStream())
                {
                    using (var gzipStream = new GZipStream(compressedStream, CompressionMode.Compress, true))
                    {
                        gzipStream.Write(dnaBytes, 0, dnaBytes.Length);
                    }
                    return ShareablePrefix + Convert.ToBase64String(compressedStream.ToArray());
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to encode DNA: {e.Message}");
                return string.Empty;
            }
        }

        public static byte[] DecodeDNA(string shareableString)
        {
            if (string.IsNullOrWhiteSpace(shareableString))
                return null;

            string trimmed = shareableString.Trim();
            if (!trimmed.StartsWith(ShareablePrefix, StringComparison.Ordinal))
                return null;

            try
            {
                string base64String = trimmed.Substring(ShareablePrefix.Length);
                byte[] compressedBytes = Convert.FromBase64String(base64String);

                using (var compressedStream = new MemoryStream(compressedBytes))
                using (var gzipStream = new GZipStream(compressedStream, CompressionMode.Decompress))
                using (var decompressedStream = new MemoryStream())
                {
                    byte[] buffer = new byte[1024];
                    int totalRead = 0;
                    int read;
                    while ((read = gzipStream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        totalRead += read;
                        if (totalRead > MaxDecompressedBytes)
                        {
                            Debug.LogError("Failed to decode DNA: payload exceeds safety limit.");
                            return null;
                        }
                        decompressedStream.Write(buffer, 0, read);
                    }

                    byte[] result = decompressedStream.ToArray();
                    if (result.Length < 5 || result[0] != (byte)'N' || result[1] != (byte)'E'
                        || result[2] != (byte)'M' || result[3] != (byte)'S')
                    {
                        Debug.LogError("Failed to decode DNA: invalid NEMS header.");
                        return null;
                    }

                    return result;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to decode DNA: {e.Message}");
                return null;
            }
        }

        public static void LoadDNAFromShareable(OnlineAdapter adapter, string shareableString)
        {
            if (adapter == null || string.IsNullOrWhiteSpace(shareableString))
                return;

            byte[] dnaBytes = DecodeDNA(shareableString);
            if (dnaBytes != null)
            {
                adapter.DeserializeDNA(dnaBytes);
            }
        }
    }
}
