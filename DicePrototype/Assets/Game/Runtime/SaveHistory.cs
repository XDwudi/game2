using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DiceCraft.Core;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DiceCraft.EditMode")] // V1.1.9: SaveHistory119Tests
namespace DiceCraft
{
    /// <summary>
    /// V1.1.9: the text of a save, whose long part only grows. An endless run keeps every command's receipt; at stage 49 that
    /// was 13 MB of text, and each command wrote, escaped and hashed all of it again (2.2 s for one submission). The payload now
    /// starts with the receipts, `{"processedReceipts":[…],` and the rest of the state follows, so the text, its escaped form
    /// and the running hash of the receipts written before are kept and only the new receipt and the rest are added. JsonUtility
    /// reads fields in any order: a load gives the same state as before, and the version of the save does not change.
    /// </summary>
    internal sealed class SaveHistory
    {
        private const string Head = "{\"processedReceipts\":[", NoReceipts = "\"processedReceipts\":[],";
        private readonly List<CommandReceipt> written = new List<CommandReceipt>();
        private byte[] text = new byte[1 << 16];
        private int length;
        private Sha256Stream hash;

        /// <param name="envelope">The envelope around an empty payload for a hash; it ends with `"payload":""}`.</param>
        public SaveBytes Write(RunState snapshot, Func<string, string> envelope)
        {
            Follow(snapshot.processedReceipts);
            string rest = JsonUtility.ToJson(snapshot.WithoutHistory());
            int at = rest.IndexOf(NoReceipts, StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException("存档缺少命令回执。");
            // Inside a string the quotes would be escaped, so this can only be the empty list of the state itself.
            byte[] raw = Encoding.UTF8.GetBytes("]," + rest.Substring(1, at - 1) + rest.Substring(at + NoReceipts.Length));
            var whole = hash.Copy(); whole.Add(raw, raw.Length);
            string shell = envelope(whole.Hex());
            if (!shell.EndsWith("\"\"}", StringComparison.Ordinal)) throw new InvalidDataException("存档外层格式无效。");
            return new SaveBytes(Encoding.UTF8.GetBytes(shell.Substring(0, shell.Length - 2)), text, length, Tail(raw));
        }
        private static byte[] Tail(byte[] raw)
        {
            var tail = new byte[raw.Length * 2 + 2]; int n = Escape(raw, tail, 0); tail[n++] = (byte)'"'; tail[n++] = (byte)'}';
            Array.Resize(ref tail, n); return tail;
        }
        /// <summary>Brings the kept text up to these receipts; nothing to do when they are the ones it holds.</summary>
        public void Follow(List<CommandReceipt> receipts)
        {
            // Only receipts the session has committed stay as they are; anything else is written afresh.
            bool grows = hash != null && receipts.Count >= written.Count;
            for (int i = 0; grows && i < written.Count; i++) grows = ReferenceEquals(written[i], receipts[i]) && receipts[i].IsCommitted;
            if (!grows)
            {
                // A new buffer: the last write still points into the old one.
                written.Clear(); hash = new Sha256Stream(); length = 0; text = new byte[Mathf.Max(1 << 16, receipts.Count * 4096)]; Append(Head);
            }
            for (int i = written.Count; i < receipts.Count; i++) { Append((i == 0 ? "" : ",") + ReceiptText(receipts[i])); written.Add(receipts[i]); }
        }
        private void Append(string json)
        {
            byte[] raw = Encoding.UTF8.GetBytes(json); hash.Add(raw, raw.Length);
            if (length + raw.Length * 2 > text.Length) Array.Resize(ref text, Math.Max(text.Length * 2, length + raw.Length * 2)); // a new array too
            length = Escape(raw, text, length);
        }
        /// <summary>A receipt's text. JsonUtility writes an absent submission, settlement and debug scene as whole objects of
        /// default values, 4 KB for a roll or a purchase; a field that is not there loads as exactly that, so they are left out.</summary>
        internal static string ReceiptText(CommandReceipt receipt)
        {
            string json = JsonUtility.ToJson(receipt);
            foreach (string absent in Absent) json = json.Replace(absent, "");
            return json;
        }
        private static readonly string[] Absent =
        {
            "\"submission\":" + JsonUtility.ToJson(new SubmissionRecord()) + ",",
            "\"settlement\":" + JsonUtility.ToJson(new StageSettlement()) + ",",
            "\"debugScene\":" + JsonUtility.ToJson(new DebugScene()) + ",",
        };
        /// <summary>JSON text as the content of a JSON string: JsonUtility has already escaped control characters in it, so only
        /// quotes and backslashes are left.</summary>
        private static int Escape(byte[] raw, byte[] to, int at)
        {
            for (int i = 0; i < raw.Length; i++) { byte b = raw[i]; if (b == (byte)'"' || b == (byte)'\\') to[at++] = (byte)'\\'; to[at++] = b; }
            return at;
        }
    }

    /// <summary>V1.1.9: the bytes of one save: its head, the first part of the kept history text, and its tail.</summary>
    internal sealed class SaveBytes
    {
        private readonly byte[] head, history, tail; private readonly int length;
        public SaveBytes(byte[] head, byte[] history, int length, byte[] tail) { this.head = head; this.history = history; this.length = length; this.tail = tail; }
        public void WriteTo(Stream file) { file.Write(head, 0, head.Length); file.Write(history, 0, length); file.Write(tail, 0, tail.Length); }
        /// <summary>Whether a file holds exactly these bytes. Every byte is compared: length or time alone prove nothing.</summary>
        public bool SameAsFile(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1))
            {
                if (file.Length != (long)head.Length + length + tail.Length) return false;
                var block = new byte[1 << 18];
                return Same(file, block, head, head.Length) && Same(file, block, history, length) && Same(file, block, tail, tail.Length);
            }
        }
        private static bool Same(Stream file, byte[] block, byte[] part, int count)
        {
            for (int at = 0; at < count;)
            {
                int read = file.Read(block, 0, Math.Min(block.Length, count - at));
                if (read <= 0 || !new ReadOnlySpan<byte>(block, 0, read).SequenceEqual(new ReadOnlySpan<byte>(part, at, read))) return false;
                at += read;
            }
            return true;
        }
    }

    /// <summary>V1.1.9: SHA-256 (FIPS 180-4) that can be continued from a copy; the framework's cannot. The tests compare it with
    /// the framework's, which still checks every save that is read.</summary>
    internal sealed class Sha256Stream
    {
        private static readonly uint[] K =
        {
            0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5, 0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
            0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da, 0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
            0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85, 0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
            0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3, 0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2
        };
        private readonly uint[] h = { 0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19 }, w = new uint[64];
        private readonly byte[] block = new byte[64];
        private int filled; private long total;
        public Sha256Stream Copy() { var c = new Sha256Stream { filled = filled, total = total }; Array.Copy(h, c.h, 8); Array.Copy(block, c.block, 64); return c; }
        public void Add(byte[] data, int count)
        {
            total += count; int at = 0;
            if (filled > 0) { int take = Math.Min(64 - filled, count); Array.Copy(data, 0, block, filled, take); filled += take; at = take; if (filled < 64) return; Mix(block, 0); filled = 0; }
            for (; count - at >= 64; at += 64) Mix(data, at);
            Array.Copy(data, at, block, 0, count - at); filled = count - at;
        }
        /// <summary>The hash of everything added so far; adding can go on afterwards.</summary>
        public string Hex()
        {
            var c = Copy(); var pad = new byte[(filled < 56 ? 64 : 128) - filled]; pad[0] = 0x80; ulong bits = (ulong)total * 8;
            for (int i = 0; i < 8; i++) pad[pad.Length - 1 - i] = (byte)(bits >> (8 * i));
            c.Add(pad, pad.Length); var text = new StringBuilder(64); foreach (uint word in c.h) text.Append(word.ToString("x8")); return text.ToString();
        }
        private static uint Turn(uint x, int n) => (x >> n) | (x << (32 - n));
        private void Mix(byte[] data, int at)
        {
            for (int i = 0; i < 16; i++, at += 4) w[i] = (uint)(data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3]);
            for (int i = 16; i < 64; i++)
            {
                uint x = w[i - 15], y = w[i - 2];
                w[i] = w[i - 16] + (Turn(x, 7) ^ Turn(x, 18) ^ (x >> 3)) + w[i - 7] + (Turn(y, 17) ^ Turn(y, 19) ^ (y >> 10));
            }
            uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], k = h[7];
            for (int i = 0; i < 64; i++)
            {
                uint t = k + (Turn(e, 6) ^ Turn(e, 11) ^ Turn(e, 25)) + ((e & f) ^ (~e & g)) + K[i] + w[i], u = (Turn(a, 2) ^ Turn(a, 13) ^ Turn(a, 22)) + ((a & b) ^ (a & c) ^ (b & c));
                k = g; g = f; f = e; e = d + t; d = c; c = b; b = a; a = t + u;
            }
            h[0] += a; h[1] += b; h[2] += c; h[3] += d; h[4] += e; h[5] += f; h[6] += g; h[7] += k;
        }
    }
}
