using System;
using System.IO;
using DailyLogic.Core;
using UnityEditor;
using UnityEngine;

namespace DailyLogic.EditorTools
{
    /// <summary>
    /// Xuất các âm thanh tổng hợp ra file WAV trong Logs/Sounds để nghe thử ngoài Unity.
    /// Menu: DailyLogic → Export Sounds. Dòng lệnh: -executeMethod DailyLogic.EditorTools.SoundExporter.Export
    /// </summary>
    public static class SoundExporter
    {
        [MenuItem("DailyLogic/Export Sounds")]
        public static void Export()
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Sounds"));
            Directory.CreateDirectory(folder);
            foreach (FeedbackEvent sound in Enum.GetValues(typeof(FeedbackEvent)))
                WriteWav(Path.Combine(folder, sound + ".wav"), AudioService.Synthesize(sound));
            Debug.Log("[SoundExporter] Đã xuất âm thanh vào " + folder);
        }

        private static void WriteWav(string path, float[] samples)
        {
            using var writer = new BinaryWriter(File.Create(path));
            var dataSize = samples.Length * 2;
            writer.Write("RIFF".ToCharArray());
            writer.Write(36 + dataSize);
            writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16);                          // kích thước khối fmt
            writer.Write((short)1);                    // PCM
            writer.Write((short)1);                    // mono
            writer.Write(AudioService.SampleRate);
            writer.Write(AudioService.SampleRate * 2); // byte mỗi giây
            writer.Write((short)2);                    // byte mỗi mẫu
            writer.Write((short)16);                   // bit mỗi mẫu
            writer.Write("data".ToCharArray());
            writer.Write(dataSize);
            foreach (var s in samples) writer.Write((short)(Mathf.Clamp(s, -1f, 1f) * short.MaxValue));
        }
    }
}
