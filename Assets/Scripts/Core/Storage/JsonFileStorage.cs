using System;
using System.IO;
using UnityEngine;

namespace DailyLogic.Core.Storage
{
    public interface IStorage
    {
        /// <summary>Đọc một mục đã lưu; trả về object mới nếu chưa có hoặc file hỏng.</summary>
        T Load<T>(string key) where T : new();
        void Save<T>(string key, T data);
        bool Exists(string key);
        void Delete(string key);

        /// <summary>Xóa toàn bộ dữ liệu đã lưu (dùng cho "Xóa dữ liệu" trong cài đặt).</summary>
        void DeleteAll();
    }

    /// <summary>
    /// Mỗi key là một file JSON trong persistentDataPath.
    /// Ghi nguyên tử: ghi ra file tạm rồi thay file cũ, nên tắt app giữa chừng không làm hỏng save.
    /// </summary>
    public sealed class JsonFileStorage : IStorage
    {
        private readonly string _folder;

        /// <summary>Test PlayMode đặt thư mục riêng để không đụng vào save thật của người chơi.</summary>
        public static string OverrideFolder { get; set; }

        public JsonFileStorage() : this(OverrideFolder ?? Path.Combine(Application.persistentDataPath, "save")) { }

        public JsonFileStorage(string folder)
        {
            _folder = folder;
            Directory.CreateDirectory(_folder);
        }

        public T Load<T>(string key) where T : new()
        {
            var path = PathFor(key);
            if (!File.Exists(path)) return new T();
            try
            {
                return JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? new T();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Storage] Không đọc được {key}, dùng dữ liệu mới. {e.Message}");
                return new T();
            }
        }

        public void Save<T>(string key, T data)
        {
            var path = PathFor(key);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        public bool Exists(string key) => File.Exists(PathFor(key));

        public void Delete(string key)
        {
            var path = PathFor(key);
            if (File.Exists(path)) File.Delete(path);
        }

        public void DeleteAll()
        {
            foreach (var file in Directory.GetFiles(_folder, "*.json")) File.Delete(file);
        }

        private string PathFor(string key) => Path.Combine(_folder, key + ".json");
    }
}
