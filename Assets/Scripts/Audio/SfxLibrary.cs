using System;
using UnityEngine;

// 효과음 종류(SfxId)마다 소리 파일·볼륨·음 높이 흔들림을 정하는 목록 (GameData/SfxLibrary).
// 소리를 바꾸려면 Clips에 다른 파일을 넣고, 크기는 Volume으로 맞춘다.
// Clips가 여러 개면 매번 하나를 골라 같은 소리가 반복되는 느낌을 줄인다.
[CreateAssetMenu(menuName = "AbyssRPG/Sfx Library", fileName = "SfxLibrary")]
public sealed class SfxLibrary : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public SfxId id;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume;
        [Tooltip("재생할 때마다 음 높이를 ± 이만큼 흔든다 (0 = 항상 같게)")]
        [Range(0f, 0.2f)] public float pitchJitter;
    }

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();

    public bool TryGet(SfxId id, out Entry found)
    {
        foreach (Entry entry in entries)
        {
            if (entry.id == id && entry.clips != null && entry.clips.Length > 0)
            {
                found = entry;
                return true;
            }
        }

        found = default;
        return false;
    }
}
