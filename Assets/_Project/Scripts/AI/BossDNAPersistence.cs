using System;
using System.IO;
using System.IO.Compression;
using System.Text;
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

        /// <summary>
        /// Saves the DNA from an OnlineAdapter to a file in the persistent data path.
        /// </summary>
        /// <param name="adapter">The OnlineAdapter containing DNA to save</param>
        public static void SaveDNA(OnlineAdapter adapter)
        {
            if (adapter == null)
                return;

            try
            {
                string filePath = Path.Combine(Application.persistentDataPath, FileName);
                byte[] dnaBytes = adapter.SerializeDNA();
                File.WriteAllBytes(filePath, dnaBytes);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save DNA: {e.Message}");
            }
        }

        /// <summary>
        /// Loads DNA from a file in the persistent data path into an OnlineAdapter.
        /// </summary>
        /// <param name="adapter">The OnlineAdapter to load DNA into</param>
        public static void LoadDNA(OnlineAdapter adapter)
        {
            if (adapter == null)
                return;

            try
            {
                string filePath = Path.Combine(Application.persistentDataPath, FileName);
                if (File.Exists(filePath))
                {
                    byte[] dnaBytes = File.ReadAllBytes(filePath);
                    adapter.DeserializeDNA(dnaBytes);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load DNA: {e.Message}");
            }
        }

        /// <summary>
        /// Encodes DNA bytes into a shareable Base64 string with GZip compression and NEMS- prefix.
        /// </summary>
        /// <param name="adapter">The OnlineAdapter containing DNA to encode</param>
        /// <returns>Shareable string prefixed with "NEMS-"</returns>
        public static string EncodeDNA(OnlineAdapter adapter)
        {
            if (adapter == null)
                return string.Empty;

            try
            {
                byte[] dnaBytes = adapter.SerializeDNA();
                return EncodeDNA(dnaBytes);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to encode DNA: {e.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Encodes DNA bytes into a shareable Base64 string with GZip compression and NEMS- prefix.
        /// </summary>
        /// <param name="dnaBytes">The DNA byte array to encode</param>
        /// <returns>Shareable string prefixed with "NEMS-"</returns>
        public static string EncodeDNA(byte[] dnaBytes)
        {
            if (dnaBytes == null || dnaBytes.Length == 0)
                return string.Empty;

            try
            {
                // Compress with GZip
                using (var compressedStream = new MemoryStream())
                {
                    using (var gzipStream = new GZipStream(compressedStream, CompressionMode.Compress, true))
                    {
                        gzipStream.Write(dnaBytes, 0, dnaBytes.Length);
                    }
                    byte[] compressedBytes = compressedStream.ToArray();
                    
                    // Encode to Base64
                    string base64String = Convert.ToBase64String(compressedBytes);
                    return ShareablePrefix + base64String;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to encode DNA: {e.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Decodes a shareable DNA string back into bytes.
        /// </summary>
        /// <param name="shareableString">The shareable string prefixed with "NEMS-"</param>
        /// <returns>Decompressed DNA byte array</returns>
        public static byte[] DecodeDNA(string shareableString)
        {
            if (string.IsNullOrEmpty(shareableString) || !shareableString.StartsWith(ShareablePrefix))
                return null;

            try
            {
                // Remove the prefix
                string base64String = shareableString.Substring(ShareablePrefix.Length);
                
                // Decode from Base64
                byte[] compressedBytes = Convert.FromBase64String(base64String);
                
                // Decompress with GZip
                using (var compressedStream = new MemoryStream(compressedBytes))
                {
                    using (var gzipStream = new GZipStream(compressedStream, CompressionMode.Decompress))
                    {
                        using (var decompressedStream = new MemoryStream())
                        {
                            gzipStream.CopyTo(decompressedStream);
                            return decompressedStream.ToArray();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to decode DNA: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Loads DNA from a shareable string into an OnlineAdapter.
        /// </summary>
        /// <param name="adapter">The OnlineAdapter to load DNA into</param>
        /// <param name="shareableString">The shareable string prefixed with "NEMS-"</param>
        public static void LoadDNAFromShareable(OnlineAdapter adapter, string shareableString)
        {
            if (adapter == null || string.IsNullOrEmpty(shareableString))
                return;

            byte[] dnaBytes = DecodeDNA(shareableString);
            if (dnaBytes != null)
            {
                adapter.DeserializeDNA(dnaBytes);
            }
        }
    }
}