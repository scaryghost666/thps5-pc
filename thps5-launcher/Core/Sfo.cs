using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Thps5Launcher.Core
{
    /// <summary>Reads sce_sys/param.sfo, the game's own description of itself.</summary>
    public static class Sfo
    {
        public static Dictionary<string, string> Read(string path)
        {
            var values = new Dictionary<string, string>();
            try
            {
                var b = File.ReadAllBytes(path);
                if (b.Length < 20 || b[0] != 0 || b[1] != 'P' || b[2] != 'S' || b[3] != 'F') return values;
                int keys = BitConverter.ToInt32(b, 8), data = BitConverter.ToInt32(b, 12), count = BitConverter.ToInt32(b, 16);
                for (var i = 0; i < count && 20 + i * 16 + 16 <= b.Length; i++)
                {
                    var at = 20 + i * 16;
                    int key = keys + BitConverter.ToUInt16(b, at), format = BitConverter.ToUInt16(b, at + 2);
                    int length = BitConverter.ToInt32(b, at + 4), value = data + BitConverter.ToInt32(b, at + 12);
                    var end = Array.IndexOf(b, (byte)0, key);
                    var name = Encoding.ASCII.GetString(b, key, end - key);
                    values[name] = format == 0x0404
                        ? BitConverter.ToInt32(b, value).ToString()
                        : Encoding.UTF8.GetString(b, value, length).TrimEnd('\0');
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is IndexOutOfRangeException)
            {
                // Damaged or unreadable: the caller sees the values as missing.
            }
            return values;
        }
    }
}
