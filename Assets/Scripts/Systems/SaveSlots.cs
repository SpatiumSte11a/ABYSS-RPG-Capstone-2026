using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Abyss
{
    // 저장 슬롯 10개의 파일 위치와 안전한 읽기/쓰기만 맡는다. 내용(JSON)은 PlayerSaveFile이 만든다.
    // 파일: Application.persistentDataPath/save_slot_1..10.json (예전 1~3번 파일은 그대로 읽는다)
    // 쓰기는 임시 파일에 먼저 쓴 뒤 교체한다. 쓰는 도중 실패해도 원래 슬롯 파일은 그대로 남는다.
    // 슬롯 수를 바꾸면 AbyssRPG > UI > Upgrade Save Slot Layout으로 슬롯 버튼 수도 맞춘다.
    public static class SaveSlots
    {
        public const int SlotCount = 10;

        public static bool IsValidSlot(int slot) => slot >= 0 && slot < SlotCount;

        public static string GetPath(int slot) => GetPath(Application.persistentDataPath, slot);

        // folder를 직접 받는 버전은 오프라인 테스트가 임시 폴더를 쓸 때 사용한다
        public static string GetPath(string folder, int slot)
        {
            if (!IsValidSlot(slot))
                throw new ArgumentOutOfRangeException(nameof(slot), "Save slot must be 0.." + (SlotCount - 1));
            return Path.Combine(folder, $"save_slot_{slot + 1}.json");
        }

        public static bool Exists(int slot) => IsValidSlot(slot) && File.Exists(GetPath(slot));

        // 임시 파일(.tmp)에 끝까지 쓴 다음 원래 파일과 교체한다. 이전 파일은 .bak으로 하나 남긴다.
        // 실패하면 임시 파일만 지우고 원래 파일은 건드리지 않는다.
        public static bool TryWriteFile(string path, string text, out string error)
        {
            error = null;
            string temp = path + ".tmp";
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);

                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                    File.Replace(temp, path, path + ".bak", true);
                else
                    File.Move(temp, path);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is NotSupportedException || exception is PlatformNotSupportedException)
            {
                error = "Could not write the save file (" + exception.GetType().Name + ").";
                TryDelete(temp);
                return false;
            }
        }

        public static bool TryReadFile(string path, out string text, out string error)
        {
            text = null;
            error = null;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                error = File.Exists(path) ? "Could not read the save file." : "This slot is empty.";
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // 남은 임시 파일은 다음 저장 때 FileMode.Create로 덮어쓴다
            }
        }
    }
}
