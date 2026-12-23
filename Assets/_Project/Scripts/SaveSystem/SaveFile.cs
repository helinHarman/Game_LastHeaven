using System;
using System.IO;
using UnityEngine;

namespace LastHaven.SaveSystem
{
    /// <summary>
    /// Kayıt dosyasını diske yazar, okur ve siler (JSON). Oyunun içeriğini bilmez.
    /// Bir nesneye eklenmez; SaveManager kullanır.
    /// </summary>
    public static class SaveFile
    {
        /// <summary>Önce geçici dosyaya yazar: yazarken oyun kapanırsa eski kayıt bozulmaz.</summary>
        public static void Write(string path, SaveData data)
        {
            string json = JsonUtility.ToJson(data, true);
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Copy(tempPath, path, true);
            File.Delete(tempPath);
        }

        /// <summary>Kayıt yoksa ya da dosya bozuksa null döner.</summary>
        public static SaveData Read(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null || string.IsNullOrEmpty(data.scene)) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveFile] Kayıt dosyası okunamadı: {e.Message}");
                return null;
            }
        }

        public static void Delete(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
